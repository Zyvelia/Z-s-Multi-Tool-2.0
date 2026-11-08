"""Build a plaintext bug-report bundle for clipboard / support."""

from __future__ import annotations

import json
import os
import platform
import re
import sys
import traceback
from datetime import datetime, timezone
from pathlib import Path

from core import paths
from core import updater
from core.services import activity_log

_DIAG_DIR = Path(paths.data_path("diagnostics"))
_LAST_ERROR = _DIAG_DIR / "last_error.txt"
_MAX_LOG_TAIL = 12_000
_MAX_LOG_FILES = 4


def record_unhandled_exception(exc_type, exc, tb) -> None:
    """Append-friendly crash record for the next bug bundle."""
    try:
        _DIAG_DIR.mkdir(parents=True, exist_ok=True)
        stamp = datetime.now(timezone.utc).isoformat()
        body = "".join(traceback.format_exception(exc_type, exc, tb))
        _LAST_ERROR.write_text(f"[{stamp} UTC]\n{body}", encoding="utf-8")
        try:
            activity_log.add(
                "crash",
                "Unhandled exception",
                f"{exc_type.__name__}: {exc}",
                "error",
            )
        except Exception:
            pass
    except OSError:
        pass


_WIN_USERS_RE = re.compile(r"([A-Za-z]:\\Users\\)[^\\]+\\", re.IGNORECASE)
_UNIX_HOME_RE = re.compile(r"/home/[^/]+/")
_STEAM_ID64_RE = re.compile(r"\b7656119\d{10,17}\b")
_LONG_HEX_RE = re.compile(r"\b[0-9a-fA-F]{32,64}\b")
_EMAIL_RE = re.compile(r"\b[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}\b")


def redact_sensitive_text(text: str) -> str:
    """Strip usernames in paths, Steam IDs, and similar before public paste."""
    text = _WIN_USERS_RE.sub(r"\1[USER]\\", text)
    text = _UNIX_HOME_RE.sub("/home/[USER]/", text)
    text = _STEAM_ID64_RE.sub("[STEAM_ID64]", text)
    text = re.sub(r"(?i)(platform_id|steam_id64|epic_account_id)\s*[:=]\s*\S+", r"\1=[REDACTED]", text)
    text = re.sub(r"(?i)platform_id=\S+", "platform_id=[REDACTED]", text)
    text = _EMAIL_RE.sub("[EMAIL]", text)
    text = re.sub(r"\b100\.\d{1,3}\.\d{1,3}\.\d{1,3}\b", "[TAILNET_IP]", text)
    # Long hex tokens (Epic / hashes) — keep sha256-looking lines shorter context
    text = _LONG_HEX_RE.sub("[HEX_ID]", text)
    return text


def _pause_on_crash_enabled() -> bool:
    """Keep the developer exe console open after an unhandled Python exception."""
    flag = os.environ.get("ZMT_PAUSE_ON_CRASH", "").strip().lower()
    if flag in ("0", "false", "no", "off"):
        return False
    if flag in ("1", "true", "yes", "on"):
        return True
    if not getattr(sys, "frozen", False):
        return False
    return "developer" in Path(sys.executable).stem.lower()


def install_exception_hook() -> None:
    def _hook(exc_type, exc, tb):
        record_unhandled_exception(exc_type, exc, tb)
        sys.__excepthook__(exc_type, exc, tb)
        if _pause_on_crash_enabled():
            try:
                input("\n[ZsMultiToolDeveloper] Press Enter to close this window… ")
            except Exception:
                pass

    sys.excepthook = _hook


def _installed_modules_section() -> str:
    lines = []
    try:
        from core.marketplace.client import load_installed

        installed = load_installed()
        if not installed:
            lines.append("(no marketplace overlays)")
        for mid in sorted(installed.keys()):
            rec = installed[mid] or {}
            lines.append(
                f"- {rec.get('name') or mid} (id={mid}, build={rec.get('build')}, "
                f"origin={rec.get('origin')}, publisher={rec.get('publisher')}, "
                f"publisher_id={rec.get('publisher_id') or '—'})"
            )
    except Exception as exc:
        lines.append(f"(could not read installed modules: {exc})")
    return "\n".join(lines)


def _activity_section(limit: int = 25) -> str:
    lines = []
    try:
        for event in activity_log.recent(limit):
            ts = event.get("ts")
            when = ""
            if isinstance(ts, (int, float)):
                when = datetime.fromtimestamp(ts, tz=timezone.utc).strftime("%Y-%m-%d %H:%M:%S UTC")
            title = event.get("title") or ""
            detail = (event.get("detail") or "").strip()
            kind = event.get("kind") or ""
            level = event.get("level") or ""
            line = f"[{when}] {level}/{kind}: {title}"
            if detail:
                line += f" — {detail}"
            lines.append(line)
    except Exception as exc:
        lines.append(f"(activity log unavailable: {exc})")
    if not lines:
        return "(no recent activity)"
    return "\n".join(lines)


def _last_error_section() -> str:
    if not _LAST_ERROR.is_file():
        return "(no recorded unhandled exception)"
    try:
        text = _LAST_ERROR.read_text(encoding="utf-8", errors="replace")
        if len(text) > _MAX_LOG_TAIL:
            text = text[-_MAX_LOG_TAIL:]
        return text.strip() or "(empty)"
    except OSError as exc:
        return f"(could not read last error file: {exc})"


def _log_file_tails() -> str:
    root = paths.get_app_data_dir()
    candidates: list[Path] = []
    try:
        for path in root.rglob("*.log"):
            if path.is_file():
                candidates.append(path)
        candidates.sort(key=lambda p: p.stat().st_mtime, reverse=True)
    except OSError:
        return "(could not scan log files)"
    if not candidates:
        return "(no .log files under AppData)"
    chunks = []
    for path in candidates[:_MAX_LOG_FILES]:
        try:
            raw = path.read_text(encoding="utf-8", errors="replace")
            if len(raw) > _MAX_LOG_TAIL:
                raw = raw[-_MAX_LOG_TAIL:]
            rel = path.relative_to(root) if path.is_relative_to(root) else path
            chunks.append(f"--- {rel} ---\n{raw.strip()}")
        except OSError:
            continue
    return "\n\n".join(chunks) if chunks else "(log files unreadable)"


def build_text(*, redact: bool = True) -> str:
    py = f"{sys.version_info.major}.{sys.version_info.minor}.{sys.version_info.micro}"
    plat = f"{platform.system()} {platform.release()} ({platform.machine()})"
    if redact:
        app_data = f"%APPDATA%\\{paths.APP_NAME}"
    else:
        app_data = str(paths.get_app_data_dir())
    sections = [
        "=== Z's Multi Tool — bug report bundle ===",
        "(Paths and account IDs redacted.)" if redact else "",
        f"Generated: {datetime.now(timezone.utc).isoformat()}",
        f"App version: {updater.APP_VERSION}",
        f"Python: {py}",
        f"Platform: {plat}",
        f"Frozen build: {bool(getattr(sys, 'frozen', False))}",
        f"AppData: {app_data}",
        "",
        "=== Installed marketplace modules ===",
        _installed_modules_section(),
        "",
        "=== Recent activity ===",
        _activity_section(),
        "",
        "=== Last unhandled exception ===",
        _last_error_section(),
        "",
        "=== Log file tails (if any) ===",
        _log_file_tails(),
        "",
        "=== End ===",
    ]
    body = "\n".join(line for line in sections if line != "")
    if redact:
        body = redact_sensitive_text(body)
    return body
