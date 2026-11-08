"""Short-lived phone passes, signed with the Secure Vault key.

A paired phone with a pass may call only the capabilities on that pass
until it expires. Revoke drops the grant immediately. A phone that has
never been given a pass keeps today's access.

While any phone is pass-scoped, unidentified requests cannot open the
vault, the desktop stream, server control, Quick Send, Gaming Hub, or
AI Chat. Music and the soundboard still require a pass only when the
phone identifies itself.
"""

from __future__ import annotations

import hashlib
import hmac
import json
import os
import secrets
import time
from datetime import datetime, timedelta
from pathlib import Path

from core import paths

FILE = Path(paths.data_path("phone_passes", "passes.json"))

# Loopback ports that stay reachable so a phone can still open the hub
# and pair. Everything else on a scoped phone needs a capability.
OPEN_PORTS = {8773, 8799}

# Default bind ports. Servers also set httpd.capability so a changed
# local port still maps to the right grant.
PORT_CAPABILITIES = {
    8765: "vault",
    8766: "music",
    8767: "media_downloader",
    8768: "notes",
    8769: "send",
    8770: "games",
    8771: "server_console",
    8447: "soundboard",
    8777: "ai_chat",
    8780: "stream",
    8782: "house_labels",
}

# Closed to unidentified phones once any pass exists.
SENSITIVE = frozenset({
    "vault",
    "stream",
    "server_console",
    "send",
    "games",
    "ai_chat",
})

CAPABILITIES = (
    ("music", "Media Player", "Play, pause, and stream the library"),
    ("soundboard", "Soundboard", "Trigger clips on this PC"),
    ("send", "Quick Send", "Move files between the phone and this PC"),
    ("notes", "Notes", "Read and edit notes"),
    ("media_downloader", "Media Downloader", "Queue downloads"),
    ("vault", "Secure Vault", "Passwords and authenticator codes"),
    ("stream", "Desktop stream", "See and control this PC's screen"),
    ("server_console", "Server console", "Dedicated server console and control"),
    ("games", "Gaming Hub", "Launch games on this PC"),
    ("ai_chat", "AI Chat", "Talk to the agent from the phone"),
    ("house_labels", "House Labels", "See where labeled things are kept"),
)

_LABELS = {key: label for key, label, _desc in CAPABILITIES}
_KNOWN = set(_LABELS)


def label(capability: str) -> str:
    return _LABELS.get(capability, capability or "that service")


def vault_ready() -> bool:
    from core.services.crypto_service import CryptoService

    return os.path.exists(CryptoService.KEY_FILE)


def _vault_key() -> bytes:
    from core.services.crypto_service import CryptoService

    if not os.path.exists(CryptoService.KEY_FILE):
        raise FileNotFoundError("Secure Vault key is not set up.")
    key = CryptoService().key
    if isinstance(key, str):
        return key.encode("utf-8")
    return bytes(key)


def _empty() -> dict:
    return {"devices": {}, "passes": []}


def load() -> dict:
    try:
        data = json.loads(FILE.read_text(encoding="utf-8"))
    except (OSError, json.JSONDecodeError):
        return _empty()
    if not isinstance(data, dict):
        return _empty()
    devices = data.get("devices")
    passes = data.get("passes")
    if not isinstance(devices, dict):
        devices = {}
    if not isinstance(passes, list):
        passes = []
    return {"devices": devices, "passes": passes}


def save(data: dict) -> None:
    FILE.parent.mkdir(parents=True, exist_ok=True)
    FILE.write_text(json.dumps(data, indent=2), encoding="utf-8")


def _sign(device_id: str, capabilities: list[str], expires: int, pass_id: str) -> str:
    msg = "|".join([
        pass_id,
        device_id,
        ",".join(sorted(capabilities)),
        str(int(expires)),
    ]).encode("utf-8")
    return hmac.new(_vault_key(), msg, hashlib.sha256).hexdigest()


def _valid_signature(row: dict) -> bool:
    try:
        expect = _sign(
            str(row.get("device_id") or ""),
            list(row.get("capabilities") or []),
            int(row.get("expires") or 0),
            str(row.get("id") or ""),
        )
    except Exception:
        return False
    got = str(row.get("signature") or "")
    return bool(got) and hmac.compare_digest(got, expect)


def is_scoped(device_id: str) -> bool:
    device = load()["devices"].get(device_id) or {}
    return bool(device.get("scoped"))


def any_scoped() -> bool:
    for device in load()["devices"].values():
        if isinstance(device, dict) and device.get("scoped"):
            return True
    return False


def allows(device_id: str, capability: str) -> bool:
    if not is_scoped(device_id):
        return True
    now = time.time()
    for row in load()["passes"]:
        if not isinstance(row, dict):
            continue
        if row.get("device_id") != device_id or row.get("revoked"):
            continue
        if float(row.get("expires") or 0) <= now:
            continue
        if capability not in (row.get("capabilities") or []):
            continue
        if _valid_signature(row):
            return True
    return False


def access_decision(device_id: str, capability: str | None, port: int) -> tuple[bool, str]:
    """Whether this phone request may proceed. Empty device_id means unidentified."""
    if device_id and is_scoped(device_id):
        if capability is None:
            if int(port or 0) in OPEN_PORTS:
                return True, ""
            return False, "This phone's pass does not allow that service."
        if allows(device_id, capability):
            return True, ""
        return False, f"This phone's pass does not include {label(capability)}."
    if not device_id and capability in SENSITIVE and any_scoped():
        return False, (
            "Pair this phone. A pass is active, so an unidentified phone cannot use "
            + label(capability)
            + "."
        )
    return True, ""


def resolve_capability(handler, path: str = "") -> tuple[str | None, int]:
    server = getattr(handler, "server", None)
    port = 0
    try:
        port = int(server.server_address[1])
    except Exception:
        port = 0
    tagged = getattr(server, "capability", None)
    if isinstance(tagged, str) and tagged in _KNOWN:
        return tagged, port
    if path.startswith("/api/stream"):
        return "music", port
    return PORT_CAPABILITIES.get(port), port


def expiry_for(preset: str, now: datetime | None = None) -> int:
    """preset is sunday, 24h, 7d, or 30d."""
    moment = now or datetime.now()
    key = (preset or "sunday").strip().lower()
    if key in ("24h", "24", "day"):
        target = moment + timedelta(hours=24)
    elif key in ("7d", "7", "week"):
        target = moment + timedelta(days=7)
    elif key in ("30d", "30", "month"):
        target = moment + timedelta(days=30)
    else:
        days = (6 - moment.weekday()) % 7
        target = (moment + timedelta(days=days)).replace(
            hour=23, minute=59, second=59, microsecond=0
        )
        if target <= moment:
            target = target + timedelta(days=7)
    return int(target.timestamp())


def _clean_capabilities(capabilities) -> list[str]:
    if isinstance(capabilities, str):
        capabilities = [part.strip() for part in capabilities.split(",")]
    cleaned = []
    for cap in capabilities or []:
        cap = str(cap or "").strip()
        if cap in _KNOWN and cap not in cleaned:
            cleaned.append(cap)
    return cleaned


def mint(device_id: str, capabilities, preset: str = "sunday", label_text: str = "") -> dict:
    device_id = (device_id or "").strip()
    if not device_id:
        return {"ok": False, "error": "Choose a paired phone."}
    caps = _clean_capabilities(capabilities)
    if not caps:
        return {"ok": False, "error": "Pick at least one capability."}
    if not vault_ready():
        return {"ok": False, "error": "Set up Secure Vault first. Passes are signed with its key."}
    expires = expiry_for(preset)
    pass_id = secrets.token_hex(8)
    try:
        signature = _sign(device_id, caps, expires, pass_id)
    except Exception as exc:
        return {"ok": False, "error": f"Could not sign the pass with the vault key: {exc}"}
    data = load()
    devices = data["devices"]
    current = devices.get(device_id) if isinstance(devices.get(device_id), dict) else {}
    current["scoped"] = True
    if label_text:
        current["label"] = label_text.strip()
    devices[device_id] = current
    row = {
        "id": pass_id,
        "device_id": device_id,
        "label": (label_text or "").strip(),
        "capabilities": caps,
        "expires": expires,
        "revoked": False,
        "created": int(time.time()),
        "signature": signature,
    }
    data["passes"].append(row)
    save(data)
    return {"ok": True, "pass": _public(row)}


def revoke(pass_id: str) -> dict:
    pass_id = (pass_id or "").strip()
    data = load()
    found = False
    for row in data["passes"]:
        if isinstance(row, dict) and row.get("id") == pass_id:
            row["revoked"] = True
            found = True
    if not found:
        return {"ok": False, "error": "No pass with that id."}
    save(data)
    return {"ok": True, "revoked": pass_id}


def lift(device_id: str) -> dict:
    """Remove the allow-list. This phone goes back to normal tailnet access."""
    device_id = (device_id or "").strip()
    data = load()
    device = data["devices"].get(device_id)
    if isinstance(device, dict):
        device["scoped"] = False
    for row in data["passes"]:
        if isinstance(row, dict) and row.get("device_id") == device_id:
            row["revoked"] = True
    save(data)
    return {"ok": True, "device_id": device_id, "scoped": False}


def list_passes() -> list[dict]:
    now = time.time()
    out = []
    for row in load()["passes"]:
        if isinstance(row, dict):
            out.append(_public(row, now))
    out.sort(key=lambda item: item.get("expires") or 0, reverse=True)
    return out


def _public(row: dict, now: float | None = None) -> dict:
    now = time.time() if now is None else now
    expires = int(row.get("expires") or 0)
    revoked = bool(row.get("revoked"))
    signed = _valid_signature(row) if vault_ready() else False
    active = (not revoked) and signed and expires > now
    return {
        "id": row.get("id"),
        "device_id": row.get("device_id"),
        "label": row.get("label") or "",
        "capabilities": list(row.get("capabilities") or []),
        "expires": expires,
        "expires_label": datetime.fromtimestamp(expires).strftime("%a %b %d, %I:%M %p") if expires else "",
        "revoked": revoked,
        "active": active,
        "created": row.get("created"),
    }
