# core/services/hub_service.py
#
# Builds the Hub HTML file and serves it through a tiny local HTTP server.
# Tailscale proxies that loopback server at the device's default tailnet address
# (https://<this-device>.<tailnet>/). This avoids Windows admin requirements for
# path-based `tailscale serve` targets.
# It's just a links page — three buttons, one per app, each pointing at that
# app's own fixed HTTPS port (see APP_HTTPS_PORTS in tailscale_service.py).
#
# The Hub only links out to each app's own fixed HTTPS port, so the individual
# module servers remain isolated and keep their root-relative API paths intact.

import html
import importlib
import time
from pathlib import Path

from core import paths

HUB_HTML_PATH = paths.data_path("tailscale", "hub.html")
_HUB_CONTEXT = {"manager": None, "hostname": ""}


def bind_hub_context(manager=None, hostname=""):
    """Let the landing-page server rebuild from the live ZMod registry."""
    if manager is not None:
        _HUB_CONTEXT["manager"] = manager
    if hostname:
        _HUB_CONTEXT["hostname"] = hostname


def _live_from_manager():
    manager = _HUB_CONTEXT.get("manager")
    if manager is None:
        return None
    from core.services import remote_registry

    services = remote_registry.get_remote_services(manager)
    hostname = _HUB_CONTEXT.get("hostname") or "this-device"
    serving = set()
    try:
        tailscale = manager.container.tailscale_service
        extra = [item["https_port"] for item in services]
        serving = tailscale.get_serving_ports(extra_ports=extra)
        hostname = tailscale.get_status().get("hostname") or hostname
    except Exception:
        serving = set()
    live = []
    for item in services:
        if not item.get("hub_card", True):
            continue
        live.append({
            "service_id": item["service_id"],
            "name": item["name"],
            "icon": item["icon"],
            "desc": item["desc"],
            "https_port": item["https_port"],
            "live": item["https_port"] in serving,
        })
    return hostname, live

# (app_key, label, icon, blurb) — must match APP_HTTPS_PORTS in tailscale_service.py
APPS = [
    ("vault", "Security Vault", "🔒", "Passwords + authenticator codes"),
    ("music", "Music Player", "🎵", "Stream your library"),
    ("yt", "YouTube Downloader", "⬇️", "Send a link, get a download"),
    ("notes", "Notes", "📝", "Read and edit your notes"),
    ("games", "Gaming Hub", "🎮", "Launch a game on this PC"),
    ("gsm", "Game servers", "🖥", "Start / stop dedicated servers"),
    ("soundboard", "Soundboard", "🔊", "Play a sound out loud"),
    ("send", "Quick Send", "📤", "Send files to/from this PC"),
    ("arcade", "Arcade", "🕹️", "Browser games — Pong and more"),
    ("chat", "AI Chat", "🤖", "Talk to the same model / agent as the PC"),
    ("stream", "Stream Service", "📺", "Wake & control this PC"),
]


def _recent_quick_send(limit: int = 5) -> list[dict]:
    try:
        storage = importlib.import_module("modules.Network.quick_send.storage")
        return list(storage.get_received_log()[:limit])
    except Exception:
        return []


def _time_ago(ts: float) -> str:
    if not ts:
        return ""
    delta = max(0, int(time.time() - ts))
    if delta < 60:
        return "just now"
    if delta < 3600:
        return f"{delta // 60}m ago"
    if delta < 86400:
        return f"{delta // 3600}h ago"
    return f"{delta // 86400}d ago"


def _inbox_html(live_apps) -> str:
    live_ids = {item.get("service_id") if isinstance(item, dict) else item for item in (live_apps or [])}
    if "quick_send" not in live_ids and "send" not in live_ids:
        return ""
    entries = _recent_quick_send(5)
    if not entries:
        return (
            '<div class="inbox">'
            '<div class="inbox-title">📥 Quick Send inbox</div>'
            '<div class="inbox-empty">No files received yet — send from your phone when Quick Send is live.</div>'
            '</div>'
        )
    rows = []
    for entry in entries:
        name = html.escape(str(entry.get("filename") or "file"))
        when = html.escape(_time_ago(entry.get("received_at", 0)))
        rows.append(f'<div class="inbox-row"><span class="fname">{name}</span><span class="when">{when}</span></div>')
    return (
        '<div class="inbox">'
        '<div class="inbox-title">📥 Recent from Quick Send</div>'
        + "".join(rows)
        + '<div class="inbox-hint">Open Quick Send on your phone to send more files.</div>'
        '</div>'
    )


def build_hub_html(hostname, live_apps):
    """Build the phone-facing landing page from registered ZMod services."""
    from core.services.tailscale_service import APP_HTTPS_PORTS

    services = list(live_apps or [])
    # Backwards-compatible support for callers that still pass the old
    # ``["music", "yt"]`` shape.
    if services and not isinstance(services[0], dict):
        legacy = {key: (label, icon, blurb) for key, label, icon, blurb in APPS}
        converted = []
        for key in services:
            if key not in legacy:
                continue
            label, icon, blurb = legacy[key]
            converted.append({
                "service_id": key,
                "name": label,
                "icon": icon,
                "desc": blurb,
                "https_port": APP_HTTPS_PORTS.get(key, 0),
                "live": True,
            })
        services = converted

    cards = []
    for item in services:
        if item.get("hub_card") is False:
            continue
        key = str(item.get("service_id") or "")
        label = str(item.get("name") or key)
        icon = str(item.get("icon") or "📦")
        blurb = str(item.get("desc") or "Remote service")
        port = int(item.get("https_port") or APP_HTTPS_PORTS.get(key) or 0)
        if not port:
            continue
        live = bool(item.get("live", True))
        url = f"https://{hostname}:{port}/"
        status = (
            '<span class="dot on"></span>Live'
            if live else '<span class="dot off"></span>Off — start it from the app on your PC'
        )
        button = (
            f'<a class="card{"" if live else " disabled"}" href="{url}">'
            f'<div class="icon">{html.escape(icon)}</div>'
            f'<div class="info"><div class="label">{html.escape(label)}</div>'
            f'<div class="blurb">{html.escape(blurb)}</div>'
            f'<div class="status">{status}</div></div>'
            f'</a>'
        )
        cards.append(button)

    # Quick Send's inbox is a special landing-page convenience, but the
    # service itself is still discovered through the normal ZMod registry.
    inbox_live = [item.get("service_id") for item in services]
    return f"""<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1, maximum-scale=1">
<title>Remote Hub</title>
<style>
  :root {{
    --bg:#0f1115; --panel:#151922; --card:#1b2030; --accent:#a78bfa;
    --text:#e8ecf1; --muted:#8a93a6; --success:#3ecf8e; --off:#5a6273;
  }}
  * {{ box-sizing:border-box; }}
  body {{
    margin:0; background:var(--bg); color:var(--text);
    font-family:-apple-system,BlinkMacSystemFont,"Segoe UI",Roboto,sans-serif;
    -webkit-tap-highlight-color:transparent;
  }}
  .wrap {{ max-width:520px; margin:0 auto; padding:28px 16px 60px; }}
  h1 {{ font-size:22px; margin:0 0 4px; }}
  .sub {{ color:var(--muted); font-size:13px; margin-bottom:22px; }}
  .card {{
    display:flex; align-items:center; gap:14px;
    text-decoration:none; color:inherit; background:var(--card);
    border:1px solid #242a3a; border-radius:14px; padding:14px;
    margin-bottom:10px; transition:transform .12s, border-color .12s;
  }}
  .card:hover {{ border-color:#3a4258; transform:translateY(-1px); }}
  .card.disabled {{ opacity:.58; pointer-events:none; }}
  .icon {{ width:42px; height:42px; display:grid; place-items:center;
    background:var(--panel); border-radius:11px; font-size:21px; flex-shrink:0; }}
  .info {{ min-width:0; flex:1; }}
  .label {{ font-size:15px; font-weight:700; }}
  .blurb {{ color:var(--muted); font-size:12px; margin-top:3px; }}
  .status {{ font-size:12px; margin-top:6px; display:flex; align-items:center; color:var(--muted); }}
  .dot {{ width:8px; height:8px; border-radius:50%; display:inline-block; margin-right:6px; }}
  .dot.on {{ background:var(--success); }}
  .dot.off {{ background:var(--off); }}
  .foot {{ color:var(--muted); font-size:12px; margin-top:24px; text-align:center; }}
  .inbox {{
    background:var(--panel); border:1px solid #22283a; border-radius:14px;
    padding:14px 16px; margin-bottom:18px;
  }}
  .inbox-title {{ font-weight:700; font-size:15px; margin-bottom:10px; }}
  .inbox-empty, .inbox-hint {{ color:var(--muted); font-size:12px; margin-top:8px; }}
  .inbox-row {{
    display:flex; justify-content:space-between; gap:12px;
    padding:8px 0; border-top:1px solid #22283a; font-size:13px;
  }}
  .inbox-row:first-of-type {{ border-top:none; }}
  .fname {{ overflow:hidden; text-overflow:ellipsis; white-space:nowrap; }}
  .when {{ color:var(--muted); flex-shrink:0; font-size:12px; }}
</style>
</head>
<body>
<div class="wrap">
  <h1>Remote Hub</h1>
  <div class="sub">Installed ZMods that opted into Remote Hub are shown below. Access is through your Tailscale network.</div>
  {_inbox_html(inbox_live)}
  {''.join(cards)}
  <div class="foot">Uninstalling a Remote Hub-enabled ZMod removes it from this list after the app reloads its ZMod registry.</div>
</div>
</body>
</html>
"""


def write_hub_html(hostname, live_apps):
    """Build and persist the Remote Hub landing page.

    Kept as a separate function because the controller starts the local HTTP
    server from the generated HTML path.  This is also the compatibility API
    used by older Remote Hub controller builds.
    """
    html_text = build_hub_html(hostname, live_apps)
    path = Path(HUB_HTML_PATH)
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(html_text, encoding="utf-8")
    return str(path)


# Local loopback HTTP server for the Hub landing page. Tailscale proxies to
# this server instead of serving the HTML file directly, which avoids the
# Windows administrator requirement for path-based `tailscale serve`.
import threading
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

HUB_LOCAL_PORT = 8799
_HUB_HTTPD = None
_HUB_THREAD = None

class _HubHandler(BaseHTTPRequestHandler):
    def log_message(self, *_args):
        return

    def do_GET(self):
        if self.path.split("?", 1)[0] != "/":
            body = b"Not found"
            self.send_response(404)
            self.send_header("Content-Type", "text/plain; charset=utf-8")
            self.send_header("Content-Length", str(len(body)))
            self.end_headers()
            self.wfile.write(body)
            return
        try:
            built = _live_from_manager()
            if built is not None:
                hostname, live_apps = built
                body = build_hub_html(hostname, live_apps).encode("utf-8")
            else:
                body = Path(HUB_HTML_PATH).read_bytes()
        except OSError:
            body = b"<h1>Remote Hub is not ready</h1>"
            self.send_response(503)
            self.send_header("Content-Type", "text/html; charset=utf-8")
            self.send_header("Content-Length", str(len(body)))
            self.end_headers()
            self.wfile.write(body)
            return
        except Exception:
            try:
                body = Path(HUB_HTML_PATH).read_bytes()
            except OSError:
                body = b"<h1>Remote Hub is not ready</h1>"
        self.send_response(200)
        self.send_header("Content-Type", "text/html; charset=utf-8")
        self.send_header("Cache-Control", "no-store")
        self.send_header("Content-Length", str(len(body)))
        self.end_headers()
        self.wfile.write(body)

def start_hub_server(html_path=None):
    global _HUB_HTTPD, _HUB_THREAD
    if html_path:
        Path(html_path).resolve()
    if _HUB_HTTPD is not None:
        return True, "already running"
    try:
        httpd = ThreadingHTTPServer(("127.0.0.1", HUB_LOCAL_PORT), _HubHandler)
        httpd.daemon_threads = True
        _HUB_HTTPD = httpd
        _HUB_THREAD = threading.Thread(target=httpd.serve_forever, daemon=True, name="RemoteHubHTTP")
        _HUB_THREAD.start()
        return True, f"listening on 127.0.0.1:{HUB_LOCAL_PORT}"
    except OSError as exc:
        return False, f"couldn't bind Remote Hub to 127.0.0.1:{HUB_LOCAL_PORT} — {exc}"

def stop_hub_server():
    global _HUB_HTTPD, _HUB_THREAD
    httpd = _HUB_HTTPD
    _HUB_HTTPD = None
    _HUB_THREAD = None
    if httpd is not None:
        try:
            httpd.shutdown()
            httpd.server_close()
        except Exception:
            pass
