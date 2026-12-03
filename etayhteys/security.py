"""TLS-varmenne, sormenjäljet ja salasanapohjainen haaste–vastaus-tunnistus."""
from __future__ import annotations

import datetime
import hashlib
import hmac
import os
import secrets
import ssl
from pathlib import Path

PBKDF2_ITERATIONS = 300_000


def ensure_server_cert(directory: Path) -> tuple[Path, Path]:
    """Luo itse allekirjoitetun varmenteen ensimmäisellä käynnistyskerralla."""
    cert, key = directory / "server_cert.pem", directory / "server_key.pem"
    if cert.exists() and key.exists():
        return cert, key

    from cryptography import x509
    from cryptography.hazmat.primitives import hashes, serialization
    from cryptography.hazmat.primitives.asymmetric import ec
    from cryptography.x509.oid import NameOID

    pkey = ec.generate_private_key(ec.SECP256R1())
    name = x509.Name([x509.NameAttribute(NameOID.COMMON_NAME, "Paikallinen etayhteys")])
    now = datetime.datetime.now(datetime.timezone.utc)
    certificate = (
        x509.CertificateBuilder()
        .subject_name(name).issuer_name(name)
        .public_key(pkey.public_key())
        .serial_number(x509.random_serial_number())
        .not_valid_before(now - datetime.timedelta(days=1))
        .not_valid_after(now + datetime.timedelta(days=3650))
        .sign(pkey, hashes.SHA256())
    )
    directory.mkdir(parents=True, exist_ok=True)
    key.write_bytes(pkey.private_bytes(serialization.Encoding.PEM,
                                       serialization.PrivateFormat.PKCS8,
                                       serialization.NoEncryption()))
    cert.write_bytes(certificate.public_bytes(serialization.Encoding.PEM))
    return cert, key


def fingerprint_der(der: bytes) -> str:
    return hashlib.sha256(der).hexdigest()


def fingerprint_pem(path: Path) -> str:
    return fingerprint_der(ssl.PEM_cert_to_DER_cert(path.read_text()))


def pretty_fingerprint(fp: str) -> str:
    return ":".join(fp[i:i + 2] for i in range(0, len(fp), 2)).upper()


def server_ssl_context(cert: Path, key: Path) -> ssl.SSLContext:
    ctx = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
    ctx.minimum_version = ssl.TLSVersion.TLSv1_3
    ctx.load_cert_chain(cert, key)
    return ctx


def client_ssl_context() -> ssl.SSLContext:
    # Varmenne tarkistetaan sormenjäljen perusteella (pinning), ei CA-ketjulla.
    ctx = ssl.SSLContext(ssl.PROTOCOL_TLS_CLIENT)
    ctx.minimum_version = ssl.TLSVersion.TLSv1_3
    ctx.check_hostname = False
    ctx.verify_mode = ssl.CERT_NONE
    return ctx


def new_password_record(password: str) -> dict:
    salt = os.urandom(16)
    key = derive_key(password, salt, PBKDF2_ITERATIONS)
    return {"salt": salt.hex(), "iterations": PBKDF2_ITERATIONS, "key": key.hex()}


def derive_key(password: str, salt: bytes, iterations: int) -> bytes:
    return hashlib.pbkdf2_hmac("sha256", password.encode("utf-8"), salt, iterations)


def new_nonce() -> bytes:
    return secrets.token_bytes(32)


def make_proof(key: bytes, nonce: bytes, server_fp: str) -> str:
    """Todiste sidotaan palvelimen varmenteeseen, joten välistävetohyökkäys ei toimi."""
    return hmac.new(key, b"etayhteys-v1|" + nonce + bytes.fromhex(server_fp),
                    hashlib.sha256).hexdigest()


def verify_proof(key: bytes, nonce: bytes, server_fp: str, proof: str) -> bool:
    return hmac.compare_digest(make_proof(key, nonce, server_fp), str(proof))
