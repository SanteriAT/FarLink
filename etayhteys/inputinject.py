"""Hiiri- ja näppäimistösyötteen syöttäminen kohdekoneelle SendInput-rajapinnalla."""
from __future__ import annotations

import ctypes
from ctypes import wintypes

user32 = ctypes.WinDLL("user32", use_last_error=True)

INPUT_MOUSE, INPUT_KEYBOARD = 0, 1
MOUSEEVENTF_MOVE = 0x0001
MOUSEEVENTF_LEFTDOWN, MOUSEEVENTF_LEFTUP = 0x0002, 0x0004
MOUSEEVENTF_RIGHTDOWN, MOUSEEVENTF_RIGHTUP = 0x0008, 0x0010
MOUSEEVENTF_MIDDLEDOWN, MOUSEEVENTF_MIDDLEUP = 0x0020, 0x0040
MOUSEEVENTF_WHEEL, MOUSEEVENTF_HWHEEL = 0x0800, 0x1000
MOUSEEVENTF_VIRTUALDESK, MOUSEEVENTF_ABSOLUTE = 0x4000, 0x8000
KEYEVENTF_EXTENDEDKEY, KEYEVENTF_KEYUP = 0x0001, 0x0002
SM_XVIRTUALSCREEN, SM_YVIRTUALSCREEN, SM_CXVIRTUALSCREEN, SM_CYVIRTUALSCREEN = 76, 77, 78, 79

# Näppäimet, joille tarvitaan "extended"-lippu oikean scan-koodin saamiseksi.
EXTENDED_VK = {0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x2C, 0x2D, 0x2E,
               0x5B, 0x5C, 0x5D, 0x6F, 0x90, 0xA3, 0xA5}


class MOUSEINPUT(ctypes.Structure):
    _fields_ = [("dx", wintypes.LONG), ("dy", wintypes.LONG), ("mouseData", wintypes.DWORD),
                ("dwFlags", wintypes.DWORD), ("time", wintypes.DWORD), ("dwExtraInfo", ctypes.c_size_t)]


class KEYBDINPUT(ctypes.Structure):
    _fields_ = [("wVk", wintypes.WORD), ("wScan", wintypes.WORD), ("dwFlags", wintypes.DWORD),
                ("time", wintypes.DWORD), ("dwExtraInfo", ctypes.c_size_t)]


class _INPUTUNION(ctypes.Union):
    _fields_ = [("mi", MOUSEINPUT), ("ki", KEYBDINPUT), ("_pad", ctypes.c_byte * 32)]


class INPUT(ctypes.Structure):
    _fields_ = [("type", wintypes.DWORD), ("u", _INPUTUNION)]


user32.SendInput.argtypes = [wintypes.UINT, ctypes.POINTER(INPUT), ctypes.c_int]
user32.MapVirtualKeyW.argtypes = [wintypes.UINT, wintypes.UINT]
user32.MapVirtualKeyW.restype = wintypes.UINT

_BUTTONS = {
    "left": (MOUSEEVENTF_LEFTDOWN, MOUSEEVENTF_LEFTUP),
    "right": (MOUSEEVENTF_RIGHTDOWN, MOUSEEVENTF_RIGHTUP),
    "middle": (MOUSEEVENTF_MIDDLEDOWN, MOUSEEVENTF_MIDDLEUP),
}


def _send(inp: INPUT) -> None:
    user32.SendInput(1, ctypes.byref(inp), ctypes.sizeof(INPUT))


class InputInjector:
    """Muuntaa asiakkaan normalisoidut (0..1) koordinaatit virtuaalinäytön alueelle."""

    def __init__(self, rect_provider):
        self.rect_provider = rect_provider  # palauttaa (x, y, w, h)
        self.pressed_keys: set[int] = set()
        self.pressed_buttons: set[str] = set()

    def _abs(self, nx: float, ny: float) -> tuple[int, int]:
        x, y, w, h = self.rect_provider()
        px = x + min(max(nx, 0.0), 1.0) * (w - 1)
        py = y + min(max(ny, 0.0), 1.0) * (h - 1)
        vx, vy = user32.GetSystemMetrics(SM_XVIRTUALSCREEN), user32.GetSystemMetrics(SM_YVIRTUALSCREEN)
        vw, vh = user32.GetSystemMetrics(SM_CXVIRTUALSCREEN), user32.GetSystemMetrics(SM_CYVIRTUALSCREEN)
        return (round((px - vx) * 65535 / max(vw - 1, 1)), round((py - vy) * 65535 / max(vh - 1, 1)))

    def move(self, nx: float, ny: float, extra_flags: int = 0) -> None:
        dx, dy = self._abs(nx, ny)
        inp = INPUT(type=INPUT_MOUSE)
        inp.u.mi = MOUSEINPUT(dx, dy, 0, MOUSEEVENTF_MOVE | MOUSEEVENTF_ABSOLUTE
                              | MOUSEEVENTF_VIRTUALDESK | extra_flags, 0, 0)
        _send(inp)

    def button(self, name: str, down: bool, nx: float, ny: float) -> None:
        if name not in _BUTTONS:
            return
        self.move(nx, ny, _BUTTONS[name][0 if down else 1])
        (self.pressed_buttons.add if down else self.pressed_buttons.discard)(name)

    def wheel(self, delta: int, horizontal: bool = False) -> None:
        inp = INPUT(type=INPUT_MOUSE)
        inp.u.mi = MOUSEINPUT(0, 0, ctypes.c_uint32(int(delta)).value,
                              MOUSEEVENTF_HWHEEL if horizontal else MOUSEEVENTF_WHEEL, 0, 0)
        _send(inp)

    def key(self, vk: int, down: bool) -> None:
        if not 0 < vk < 256:
            return
        flags = 0 if down else KEYEVENTF_KEYUP
        if vk in EXTENDED_VK:
            flags |= KEYEVENTF_EXTENDEDKEY
        inp = INPUT(type=INPUT_KEYBOARD)
        inp.u.ki = KEYBDINPUT(vk, user32.MapVirtualKeyW(vk, 0), flags, 0, 0)
        _send(inp)
        (self.pressed_keys.add if down else self.pressed_keys.discard)(vk)

    def release_all(self) -> None:
        """Vapauttaa pohjassa jääneet näppäimet ja painikkeet yhteyden katketessa."""
        for vk in list(self.pressed_keys):
            self.key(vk, False)
        for b in list(self.pressed_buttons):
            inp = INPUT(type=INPUT_MOUSE)
            inp.u.mi = MOUSEINPUT(0, 0, 0, _BUTTONS[b][1], 0, 0)
            _send(inp)
        self.pressed_buttons.clear()

    def handle(self, ev: dict) -> None:
        t = ev.get("type")
        if t == "move":
            self.move(float(ev["x"]), float(ev["y"]))
        elif t == "button":
            self.button(str(ev["button"]), bool(ev["down"]), float(ev["x"]), float(ev["y"]))
        elif t == "wheel":
            self.wheel(int(ev["delta"]), bool(ev.get("horizontal", False)))
        elif t == "key":
            self.key(int(ev["vk"]), bool(ev["down"]))
