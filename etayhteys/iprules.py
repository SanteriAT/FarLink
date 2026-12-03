"""IP-säännöt: yhteys sallitaan vain, jos jokin sääntö kattaa parin (lähde-IP, kohde-IP).

Sääntö on muotoa {"from": "192.168.1.20", "to": "192.168.1.10"}. Kumpikin kenttä
voi olla yksittäinen osoite tai CIDR-verkko (esim. "192.168.1.0/24").
Jos sääntöjä ei ole, kaikki yhteydet estetään (oletuksena kielto).
"""
from __future__ import annotations

import ipaddress
from dataclasses import dataclass

Network = ipaddress.IPv4Network | ipaddress.IPv6Network
Address = ipaddress.IPv4Address | ipaddress.IPv6Address


def normalize_ip(ip: str) -> Address:
    addr = ipaddress.ip_address(ip.split("%", 1)[0])  # poista mahdollinen IPv6-scope
    if isinstance(addr, ipaddress.IPv6Address) and addr.ipv4_mapped:
        return addr.ipv4_mapped
    return addr


def parse_network(text: str) -> Network:
    return ipaddress.ip_network(text.strip(), strict=False)


@dataclass(frozen=True)
class Rule:
    src: Network
    dst: Network

    def matches(self, src: Address, dst: Address) -> bool:
        return (src.version == self.src.version and src in self.src
                and dst.version == self.dst.version and dst in self.dst)

    def to_dict(self) -> dict:
        return {"from": str(self.src), "to": str(self.dst)}

    def __str__(self) -> str:
        return f"{self.src}  →  {self.dst}"


def parse_rules(items: list[dict]) -> list[Rule]:
    rules = []
    for i, item in enumerate(items or []):
        try:
            rules.append(Rule(parse_network(item["from"]), parse_network(item["to"])))
        except (KeyError, ValueError) as e:
            raise ValueError(f"Virheellinen IP-sääntö #{i + 1} ({item!r}): {e}") from e
    return rules


def is_allowed(rules: list[Rule], src_ip: str, dst_ip: str) -> bool:
    try:
        src, dst = normalize_ip(src_ip), normalize_ip(dst_ip)
    except ValueError:
        return False
    return any(r.matches(src, dst) for r in rules)
