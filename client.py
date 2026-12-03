"""Etätyöpöytäasiakas (graafinen käyttöliittymä).

Asiakas yhdistää vain, jos (oma lähde-IP, kohde-IP) -pari on asiakkaan omien
IP-sääntöjen mukainen. Käyttäjä valitsee virtuaalinäytön resoluution, jonka
palvelin luo kohdekoneelle istunnon ajaksi.
"""
from __future__ import annotations

import ctypes
import io
import json
import socket
import threading
import time
import tkinter as tk
from tkinter import messagebox, ttk

from PIL import Image, ImageTk

from etayhteys import PROTOCOL_VERSION, config, iprules, protocol, security

CONFIG_FILE = "client_config.json"
KNOWN_HOSTS = "known_hosts.json"

RESOLUTIONS = ["1280x720", "1366x768", "1600x900", "1920x1080", "1920x1200", "2560x1080",
               "2560x1440", "3440x1440", "3840x2160", "Mukautettu"]

try:
    ctypes.windll.shcore.SetProcessDpiAwareness(2)
except Exception:  # noqa: BLE001
    pass


class ConnectError(Exception):
    pass


def resolve(host: str, port: int) -> tuple[int, str]:
    infos = socket.getaddrinfo(host, port, type=socket.SOCK_STREAM)
    if not infos:
        raise ConnectError(f"Osoitetta {host} ei löytynyt")
    family, _, _, _, sa = infos[0]
    return family, sa[0]


def pick_source_ip(family: int, dst: str, port: int) -> str:
    """Selvittää, mistä omasta osoitteesta käyttöjärjestelmä reitittäisi kohteeseen."""
    s = socket.socket(family, socket.SOCK_DGRAM)
    try:
        s.connect((dst, port))
        return s.getsockname()[0]
    finally:
        s.close()


def open_connection(cfg: dict, host: str, port: int, password: str, request: dict, confirm_fp):
    rules = iprules.parse_rules(cfg["rules"])
    if not rules:
        raise ConnectError("Asiakkaalla ei ole IP-sääntöjä – kaikki yhteydet estetään.")
    family, dst = resolve(host, port)
    src = cfg.get("source_ip") or pick_source_ip(family, dst, port)
    if not iprules.is_allowed(rules, src, dst):
        raise ConnectError(f"Yhteys {src} → {dst} ei ole sallittu asiakkaan IP-säännöillä.")

    raw = socket.socket(family, socket.SOCK_STREAM)
    raw.settimeout(10)
    try:
        raw.bind((src, 0))  # pakotetaan sallittu lähdeosoite
        raw.connect((dst, port))
        real_src, real_dst = raw.getsockname()[0], raw.getpeername()[0]
        if not iprules.is_allowed(rules, real_src, real_dst):
            raise ConnectError(f"Toteutunut yhteys {real_src} → {real_dst} ei ole sallittu.")
        raw.setsockopt(socket.IPPROTO_TCP, socket.TCP_NODELAY, 1)
        conn = security.client_ssl_context().wrap_socket(raw)
    except Exception:
        raw.close()
        raise

    try:
        fp = security.fingerprint_der(conn.getpeercert(binary_form=True))
        hosts = config.load(KNOWN_HOSTS, {})
        hostkey = f"{dst}:{port}"
        known = hosts.get(hostkey)
        if known and known != fp:
            raise ConnectError("VAROITUS: palvelimen varmenne on muuttunut!\n"
                               f"Tallennettu: {security.pretty_fingerprint(known)}\n"
                               f"Nyt:         {security.pretty_fingerprint(fp)}\n"
                               f"Jos muutos on odotettu, poista {hostkey} tiedostosta data/{KNOWN_HOSTS}.")
        if not known:
            if not confirm_fp(hostkey, security.pretty_fingerprint(fp)):
                raise ConnectError("Varmennetta ei hyväksytty.")
            hosts[hostkey] = fp
            config.save(KNOWN_HOSTS, hosts)

        sender = protocol.Sender(conn)
        sender.send_json({"type": "hello", "version": PROTOCOL_VERSION})
        ch = protocol.recv_json(conn)
        if ch.get("type") == "error":
            raise ConnectError(ch.get("message", "Palvelin hylkäsi yhteyden"))
        key = security.derive_key(password, bytes.fromhex(ch["salt"]), int(ch["iterations"]))
        proof = security.make_proof(key, bytes.fromhex(ch["nonce"]), fp)
        sender.send_json({"type": "auth", "proof": proof, **request})
        conn.settimeout(30)  # virtuaalinäytön luonti voi kestää hetken
        ready = protocol.recv_json(conn)
        if ready.get("type") != "ready":
            raise ConnectError(ready.get("message", "Palvelin hylkäsi yhteyden"))
        conn.settimeout(None)
        return conn, sender, ready, f"{real_src} → {real_dst}"
    except Exception:
        conn.close()
        raise


class Viewer(tk.Toplevel):
    MOVE_INTERVAL = 0.008

    def __init__(self, master, conn, sender, width, height, title):
        super().__init__(master)
        self.conn, self.sender = conn, sender
        self.remote_w, self.remote_h = width, height
        self.title(title)
        self.configure(bg="black")
        sw, sh = self.winfo_screenwidth(), self.winfo_screenheight()
        scale = min(1.0, sw * 0.9 / width, sh * 0.85 / height)
        self.geometry(f"{int(width * scale)}x{int(height * scale)}")
        self.canvas = tk.Canvas(self, bg="black", highlightthickness=0, cursor="arrow")
        self.canvas.pack(fill="both", expand=True)
        self.image_id = self.canvas.create_image(0, 0, anchor="nw")
        self.photo = None
        self.view = (0, 0, 1, 1)  # x, y, w, h näkymässä
        self.canvas_size = (int(width * scale), int(height * scale))
        self.pending = None
        self.pending_lock = threading.Lock()
        self.closed = False
        self.last_move = 0.0
        self.frames, self.fps_t = 0, time.monotonic()
        self.base_title = title
        self.fullscreen = False

        c = self.canvas
        c.bind("<Configure>", lambda e: setattr(self, "canvas_size", (e.width, e.height)))
        c.bind("<Motion>", self.on_move)
        for num, name in ((1, "left"), (2, "middle"), (3, "right")):
            c.bind(f"<ButtonPress-{num}>", lambda e, n=name: self.on_button(e, n, True))
            c.bind(f"<ButtonRelease-{num}>", lambda e, n=name: self.on_button(e, n, False))
        c.bind("<MouseWheel>", lambda e: self.send({"type": "wheel", "delta": e.delta}))
        c.bind("<Shift-MouseWheel>", lambda e: self.send({"type": "wheel", "delta": e.delta,
                                                          "horizontal": True}))
        c.bind("<KeyPress>", self.on_key)
        c.bind("<KeyRelease>", self.on_key)
        self.bind("<F11>", self.toggle_fullscreen)
        c.focus_set()
        self.protocol("WM_DELETE_WINDOW", self.close)

        threading.Thread(target=self.receive_loop, daemon=True).start()
        self.after(5, self.pump)

    # --- syöte ---
    def norm(self, e):
        x, y, w, h = self.view
        return (e.x - x) / max(w, 1), (e.y - y) / max(h, 1)

    def send(self, obj):
        if self.closed:
            return
        try:
            self.sender.send_json(obj)
        except OSError:
            self.close()

    def on_move(self, e):
        now = time.monotonic()
        if now - self.last_move >= self.MOVE_INTERVAL:
            self.last_move = now
            nx, ny = self.norm(e)
            self.send({"type": "move", "x": nx, "y": ny})

    def on_button(self, e, name, down):
        self.canvas.focus_set()
        nx, ny = self.norm(e)
        self.send({"type": "button", "button": name, "down": down, "x": nx, "y": ny})

    def on_key(self, e):
        if e.keysym == "F11":
            return
        self.send({"type": "key", "vk": e.keycode, "down": e.type == tk.EventType.KeyPress})
        return "break"  # estä esim. Alt-näppäimen valikkokäsittely

    def toggle_fullscreen(self, _=None):
        self.fullscreen = not self.fullscreen
        self.attributes("-fullscreen", self.fullscreen)
        return "break"

    # --- kuva ---
    def receive_loop(self):
        try:
            while not self.closed:
                typ, data = protocol.recv_msg(self.conn)
                if typ == protocol.MSG_FRAME:
                    img = Image.open(io.BytesIO(data))
                    img.load()
                    cw, ch = self.canvas_size
                    scale = min(cw / img.width, ch / img.height)
                    w, h = max(1, int(img.width * scale)), max(1, int(img.height * scale))
                    if (w, h) != img.size:
                        img = img.resize((w, h), Image.BILINEAR)
                    with self.pending_lock:
                        self.pending = (img, ((cw - w) // 2, (ch - h) // 2, w, h))
                else:
                    msg = json.loads(data)
                    if msg.get("type") == "resize":
                        self.remote_w, self.remote_h = msg["width"], msg["height"]
                    elif msg.get("type") == "error":
                        self.after(0, lambda m=msg: messagebox.showerror("Etäyhteys", m["message"],
                                                                         parent=self))
        except Exception as e:  # noqa: BLE001
            if not self.closed:
                self.after(0, lambda: self.disconnected(str(e)))

    def pump(self):
        if self.closed:
            return
        with self.pending_lock:
            item, self.pending = self.pending, None
        if item:
            img, view = item
            self.photo = ImageTk.PhotoImage(img)
            self.canvas.itemconfigure(self.image_id, image=self.photo)
            self.canvas.coords(self.image_id, view[0], view[1])
            self.view = view
            self.frames += 1
        now = time.monotonic()
        if now - self.fps_t >= 1:
            self.title(f"{self.base_title}  –  {self.remote_w}x{self.remote_h}  –  "
                       f"{self.frames / (now - self.fps_t):.0f} fps   (F11 = koko näyttö)")
            self.frames, self.fps_t = 0, now
        self.after(5, self.pump)

    def disconnected(self, reason):
        if not self.closed:
            self.close()
            messagebox.showinfo("Etäyhteys", f"Yhteys katkesi: {reason}", parent=self.master)

    def close(self):
        if self.closed:
            return
        try:
            self.sender.send_json({"type": "bye"})
        except OSError:
            pass
        self.closed = True
        try:
            self.conn.close()
        except OSError:
            pass
        self.destroy()


class App(tk.Tk):
    def __init__(self):
        super().__init__()
        self.title("Paikallinen etäyhteys")
        self.resizable(False, False)
        self.cfg = config.load(CONFIG_FILE, config.CLIENT_DEFAULTS)
        last = self.cfg["last"]
        pad = {"padx": 6, "pady": 3}

        conn = ttk.LabelFrame(self, text="Yhteys")
        conn.grid(row=0, column=0, sticky="nsew", padx=8, pady=6)
        self.host = tk.StringVar(value=last["host"])
        self.port = tk.StringVar(value=str(last["port"]))
        self.password = tk.StringVar()
        for r, (label, var, kw) in enumerate((("Kohdekone (IP)", self.host, {}),
                                              ("Portti", self.port, {}),
                                              ("Salasana", self.password, {"show": "•"}))):
            ttk.Label(conn, text=label).grid(row=r, column=0, sticky="w", **pad)
            ttk.Entry(conn, textvariable=var, width=26, **kw).grid(row=r, column=1, sticky="ew", **pad)

        disp = ttk.LabelFrame(self, text="Virtuaalinäyttö")
        disp.grid(row=1, column=0, sticky="nsew", padx=8, pady=6)
        cur = f"{last['width']}x{last['height']}"
        self.res = tk.StringVar(value=cur if cur in RESOLUTIONS else "Mukautettu")
        self.w = tk.StringVar(value=str(last["width"]))
        self.h = tk.StringVar(value=str(last["height"]))
        self.hz = tk.StringVar(value=str(last["hz"]))
        self.fps = tk.StringVar(value=str(last["fps"]))
        self.quality = tk.IntVar(value=int(last["quality"]))
        ttk.Label(disp, text="Resoluutio").grid(row=0, column=0, sticky="w", **pad)
        cb = ttk.Combobox(disp, textvariable=self.res, values=RESOLUTIONS, state="readonly", width=14)
        cb.grid(row=0, column=1, columnspan=3, sticky="w", **pad)
        cb.bind("<<ComboboxSelected>>", self.on_res)
        ttk.Label(disp, text="Leveys × korkeus").grid(row=1, column=0, sticky="w", **pad)
        self.w_entry = ttk.Entry(disp, textvariable=self.w, width=7)
        self.w_entry.grid(row=1, column=1, sticky="w", **pad)
        ttk.Label(disp, text="×").grid(row=1, column=2)
        self.h_entry = ttk.Entry(disp, textvariable=self.h, width=7)
        self.h_entry.grid(row=1, column=3, sticky="w", **pad)
        ttk.Label(disp, text="Virkistys (Hz)").grid(row=2, column=0, sticky="w", **pad)
        ttk.Combobox(disp, textvariable=self.hz, values=["24", "30", "60", "144", "240"],
                     width=7).grid(row=2, column=1, sticky="w", **pad)
        ttk.Label(disp, text="Kuvanopeus (fps)").grid(row=3, column=0, sticky="w", **pad)
        ttk.Combobox(disp, textvariable=self.fps, values=["10", "15", "20", "30", "45", "60"],
                     width=7).grid(row=3, column=1, sticky="w", **pad)
        ttk.Label(disp, text="JPEG-laatu").grid(row=4, column=0, sticky="w", **pad)
        ttk.Scale(disp, from_=20, to=95, variable=self.quality, orient="horizontal",
                  length=150).grid(row=4, column=1, columnspan=3, sticky="w", **pad)
        self.on_res()

        rules = ttk.LabelFrame(self, text="Sallitut yhteydet (lähde-IP → kohde-IP)")
        rules.grid(row=0, column=1, rowspan=2, sticky="nsew", padx=8, pady=6)
        self.rule_list = tk.Listbox(rules, height=9, width=42)
        self.rule_list.grid(row=0, column=0, columnspan=4, sticky="nsew", **pad)
        self.src = tk.StringVar()
        self.dst = tk.StringVar()
        ttk.Label(rules, text="Lähde").grid(row=1, column=0, sticky="w", **pad)
        ttk.Entry(rules, textvariable=self.src, width=16).grid(row=1, column=1, **pad)
        ttk.Label(rules, text="Kohde").grid(row=1, column=2, sticky="w", **pad)
        ttk.Entry(rules, textvariable=self.dst, width=16).grid(row=1, column=3, **pad)
        btns = ttk.Frame(rules)
        btns.grid(row=2, column=0, columnspan=4, sticky="e", **pad)
        ttk.Button(btns, text="Oma IP lähteeksi", command=self.fill_own_ip).pack(side="left", padx=3)
        ttk.Button(btns, text="Lisää", command=self.add_rule).pack(side="left", padx=3)
        ttk.Button(btns, text="Poista valittu", command=self.remove_rule).pack(side="left", padx=3)
        ttk.Label(rules, text="IP tai CIDR, esim. 192.168.1.20 tai 192.168.1.0/24.\n"
                              "Ilman sääntöjä kaikki yhteydet estetään.",
                  foreground="#666").grid(row=3, column=0, columnspan=4, sticky="w", **pad)
        self.refresh_rules()

        bottom = ttk.Frame(self)
        bottom.grid(row=2, column=0, columnspan=2, sticky="ew", padx=8, pady=(0, 8))
        self.status = tk.StringVar(value="Valmis.")
        ttk.Label(bottom, textvariable=self.status).pack(side="left")
        self.connect_btn = ttk.Button(bottom, text="Yhdistä", command=self.connect)
        self.connect_btn.pack(side="right")
        self.bind("<Return>", lambda e: self.connect())

    # --- resoluutio ---
    def on_res(self, _=None):
        custom = self.res.get() == "Mukautettu"
        if not custom:
            w, h = self.res.get().split("x")
            self.w.set(w)
            self.h.set(h)
        state = "normal" if custom else "disabled"
        self.w_entry.configure(state=state)
        self.h_entry.configure(state=state)

    # --- säännöt ---
    def refresh_rules(self):
        self.rule_list.delete(0, "end")
        for r in iprules.parse_rules(self.cfg["rules"]):
            self.rule_list.insert("end", str(r))

    def fill_own_ip(self):
        try:
            family, dst = resolve(self.host.get().strip() or "8.8.8.8", 80)
            self.src.set(pick_source_ip(family, dst, 80))
            if self.host.get().strip() and not self.dst.get():
                self.dst.set(dst)
        except Exception as e:  # noqa: BLE001
            messagebox.showerror("Virhe", str(e))

    def add_rule(self):
        try:
            rule = iprules.parse_rules([{"from": self.src.get(), "to": self.dst.get()}])[0]
        except ValueError as e:
            messagebox.showerror("Virheellinen sääntö", str(e))
            return
        self.cfg["rules"].append(rule.to_dict())
        config.save(CONFIG_FILE, self.cfg)
        self.src.set("")
        self.dst.set("")
        self.refresh_rules()

    def remove_rule(self):
        sel = self.rule_list.curselection()
        if sel:
            del self.cfg["rules"][sel[0]]
            config.save(CONFIG_FILE, self.cfg)
            self.refresh_rules()

    # --- yhdistäminen ---
    def confirm_fp(self, hostkey, fp):
        """Kutsutaan taustasäikeestä; kysyy käyttäjältä pääsäikeessä."""
        result, done = [False], threading.Event()

        def ask():
            result[0] = messagebox.askyesno(
                "Uusi palvelin",
                f"Palvelimen {hostkey} varmenteen sormenjälki:\n\n{fp}\n\n"
                "Vertaa sitä palvelimen konsolissa näkyvään sormenjälkeen.\nLuotetaanko palvelimeen?",
                parent=self)
            done.set()

        self.after(0, ask)
        done.wait()
        return result[0]

    def connect(self):
        try:
            host, port = self.host.get().strip(), int(self.port.get())
            w, h, hz = int(self.w.get()), int(self.h.get()), int(self.hz.get())
            fps, quality = int(self.fps.get()), int(self.quality.get())
            if not host:
                raise ValueError("Anna kohdekoneen osoite")
        except ValueError as e:
            messagebox.showerror("Virhe", f"Tarkista kentät: {e}")
            return
        self.cfg["last"] = {"host": host, "port": port, "width": w, "height": h, "hz": hz,
                            "fps": fps, "quality": quality}
        config.save(CONFIG_FILE, self.cfg)
        password = self.password.get()
        request = {"width": w, "height": h, "hz": hz, "fps": fps, "quality": quality}
        self.connect_btn.configure(state="disabled")
        self.status.set(f"Yhdistetään {host}:{port} – luodaan virtuaalinäyttö {w}x{h}…")

        def worker():
            try:
                res = open_connection(self.cfg, host, port, password, request, self.confirm_fp)
                self.after(0, lambda: self.connected(*res))
            except Exception as e:  # noqa: BLE001
                self.after(0, lambda err=e: self.failed(err))

        threading.Thread(target=worker, daemon=True).start()

    def connected(self, conn, sender, ready, route):
        self.connect_btn.configure(state="normal")
        self.status.set(f"Yhdistetty ({route}).")
        Viewer(self, conn, sender, ready["width"], ready["height"], f"Etäyhteys {route}")

    def failed(self, err):
        self.connect_btn.configure(state="normal")
        self.status.set("Yhteys epäonnistui.")
        messagebox.showerror("Yhteys epäonnistui", str(err))


if __name__ == "__main__":
    App().mainloop()
