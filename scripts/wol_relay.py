#!/usr/bin/env python3
"""
WoL relay — run on an always-on machine at home (e.g. your laptop).

Your phone calls this over Tailscale HTTPS; the relay sends the UDP magic
packet on the local LAN to wake another PC.

Setup (on the laptop):
  1. Tailscale connected.
  2. Set optional secret: set WOL_RELAY_CODE=your-secret
  3. python scripts/wol_relay.py
  4. Task Scheduler at logon if you want it always up.

Phone app: Settings → WoL relay hostname = this laptop's Tailscale name.
"""

from __future__ import annotations

import json
import os
import re
import socket
import sys
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
if str(ROOT) not in sys.path:
    sys.path.insert(0, str(ROOT))

LOCAL_PORT = int(os.environ.get("WOL_RELAY_PORT", "8767"))
HTTPS_PORT = 8458
RELAY_CODE = (os.environ.get("WOL_RELAY_CODE") or "").strip()
MAC_RE = re.compile(r"^([0-9a-fA-F]{2}[:-]){5}[0-9a-fA-F]{2}$")


def parse_mac(text: str) -> bytes:
    trimmed = text.strip()
    if not MAC_RE.match(trimmed):
        raise ValueError("MAC must look like aa-bb-cc-dd-ee-ff")
    hex_digits = re.sub(r"[^0-9a-fA-F]", "", trimmed)
    return bytes(int(hex_digits[i : i + 2], 16) for i in range(0, 12, 2))


def build_magic_packet(mac: bytes) -> bytes:
    if len(mac) != 6:
        raise ValueError("MAC must be 6 bytes")
    packet = bytearray(6 + 16 * 6)
    for i in range(6):
        packet[i] = 0xFF
    for block in range(16):
        off = 6 + block * 6
        packet[off : off + 6] = mac
    return bytes(packet)


def send_wol(mac: str, broadcast: str, port: int) -> tuple[int, str, int]:
    if port < 1 or port > 65535:
        raise ValueError("UDP port must be 1–65535")
    dest = broadcast.strip() or "255.255.255.255"
    packet = build_magic_packet(parse_mac(mac))
    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    try:
        sock.setsockopt(socket.SOL_SOCKET, socket.SO_BROADCAST, 1)
        sent = sock.sendto(packet, (dest, port))
    finally:
        sock.close()
    if sent != len(packet):
        raise OSError(f"only sent {sent} of {len(packet)} bytes")
    return sent, dest, port


class _Handler(BaseHTTPRequestHandler):
    def log_message(self, format: str, *args) -> None:
        sys.stderr.write("%s - %s\n" % (self.address_string(), format % args))

    def _json(self, status: int, body: dict) -> None:
        raw = json.dumps(body).encode("utf-8")
        self.send_response(status)
        self.send_header("Content-Type", "application/json")
        self.send_header("Content-Length", str(len(raw)))
        self.end_headers()
        self.wfile.write(raw)

    def do_GET(self) -> None:
        if self.path.rstrip("/") == "/api/health":
            self._json(200, {"ok": True, "service": "wol_relay"})
            return
        self._json(404, {"ok": False, "error": "not found"})

    def do_POST(self) -> None:
        if self.path.rstrip("/") != "/api/wake":
            self._json(404, {"ok": False, "error": "not found"})
            return
        if RELAY_CODE:
            got = (self.headers.get("X-Access-Code") or "").strip()
            if got != RELAY_CODE:
                self._json(401, {"ok": False, "error": "invalid access code"})
                return
        try:
            length = int(self.headers.get("Content-Length") or "0")
        except ValueError:
            length = 0
        try:
            payload = json.loads(self.rfile.read(length) or b"{}")
        except json.JSONDecodeError:
            self._json(400, {"ok": False, "error": "invalid JSON"})
            return
        if not isinstance(payload, dict):
            self._json(400, {"ok": False, "error": "invalid body"})
            return
        mac = str(payload.get("mac_address") or payload.get("mac") or "").strip()
        broadcast = str(payload.get("broadcast") or "255.255.255.255").strip()
        try:
            port = int(payload.get("port") or 9)
        except (TypeError, ValueError):
            port = 9
        if not mac:
            self._json(400, {"ok": False, "error": "mac_address required"})
            return
        try:
            sent, dest, port = send_wol(mac, broadcast, port)
        except (ValueError, OSError) as exc:
            self._json(400, {"ok": False, "error": str(exc)})
            return
        self._json(
            200,
            {
                "ok": True,
                "bytes_sent": sent,
                "destination": dest,
                "port": port,
            },
        )


def _expose_tailscale() -> None:
    try:
        from core.services.tailscale_service import TailscaleService

        ts = TailscaleService()
        if not ts.get_status().get("running"):
            print("Tailscale is not connected — relay is LAN-only on 127.0.0.1 until you connect.")
            return
        ok, msg = ts.enable_app_serve("wol_relay", LOCAL_PORT, https_port=HTTPS_PORT)
        if ok:
            print(f"Tailscale HTTPS :{HTTPS_PORT} → http://127.0.0.1:{LOCAL_PORT}")
        else:
            print(f"Tailscale serve not configured: {msg}")
    except Exception as exc:
        print(f"Tailscale serve skipped: {exc}")


def main() -> int:
    server = ThreadingHTTPServer(("127.0.0.1", LOCAL_PORT), _Handler)
    print(f"WoL relay on http://127.0.0.1:{LOCAL_PORT} (POST /api/wake)")
    if RELAY_CODE:
        print("Access code required (X-Access-Code).")
    _expose_tailscale()
    print("Press Ctrl+C to stop.")
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        print("\nStopping.")
    finally:
        server.server_close()
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
