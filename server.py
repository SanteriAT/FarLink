"""Etätyöpöytäpalvelin (kohdekone).

Luo jokaiselle istunnolle virtuaalinäytön asiakkaan valitsemalla resoluutiolla,
striimaa sen kuvaa ja syöttää asiakkaan hiiri-/näppäimistötapahtumat.
Yhteydet sallitaan vain IP-sääntöjen mukaisista lähdeosoitteista sääntöjen
mukaisiin kohdeosoitteisiin.

Käyttö (järjestelmänvalvojana):
    python server.py --set-password
    python server.py --add-rule 192.168.1.20 192.168.1.10
    python server.py --firewall
    python server.py
"""
from __future__ import annotations

import argparse
import ctypes
import getpass
import io
import logging
import socket
import ssl
import subprocess
import sys
import threading
import time
import zlib

from etayhteys import PROTOCOL_VERSION, config, iprules, protocol, security

log = logging.getLogger("palvelin")
CONFIG_FILE = "server_config.json"


def set_dpi_aware() -> None:
    try:
        ctypes.windll.user32.SetProcessDpiAwarenessContext(ctypes.c_void_p(-4))  # PER_MONITOR_AWARE_V2
    except Exception:  # noqa: BLE001
        ctypes.windll.shcore.SetProcessDpiAwareness(2)


def is_admin() -> bool:
    try:
        return bool(ctypes.windll.shell32.IsUserAnAdmin())
    except Exception:  # noqa: BLE001
        return False


class FailedLogins:
    """Lukitsee lähdeosoitteen hetkeksi toistuvien epäonnistumisten jälkeen."""

    def __init__(self, limit: int = 5, lock_seconds: int = 120):
        self.limit, self.lock_seconds = limit, lock_seconds
        self.data: dict[str, tuple[int, float]] = {}
        self.lock = threading.Lock()

    def locked(self, ip: str) -> bool:
        with self.lock:
            n, t = self.data.get(ip, (0, 0.0))
            return n >= self.limit and time.monotonic() - t < self.lock_seconds

    def fail(self, ip: str) -> None:
        with self.lock:
            n, t = self.data.get(ip, (0, 0.0))
            if time.monotonic() - t > self.lock_seconds:
                n = 0
            self.data[ip] = (n + 1, time.monotonic())

    def success(self, ip: str) -> None:
        with self.lock:
            self.data.pop(ip, None)


class Session:
    def __init__(self, conn: ssl.SSLSocket, peer: str, cfg: dict, args):
        self.conn, self.peer, self.cfg, self.args = conn, peer, cfg, args
        self.sender = protocol.Sender(conn)
        self.stop = threading.Event()
        self.rect_lock = threading.Lock()
        self.rect = (0, 0, 1, 1)
        self.fps = 30
        self.quality = 70
        self.display = None

    def get_rect(self):
        with self.rect_lock:
            return self.rect

    def run(self, width: int, height: int, hz: int) -> None:
        from etayhteys.inputinject import InputInjector

        if self.args.test_monitor is not None:
            import mss
            with getattr(mss, "MSS", mss.mss)() as s:
                m = s.monitors[self.args.test_monitor]
            self.rect = (m["left"], m["top"], m["width"], m["height"])
            log.warning("TESTITILA: käytetään olemassa olevaa näyttöä %d, ei virtuaalinäyttöä",
                        self.args.test_monitor)
        else:
            from etayhteys.vdd import VirtualDisplay
            self.display = VirtualDisplay(width, height, hz, int(self.cfg["custom_resolution_slot"]))
            self.rect = self.display.start()

        injector = InputInjector(self.get_rect)
        try:
            x, y, w, h = self.rect
            self.sender.send_json({"type": "ready", "width": w, "height": h})
            capture = threading.Thread(target=self._capture_loop, name="kaappaus", daemon=True)
            capture.start()
            while not self.stop.is_set():
                ev = protocol.recv_json(self.conn)
                t = ev.get("type")
                if t == "settings":
                    self.fps = max(1, min(int(ev.get("fps", self.fps)), int(self.cfg["max_fps"])))
                    self.quality = max(10, min(int(ev.get("quality", self.quality)), 95))
                elif t == "bye":
                    break
                elif t in ("move", "button", "wheel", "key"):
                    injector.handle(ev)
        except (ConnectionError, OSError, protocol.ProtocolError) as e:
            log.info("Istunto %s päättyi: %s", self.peer, e)
        finally:
            self.stop.set()
            injector.release_all()
            if self.display:
                self.display.stop()

    def _capture_loop(self) -> None:
        import mss
        from PIL import Image

        last_crc, last_sent, last_rect_check = None, 0.0, 0.0
        try:
            with getattr(mss, "MSS", mss.mss)() as sct:
                while not self.stop.is_set():
                    t0 = time.perf_counter()
                    if self.display and t0 - last_rect_check > 2:
                        last_rect_check = t0
                        r = self.display.rect()
                        if r and r != self.rect:
                            with self.rect_lock:
                                self.rect = r
                            self.sender.send_json({"type": "resize", "width": r[2], "height": r[3]})
                    x, y, w, h = self.get_rect()
                    shot = sct.grab({"left": x, "top": y, "width": w, "height": h})
                    crc = zlib.crc32(shot.bgra)
                    if crc != last_crc or t0 - last_sent > 1.0:
                        img = Image.frombuffer("RGB", shot.size, shot.bgra, "raw", "BGRX", 0, 1)
                        buf = io.BytesIO()
                        img.save(buf, "JPEG", quality=self.quality)
                        self.sender.send(protocol.MSG_FRAME, buf.getvalue())
                        last_crc, last_sent = crc, t0
                    delay = 1.0 / self.fps - (time.perf_counter() - t0)
                    if delay > 0:
                        self.stop.wait(delay)
        except Exception as e:  # noqa: BLE001
            log.info("Kaappaus päättyi: %s", e)
        finally:
            self.stop.set()
            try:
                self.conn.shutdown(socket.SHUT_RDWR)
            except OSError:
                pass


class Server:
    def __init__(self, args):
        self.args = args
        self.cfg = config.load(CONFIG_FILE, config.SERVER_DEFAULTS)
        self.rules = iprules.parse_rules(self.cfg["rules"])
        cert, key = security.ensure_server_cert(config.DATA_DIR)
        self.fingerprint = security.fingerprint_pem(cert)
        self.ssl_ctx = security.server_ssl_context(cert, key)
        self.failed = FailedLogins()
        self.busy = threading.Lock()

    def serve(self) -> None:
        if not self.cfg.get("password"):
            sys.exit("Salasanaa ei ole asetettu. Aja: python server.py --set-password")
        if not self.rules:
            sys.exit("IP-sääntöjä ei ole – kaikki yhteydet estettäisiin. "
                     "Lisää sääntö: python server.py --add-rule <lähde> <kohde>")
        addr = self.cfg["listen_address"]
        family = socket.AF_INET6 if ":" in addr else socket.AF_INET
        srv = socket.socket(family, socket.SOCK_STREAM)
        srv.setsockopt(socket.SOL_SOCKET, socket.SO_EXCLUSIVEADDRUSE, 1)
        srv.bind((addr, int(self.cfg["port"])))
        srv.listen(8)
        log.info("Kuunnellaan %s:%s", addr, self.cfg["port"])
        log.info("Varmenteen sormenjälki: %s", security.pretty_fingerprint(self.fingerprint))
        for r in self.rules:
            log.info("Sallittu: %s", r)
        while True:
            conn, peer = srv.accept()
            threading.Thread(target=self._handle, args=(conn, peer), daemon=True).start()

    def _handle(self, raw: socket.socket, peer) -> None:
        src = peer[0]
        dst = raw.getsockname()[0]
        if not iprules.is_allowed(self.rules, src, dst):
            log.warning("ESTETTY yhteys %s -> %s (ei vastaavaa IP-sääntöä)", src, dst)
            raw.close()
            return
        if self.failed.locked(src):
            log.warning("ESTETTY %s: liian monta epäonnistunutta kirjautumista", src)
            raw.close()
            return
        raw.settimeout(15)
        try:
            conn = self.ssl_ctx.wrap_socket(raw, server_side=True)
        except (ssl.SSLError, OSError) as e:
            log.info("TLS-kättely epäonnistui (%s): %s", src, e)
            raw.close()
            return
        sender = protocol.Sender(conn)
        try:
            hello = protocol.recv_json(conn)
            if hello.get("type") != "hello" or hello.get("version") != PROTOCOL_VERSION:
                sender.send_json({"type": "error", "message": "Yhteensopimaton asiakasversio"})
                return
            pw = self.cfg["password"]
            nonce = security.new_nonce()
            sender.send_json({"type": "challenge", "salt": pw["salt"],
                              "iterations": pw["iterations"], "nonce": nonce.hex()})
            auth = protocol.recv_json(conn)
            if auth.get("type") != "auth" or not security.verify_proof(
                    bytes.fromhex(pw["key"]), nonce, self.fingerprint, auth.get("proof", "")):
                self.failed.fail(src)
                log.warning("Väärä salasana: %s", src)
                time.sleep(1.5)
                sender.send_json({"type": "error", "message": "Tunnistautuminen epäonnistui"})
                return
            self.failed.success(src)

            w, h, hz = int(auth["width"]), int(auth["height"]), int(auth.get("hz", 60))
            if not (320 <= w <= int(self.cfg["max_width"]) and 240 <= h <= int(self.cfg["max_height"])
                    and 1 <= hz <= 500):
                sender.send_json({"type": "error", "message": f"Resoluutio {w}x{h}@{hz} ei ole sallittu"})
                return
            if not self.busy.acquire(blocking=False):
                sender.send_json({"type": "error", "message": "Toinen istunto on jo käynnissä"})
                return
            try:
                log.info("Istunto alkaa: %s -> %s, %dx%d@%d", src, dst, w, h, hz)
                conn.settimeout(None)
                session = Session(conn, src, self.cfg, self.args)
                session.sender = sender
                session.fps = max(1, min(int(auth.get("fps", 30)), int(self.cfg["max_fps"])))
                session.quality = max(10, min(int(auth.get("quality", 70)), 95))
                try:
                    session.run(w, h, hz)
                except Exception as e:  # noqa: BLE001
                    log.error("Istunnon virhe: %s", e)
                    try:
                        sender.send_json({"type": "error", "message": str(e)})
                    except OSError:
                        pass
                log.info("Istunto päättyi: %s", src)
            finally:
                self.busy.release()
        except (ConnectionError, OSError, ValueError, KeyError, protocol.ProtocolError) as e:
            log.info("Yhteys %s katkesi: %s", src, e)
        finally:
            try:
                conn.close()
            except OSError:
                pass


# ----------------------------------------------------------- Komennot ----
def cmd_set_password(cfg: dict) -> None:
    pw = getpass.getpass("Uusi salasana: ")
    if len(pw) < 4:
        sys.exit("Salasanan pitää olla vähintään 4 merkkiä")
    if getpass.getpass("Salasana uudelleen: ") != pw:
        sys.exit("Salasanat eivät täsmää")
    if len(pw) < 8:
        print("VAROITUS: alle 8 merkin salasana on helpompi arvata. Sisäverkossakin kuka tahansa sallitusta "
              "osoitteesta voi yrittää arvata sitä. Käytä vähintään 8 merkkiä, jos mahdollista.")
        if input("Käytetäänkö silti tätä salasanaa? [k/E] ").strip().lower() not in ("k", "kyllä", "y", "yes"):
            sys.exit("Salasanaa ei tallennettu")
    cfg["password"] = security.new_password_record(pw)
    config.save(CONFIG_FILE, cfg)
    print("Salasana tallennettu.")


def cmd_firewall(cfg: dict) -> None:
    """Lisää Windowsin palomuuriin saapuvan säännön, joka rajaa myös käyttöjärjestelmätasolla."""
    rules = iprules.parse_rules(cfg["rules"])
    if not rules:
        sys.exit("Ei IP-sääntöjä")
    remote = ",".join(sorted({str(r.src) for r in rules}))
    local = ",".join(sorted({str(r.dst) for r in rules}))
    name = cfg["firewall_rule_name"]
    subprocess.run(["netsh", "advfirewall", "firewall", "delete", "rule", f"name={name}"],
                   capture_output=True)
    res = subprocess.run(["netsh", "advfirewall", "firewall", "add", "rule", f"name={name}",
                          "dir=in", "action=allow", "protocol=TCP", f"localport={cfg['port']}",
                          f"remoteip={remote}", f"localip={local}", "profile=any",
                          f"program={sys.executable}", "enable=yes"],
                         capture_output=True, text=True)
    print(res.stdout or res.stderr)
    if res.returncode == 0:
        print(f"Palomuurisääntö '{name}': TCP {cfg['port']}, etä {remote}, paikallinen {local}")
        print("Huom: palomuuri ei tunne lähde→kohde-pareja; tarkka parirajaus tehdään sovelluksessa.")


def main() -> None:
    ap = argparse.ArgumentParser(description="Paikallinen etäyhteys – palvelin")
    ap.add_argument("--set-password", action="store_true", help="aseta yhteyssalasana")
    ap.add_argument("--add-rule", nargs=2, metavar=("LÄHDE", "KOHDE"),
                    help="salli yhteydet LÄHDE-IP:stä/verkosta KOHDE-IP:hen/verkkoon")
    ap.add_argument("--remove-rule", type=int, metavar="NRO", help="poista sääntö numerolla")
    ap.add_argument("--list-rules", action="store_true", help="näytä säännöt")
    ap.add_argument("--firewall", action="store_true", help="luo Windowsin palomuurisääntö")
    ap.add_argument("--port", type=int, help="aseta kuunteluportti")
    ap.add_argument("--listen", help="aseta kuunteluosoite (oletus 0.0.0.0)")
    ap.add_argument("--test-monitor", type=int, default=None,
                    help="TESTAUS: kaappaa olemassa oleva näyttö N (mss-indeksi) virtuaalinäytön sijaan")
    args = ap.parse_args()

    logging.basicConfig(level=logging.INFO, format="%(asctime)s %(levelname)s %(message)s",
                        datefmt="%H:%M:%S")
    cfg = config.load(CONFIG_FILE, config.SERVER_DEFAULTS)
    changed = False
    if args.add_rule:
        rule = iprules.parse_rules([{"from": args.add_rule[0], "to": args.add_rule[1]}])[0]
        cfg["rules"].append(rule.to_dict())
        print(f"Lisätty: {rule}")
        changed = True
    if args.remove_rule is not None:
        if not 1 <= args.remove_rule <= len(cfg["rules"]):
            sys.exit("Virheellinen säännön numero")
        print("Poistettu:", cfg["rules"].pop(args.remove_rule - 1))
        changed = True
    if args.port:
        cfg["port"], changed = args.port, True
    if args.listen:
        cfg["listen_address"], changed = args.listen, True
    if changed:
        config.save(CONFIG_FILE, cfg)
    if args.set_password:
        cmd_set_password(cfg)
    if args.list_rules or changed:
        for i, r in enumerate(iprules.parse_rules(cfg["rules"]), 1):
            print(f"  {i}. {r}")
        if not cfg["rules"]:
            print("  (ei sääntöjä – kaikki yhteydet estetään)")
    if args.firewall:
        cmd_firewall(cfg)
    if changed or args.set_password or args.list_rules or args.firewall:
        return

    set_dpi_aware()
    if not is_admin():
        log.warning("Ei järjestelmänvalvojan oikeuksia: mukautetut resoluutiot (rekisteri) eivät toimi "
                    "eikä järjestelmänvalvojana ajettuja ikkunoita voi ohjata.")
    Server(args).serve()


if __name__ == "__main__":
    main()
