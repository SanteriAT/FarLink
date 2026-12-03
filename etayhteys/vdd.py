"""Virtuaalinäytön luonti Parsec Virtual Display Driverin (IddCx) avulla.

Ajurin IOCTL-rajapinta: https://github.com/nomi-san/parsec-vdd (MIT).
Ajuri irrottaa kaikki lisätyt näytöt noin sekunnissa, jos sitä ei "pingata"
alle 100 ms välein – joten jos palvelin kaatuu, virtuaalinäyttö katoaa itsestään.
"""
from __future__ import annotations

import ctypes
import logging
import threading
import time
import winreg
from ctypes import wintypes

log = logging.getLogger(__name__)

ADAPTER_NAME = "Parsec Virtual Display Adapter"
REG_PATH = r"SOFTWARE\Parsec\vdd"
MAX_CUSTOM_SLOTS = 5

IOCTL_ADD = 0x0022E004
IOCTL_REMOVE = 0x0022A008
IOCTL_UPDATE = 0x0022A00C
IOCTL_VERSION = 0x0022E010

# Ajurin sisäänrakennetut tilat (leveys, korkeus) -> virkistystaajuudet.
PRESETS: dict[tuple[int, int], tuple[int, ...]] = {
    (3840, 2160): (24, 30, 60, 144, 240),
    (3440, 1440): (24, 30, 60, 144, 240),
    (2560, 1440): (24, 30, 60, 144, 240),
    (2560, 1080): (24, 30, 60, 144, 240),
    (1920, 1080): (24, 30, 60, 144, 240),
    (1600, 900): (60, 144, 240),
    (1280, 720): (60, 144, 240),
}


class VddError(Exception):
    pass


# ---------------------------------------------------------------- Win32 ----
setupapi = ctypes.WinDLL("setupapi", use_last_error=True)
kernel32 = ctypes.WinDLL("kernel32", use_last_error=True)
user32 = ctypes.WinDLL("user32", use_last_error=True)


class GUID(ctypes.Structure):
    _fields_ = [("Data1", wintypes.DWORD), ("Data2", wintypes.WORD),
                ("Data3", wintypes.WORD), ("Data4", ctypes.c_ubyte * 8)]


VDD_ADAPTER_GUID = GUID(0x00B41627, 0x04C4, 0x429E,
                        (ctypes.c_ubyte * 8)(0xA2, 0x6E, 0x02, 0x65, 0xCF, 0x50, 0xC8, 0xFA))


class SP_DEVICE_INTERFACE_DATA(ctypes.Structure):
    _fields_ = [("cbSize", wintypes.DWORD), ("InterfaceClassGuid", GUID),
                ("Flags", wintypes.DWORD), ("Reserved", ctypes.c_size_t)]


class OVERLAPPED(ctypes.Structure):
    _fields_ = [("Internal", ctypes.c_size_t), ("InternalHigh", ctypes.c_size_t),
                ("Offset", wintypes.DWORD), ("OffsetHigh", wintypes.DWORD),
                ("hEvent", wintypes.HANDLE)]


class DISPLAY_DEVICEW(ctypes.Structure):
    _fields_ = [("cb", wintypes.DWORD), ("DeviceName", wintypes.WCHAR * 32),
                ("DeviceString", wintypes.WCHAR * 128), ("StateFlags", wintypes.DWORD),
                ("DeviceID", wintypes.WCHAR * 128), ("DeviceKey", wintypes.WCHAR * 128)]


class DEVMODEW(ctypes.Structure):
    _fields_ = [
        ("dmDeviceName", wintypes.WCHAR * 32),
        ("dmSpecVersion", wintypes.WORD), ("dmDriverVersion", wintypes.WORD),
        ("dmSize", wintypes.WORD), ("dmDriverExtra", wintypes.WORD),
        ("dmFields", wintypes.DWORD),
        ("dmPositionX", wintypes.LONG), ("dmPositionY", wintypes.LONG),
        ("dmDisplayOrientation", wintypes.DWORD), ("dmDisplayFixedOutput", wintypes.DWORD),
        ("dmColor", ctypes.c_short), ("dmDuplex", ctypes.c_short),
        ("dmYResolution", ctypes.c_short), ("dmTTOption", ctypes.c_short),
        ("dmCollate", ctypes.c_short), ("dmFormName", wintypes.WCHAR * 32),
        ("dmLogPixels", wintypes.WORD), ("dmBitsPerPel", wintypes.DWORD),
        ("dmPelsWidth", wintypes.DWORD), ("dmPelsHeight", wintypes.DWORD),
        ("dmDisplayFlags", wintypes.DWORD), ("dmDisplayFrequency", wintypes.DWORD),
        ("dmICMMethod", wintypes.DWORD), ("dmICMIntent", wintypes.DWORD),
        ("dmMediaType", wintypes.DWORD), ("dmDitherType", wintypes.DWORD),
        ("dmReserved1", wintypes.DWORD), ("dmReserved2", wintypes.DWORD),
        ("dmPanningWidth", wintypes.DWORD), ("dmPanningHeight", wintypes.DWORD),
    ]


assert ctypes.sizeof(DEVMODEW) == 220

DIGCF_PRESENT, DIGCF_DEVICEINTERFACE = 0x2, 0x10
INVALID_HANDLE = ctypes.c_void_p(-1).value
GENERIC_READ, GENERIC_WRITE = 0x80000000, 0x40000000
FILE_SHARE_READ, FILE_SHARE_WRITE = 1, 2
OPEN_EXISTING = 3
FILE_FLAGS = 0x80 | 0x20000000 | 0x40000000 | 0x80000000  # NORMAL|NO_BUFFERING|OVERLAPPED|WRITE_THROUGH
ERROR_IO_PENDING = 997

DISPLAY_DEVICE_ATTACHED_TO_DESKTOP = 0x1
ENUM_CURRENT_SETTINGS = 0xFFFFFFFF
DM_POSITION, DM_BITSPERPEL = 0x20, 0x40000
DM_PELSWIDTH, DM_PELSHEIGHT, DM_DISPLAYFREQUENCY = 0x80000, 0x100000, 0x400000
CDS_UPDATEREGISTRY, CDS_NORESET = 0x1, 0x10000000

setupapi.SetupDiGetClassDevsW.restype = ctypes.c_void_p
setupapi.SetupDiGetClassDevsW.argtypes = [ctypes.POINTER(GUID), wintypes.LPCWSTR, wintypes.HWND, wintypes.DWORD]
setupapi.SetupDiEnumDeviceInterfaces.argtypes = [ctypes.c_void_p, ctypes.c_void_p, ctypes.POINTER(GUID),
                                                 wintypes.DWORD, ctypes.POINTER(SP_DEVICE_INTERFACE_DATA)]
setupapi.SetupDiGetDeviceInterfaceDetailW.argtypes = [ctypes.c_void_p, ctypes.POINTER(SP_DEVICE_INTERFACE_DATA),
                                                      ctypes.c_void_p, wintypes.DWORD,
                                                      ctypes.POINTER(wintypes.DWORD), ctypes.c_void_p]
setupapi.SetupDiDestroyDeviceInfoList.argtypes = [ctypes.c_void_p]
kernel32.CreateFileW.restype = wintypes.HANDLE
kernel32.CreateFileW.argtypes = [wintypes.LPCWSTR, wintypes.DWORD, wintypes.DWORD, ctypes.c_void_p,
                                 wintypes.DWORD, wintypes.DWORD, wintypes.HANDLE]
kernel32.CreateEventW.restype = wintypes.HANDLE
kernel32.CreateEventW.argtypes = [ctypes.c_void_p, wintypes.BOOL, wintypes.BOOL, wintypes.LPCWSTR]
kernel32.DeviceIoControl.argtypes = [wintypes.HANDLE, wintypes.DWORD, ctypes.c_void_p, wintypes.DWORD,
                                     ctypes.c_void_p, wintypes.DWORD, ctypes.POINTER(wintypes.DWORD),
                                     ctypes.POINTER(OVERLAPPED)]
kernel32.GetOverlappedResultEx.argtypes = [wintypes.HANDLE, ctypes.POINTER(OVERLAPPED),
                                           ctypes.POINTER(wintypes.DWORD), wintypes.DWORD, wintypes.BOOL]
kernel32.CloseHandle.argtypes = [wintypes.HANDLE]
user32.EnumDisplayDevicesW.argtypes = [wintypes.LPCWSTR, wintypes.DWORD,
                                       ctypes.POINTER(DISPLAY_DEVICEW), wintypes.DWORD]
user32.EnumDisplaySettingsW.argtypes = [wintypes.LPCWSTR, wintypes.DWORD, ctypes.POINTER(DEVMODEW)]
user32.ChangeDisplaySettingsExW.restype = ctypes.c_long
user32.ChangeDisplaySettingsExW.argtypes = [wintypes.LPCWSTR, ctypes.POINTER(DEVMODEW), wintypes.HWND,
                                            wintypes.DWORD, ctypes.c_void_p]


# ------------------------------------------------------- Ajurin ohjaus ----
class ParsecVDD:
    def __init__(self) -> None:
        self.handle = self._open()
        self.lock = threading.Lock()

    @staticmethod
    def _open() -> int:
        devinfo = setupapi.SetupDiGetClassDevsW(ctypes.byref(VDD_ADAPTER_GUID), None, None,
                                                DIGCF_PRESENT | DIGCF_DEVICEINTERFACE)
        if not devinfo or devinfo == INVALID_HANDLE:
            raise VddError("Parsec VDD -ajuria ei löytynyt")
        try:
            i = 0
            while True:
                ifdata = SP_DEVICE_INTERFACE_DATA(cbSize=ctypes.sizeof(SP_DEVICE_INTERFACE_DATA))
                if not setupapi.SetupDiEnumDeviceInterfaces(devinfo, None, ctypes.byref(VDD_ADAPTER_GUID),
                                                            i, ctypes.byref(ifdata)):
                    break
                i += 1
                size = wintypes.DWORD()
                setupapi.SetupDiGetDeviceInterfaceDetailW(devinfo, ctypes.byref(ifdata), None, 0,
                                                          ctypes.byref(size), None)
                buf = ctypes.create_string_buffer(size.value)
                # SP_DEVICE_INTERFACE_DETAIL_DATA_W.cbSize = 8 (x64) / 6 (x86)
                ctypes.c_uint32.from_buffer(buf).value = 8 if ctypes.sizeof(ctypes.c_void_p) == 8 else 6
                if not setupapi.SetupDiGetDeviceInterfaceDetailW(devinfo, ctypes.byref(ifdata), buf, size,
                                                                 None, None):
                    continue
                path = ctypes.wstring_at(ctypes.addressof(buf) + 4)
                h = kernel32.CreateFileW(path, GENERIC_READ | GENERIC_WRITE, FILE_SHARE_READ | FILE_SHARE_WRITE,
                                         None, OPEN_EXISTING, FILE_FLAGS, None)
                if h and h != INVALID_HANDLE:
                    return h
            raise VddError("Parsec VDD -laitetta ei voitu avata (aja palvelin järjestelmänvalvojana)")
        finally:
            setupapi.SetupDiDestroyDeviceInfoList(devinfo)

    def _ioctl(self, code: int, data: bytes = b"") -> int:
        inbuf = ctypes.create_string_buffer(data[:32], 32)
        out = wintypes.DWORD(0)
        transferred = wintypes.DWORD(0)
        ov = OVERLAPPED()
        ov.hEvent = kernel32.CreateEventW(None, True, False, None)
        try:
            with self.lock:
                ok = kernel32.DeviceIoControl(self.handle, code, inbuf, 32, ctypes.byref(out), 4,
                                              None, ctypes.byref(ov))
                if not ok and ctypes.get_last_error() != ERROR_IO_PENDING:
                    raise VddError(f"DeviceIoControl 0x{code:08X} epäonnistui ({ctypes.get_last_error()})")
                if not kernel32.GetOverlappedResultEx(self.handle, ctypes.byref(ov),
                                                      ctypes.byref(transferred), 5000, False):
                    raise VddError(f"IOCTL 0x{code:08X} aikakatkaisu/virhe ({ctypes.get_last_error()})")
            return out.value
        finally:
            kernel32.CloseHandle(ov.hEvent)

    def version(self) -> int:
        return self._ioctl(IOCTL_VERSION)

    def update(self) -> None:
        self._ioctl(IOCTL_UPDATE)

    def add(self) -> int:
        index = self._ioctl(IOCTL_ADD)
        self.update()
        return index

    def remove(self, index: int) -> None:
        self._ioctl(IOCTL_REMOVE, index.to_bytes(2, "big"))  # 16-bittinen BE-indeksi
        self.update()

    def close(self) -> None:
        if self.handle:
            kernel32.CloseHandle(self.handle)
            self.handle = None


# ------------------------------------------------- Näyttöasetukset ----
def _parsec_displays() -> dict[str, bool]:
    """Palauttaa {\\\\.\\DISPLAYn: kiinnitetty_työpöytään} Parsec-näytöille, joilla on monitori."""
    result = {}
    i = 0
    while True:
        dd = DISPLAY_DEVICEW(cb=ctypes.sizeof(DISPLAY_DEVICEW))
        if not user32.EnumDisplayDevicesW(None, i, ctypes.byref(dd), 0):
            break
        i += 1
        if dd.DeviceString != ADAPTER_NAME:
            continue
        mon = DISPLAY_DEVICEW(cb=ctypes.sizeof(DISPLAY_DEVICEW))
        if user32.EnumDisplayDevicesW(dd.DeviceName, 0, ctypes.byref(mon), 0):
            result[dd.DeviceName] = bool(dd.StateFlags & DISPLAY_DEVICE_ATTACHED_TO_DESKTOP)
    return result


def _attached_rects(exclude: str | None = None) -> list[tuple[int, int, int, int]]:
    rects = []
    i = 0
    while True:
        dd = DISPLAY_DEVICEW(cb=ctypes.sizeof(DISPLAY_DEVICEW))
        if not user32.EnumDisplayDevicesW(None, i, ctypes.byref(dd), 0):
            break
        i += 1
        if dd.DeviceName == exclude or not dd.StateFlags & DISPLAY_DEVICE_ATTACHED_TO_DESKTOP:
            continue
        r = display_rect(dd.DeviceName)
        if r:
            rects.append(r)
    return rects


def display_rect(device: str) -> tuple[int, int, int, int] | None:
    """(vasen, ylä, leveys, korkeus) virtuaalityöpöydän fyysisinä pikseleinä."""
    dm = DEVMODEW(dmSize=ctypes.sizeof(DEVMODEW))
    if not user32.EnumDisplaySettingsW(device, ENUM_CURRENT_SETTINGS, ctypes.byref(dm)):
        return None
    if dm.dmPelsWidth == 0:
        return None
    return dm.dmPositionX, dm.dmPositionY, dm.dmPelsWidth, dm.dmPelsHeight


def set_mode(device: str, width: int, height: int, hz: int) -> None:
    others = _attached_rects(exclude=device)
    x = max((l + w for l, t, w, h in others), default=0)  # oikealle muiden näyttöjen viereen
    dm = DEVMODEW(dmSize=ctypes.sizeof(DEVMODEW))
    dm.dmFields = DM_PELSWIDTH | DM_PELSHEIGHT | DM_DISPLAYFREQUENCY | DM_POSITION | DM_BITSPERPEL
    dm.dmPelsWidth, dm.dmPelsHeight, dm.dmDisplayFrequency = width, height, hz
    dm.dmBitsPerPel = 32
    dm.dmPositionX, dm.dmPositionY = x, 0
    rc = user32.ChangeDisplaySettingsExW(device, ctypes.byref(dm), None, CDS_UPDATEREGISTRY | CDS_NORESET, None)
    if rc != 0:
        raise VddError(f"Näyttötilan {width}x{height}@{hz} asetus epäonnistui (koodi {rc})")
    user32.ChangeDisplaySettingsExW(None, None, None, 0, None)


# ------------------------------------------- Mukautetut resoluutiot ----
def _read_slot(slot: int) -> dict | None:
    try:
        with winreg.OpenKey(winreg.HKEY_LOCAL_MACHINE, rf"{REG_PATH}\{slot}") as k:
            return {n: winreg.QueryValueEx(k, n)[0] for n in ("width", "height", "hz")}
    except OSError:
        return None


def _write_slot(slot: int, values: dict) -> None:
    with winreg.CreateKeyEx(winreg.HKEY_LOCAL_MACHINE, rf"{REG_PATH}\{slot}", 0,
                            winreg.KEY_SET_VALUE) as k:
        for name in ("width", "height", "hz"):
            winreg.SetValueEx(k, name, 0, winreg.REG_DWORD, int(values[name]))


def _delete_slot(slot: int) -> None:
    try:
        winreg.DeleteKey(winreg.HKEY_LOCAL_MACHINE, rf"{REG_PATH}\{slot}")
    except OSError:
        pass


def is_preset(width: int, height: int, hz: int) -> bool:
    return hz in PRESETS.get((width, height), ())


# ------------------------------------------------- Virtuaalinäyttö ----
class VirtualDisplay:
    """Luo virtuaalinäytön pyydetyllä resoluutiolla ja poistaa sen stop()-kutsussa."""

    def __init__(self, width: int, height: int, hz: int = 60, custom_slot: int = 4):
        self.width, self.height, self.hz = width, height, hz
        self.custom_slot = custom_slot
        self.device: str | None = None
        self.index: int | None = None
        self._vdd: ParsecVDD | None = None
        self._stop = threading.Event()
        self._pinger: threading.Thread | None = None
        self._slot_backup: dict | None = None
        self._slot_written = False

    def start(self) -> tuple[int, int, int, int]:
        if not is_preset(self.width, self.height, self.hz):
            if not 0 <= self.custom_slot < MAX_CUSTOM_SLOTS:
                raise VddError("custom_resolution_slot pitää olla 0–4")
            self._slot_backup = _read_slot(self.custom_slot)
            _write_slot(self.custom_slot, {"width": self.width, "height": self.height, "hz": self.hz})
            self._slot_written = True
            log.info("Mukautettu tila %dx%d@%d kirjoitettu rekisteripaikkaan %d",
                     self.width, self.height, self.hz, self.custom_slot)

        before = _parsec_displays()
        self._vdd = ParsecVDD()
        log.info("Parsec VDD -ajurin versio 0.%d", self._vdd.version())
        self.index = self._vdd.add()
        self._pinger = threading.Thread(target=self._ping_loop, name="vdd-ping", daemon=True)
        self._pinger.start()

        # Ajuri voi näkyä useana \\.\DISPLAYn-laitteena: valitaan ensisijaisesti juuri
        # työpöytään liitetty laite, muuten (3 s jälkeen) mikä tahansa uusi laite.
        num = lambda name: int("".join(c for c in name if c.isdigit()) or 0)  # noqa: E731
        t0 = time.monotonic()
        while time.monotonic() - t0 < 10:
            now = _parsec_displays()
            attached = [d for d, a in now.items() if a and not before.get(d, False)]
            if attached:
                self.device = min(attached, key=num)
                break
            if time.monotonic() - t0 > 3:
                new = [d for d in now if d not in before]
                if new:
                    self.device = min(new, key=num)
                    break
            time.sleep(0.1)
        if not self.device:
            self.stop()
            raise VddError("Virtuaalinäyttö ei ilmestynyt järjestelmään")

        last_err = None
        for _ in range(20):  # näyttö ei välttämättä ole heti valmis tilanvaihtoon
            try:
                set_mode(self.device, self.width, self.height, self.hz)
                rect = display_rect(self.device)
                if rect and rect[2:] == (self.width, self.height):
                    log.info("Virtuaalinäyttö %s: %dx%d @ (%d,%d)", self.device,
                             rect[2], rect[3], rect[0], rect[1])
                    return rect
            except VddError as e:
                last_err = e
            time.sleep(0.25)
        self.stop()
        raise last_err or VddError("Virtuaalinäytön resoluutiota ei saatu asetettua")

    def rect(self) -> tuple[int, int, int, int] | None:
        return display_rect(self.device) if self.device else None

    def _ping_loop(self) -> None:
        while not self._stop.wait(0.05):
            try:
                self._vdd.update()
            except Exception as e:  # noqa: BLE001
                log.warning("VDD-ping epäonnistui: %s", e)

    def stop(self) -> None:
        self._stop.set()
        if self._pinger:
            self._pinger.join(timeout=1)
        if self._vdd:
            try:
                if self.index is not None:
                    self._vdd.remove(self.index)
                    log.info("Virtuaalinäyttö poistettu")
            except VddError as e:
                log.warning("Näytön poisto epäonnistui: %s", e)
            self._vdd.close()
            self._vdd = None
        if self._slot_written:
            if self._slot_backup:
                _write_slot(self.custom_slot, self._slot_backup)
            else:
                _delete_slot(self.custom_slot)
            self._slot_written = False
