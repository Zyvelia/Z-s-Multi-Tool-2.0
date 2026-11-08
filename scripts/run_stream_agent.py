#!/usr/bin/env python3
"""
Headless Stream Service — wake/power/screen/WebRTC without the full Qt UI.

Usage:
  python scripts/run_stream_agent.py

Run at Windows logon via Task Scheduler if you want phone control while the
main app is closed. Tailscale must already be connected on the machine.
"""

from __future__ import annotations

import signal
import sys
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
if str(ROOT) not in sys.path:
    sys.path.insert(0, str(ROOT))


class _Manager:
    """Minimal holder for stream_service_web_server."""


def main() -> int:
    from core.services.tailscale_service import TailscaleService
    from modules.Network.stream_service import autostart

    mgr = _Manager()
    ts = TailscaleService()
    status = ts.get_status()
    if not status.get("running"):
        print("Tailscale is not connected. Connect first, then rerun this agent.")
        return 1

    ok, msg = autostart.start_stream_remote(mgr, ts)
    if not ok:
        print(f"Failed to start Stream Service remote: {msg}")
        return 1

    server = getattr(mgr, "stream_service_web_server", None)
    port = getattr(server, "port", None)
    print(f"Stream agent running on 127.0.0.1:{port} (tailnet HTTPS {autostart.HTTPS_PORT}).")
    print("Press Ctrl+C to stop.")

    def _stop(*_args):
        try:
            ts.disable_app_serve("stream", https_port=autostart.HTTPS_PORT)
        except Exception:
            pass
        if server is not None:
            server.stop()
        sys.exit(0)

    signal.signal(signal.SIGINT, _stop)
    if hasattr(signal, "SIGTERM"):
        signal.signal(signal.SIGTERM, _stop)

    while True:
        time.sleep(3600)


if __name__ == "__main__":
    raise SystemExit(main())
