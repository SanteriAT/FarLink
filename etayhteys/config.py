"""Asetustiedostojen luku ja tallennus."""
from __future__ import annotations

import json
import os
import sys
from pathlib import Path

if getattr(sys, "frozen", False):
    BASE_DIR = Path(sys.executable).resolve().parent
else:
    BASE_DIR = Path(__file__).resolve().parent.parent

DATA_DIR = Path(os.environ.get("ETAYHTEYS_DATA") or BASE_DIR / "data")

SERVER_DEFAULTS = {
    "listen_address": "0.0.0.0",
    "port": 47900,
    "rules": [],
    "password": None,
    "max_width": 7680,
    "max_height": 4320,
    "max_fps": 60,
    "custom_resolution_slot": 4,
    "firewall_rule_name": "Paikallinen etäyhteys (palvelin)",
}

CLIENT_DEFAULTS = {
    "rules": [],
    "source_ip": None,
    "last": {"host": "", "port": 47900, "width": 1920, "height": 1080, "hz": 60,
             "fps": 30, "quality": 70},
}


def _path(name: str) -> Path:
    return DATA_DIR / name


def load(name: str, defaults: dict) -> dict:
    p = _path(name)
    data = json.loads(p.read_text(encoding="utf-8")) if p.exists() else {}
    merged = json.loads(json.dumps(defaults))
    for k, v in data.items():
        if isinstance(v, dict) and isinstance(merged.get(k), dict):
            merged[k].update(v)
        else:
            merged[k] = v
    return merged


def save(name: str, data: dict) -> None:
    DATA_DIR.mkdir(parents=True, exist_ok=True)
    p = _path(name)
    tmp = p.with_suffix(".tmp")
    tmp.write_text(json.dumps(data, indent=2, ensure_ascii=False), encoding="utf-8")
    os.replace(tmp, p)
