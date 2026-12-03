"""Yksinkertainen kehysprotokolla: [tyyppi:1 tavu][pituus:4 tavua BE][data]."""
from __future__ import annotations

import json
import socket
import struct
import threading

MSG_JSON = 1    # ohjausviestit ja syötetapahtumat (UTF-8 JSON)
MSG_FRAME = 2   # JPEG-kuva virtuaalinäytöltä

_HDR = struct.Struct("!BI")
MAX_JSON = 64 * 1024
MAX_FRAME = 64 * 1024 * 1024


class ProtocolError(Exception):
    pass


def recv_exact(sock: socket.socket, n: int) -> bytes:
    buf = bytearray()
    while len(buf) < n:
        chunk = sock.recv(min(n - len(buf), 1 << 20))
        if not chunk:
            raise ConnectionError("Yhteys katkesi")
        buf += chunk
    return bytes(buf)


def recv_msg(sock: socket.socket) -> tuple[int, bytes]:
    typ, length = _HDR.unpack(recv_exact(sock, _HDR.size))
    limit = MAX_JSON if typ == MSG_JSON else MAX_FRAME
    if typ not in (MSG_JSON, MSG_FRAME) or length > limit:
        raise ProtocolError(f"Virheellinen viesti (tyyppi {typ}, pituus {length})")
    return typ, recv_exact(sock, length)


def recv_json(sock: socket.socket) -> dict:
    typ, data = recv_msg(sock)
    if typ != MSG_JSON:
        raise ProtocolError("Odotettiin JSON-viestiä")
    obj = json.loads(data.decode("utf-8"))
    if not isinstance(obj, dict):
        raise ProtocolError("JSON-viestin pitää olla objekti")
    return obj


class Sender:
    """Säieturvallinen lähettäjä (kuvat ja ohjausviestit voivat tulla eri säikeistä)."""

    def __init__(self, sock: socket.socket):
        self.sock = sock
        self.lock = threading.Lock()

    def send(self, typ: int, payload: bytes) -> None:
        with self.lock:
            self.sock.sendall(_HDR.pack(typ, len(payload)) + payload)

    def send_json(self, obj: dict) -> None:
        self.send(MSG_JSON, json.dumps(obj, separators=(",", ":")).encode("utf-8"))
