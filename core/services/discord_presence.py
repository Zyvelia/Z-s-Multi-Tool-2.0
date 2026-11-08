"""Apply Discord Rich Presence from app settings."""

from __future__ import annotations

from typing import Any


def _get(settings: Any, key: str, default):
    if settings is None:
        return default
    val = settings.get(key)
    return default if val is None else val


def resolve_presence(
    settings: Any,
    *,
    page_details: str | None = None,
    page_state: str | None = None,
) -> tuple[str | None, str | None, bool]:
    """Return (details, state, show_buttons). None details means clear / disabled."""
    if not _get(settings, "discord_rpc_enabled", True):
        return None, None, False

    mode = str(_get(settings, "discord_rpc_mode", "auto")).strip().lower()
    if mode == "hidden":
        return None, None, False
    if mode == "custom":
        details = str(_get(settings, "discord_rpc_details", "Z's Multi Tool")).strip()
        state = str(_get(settings, "discord_rpc_state", "")).strip()
        show = bool(_get(settings, "discord_rpc_show_buttons", True))
        return details, state, show

    details = page_details if page_details is not None else "Z's Multi Tool"
    state = page_state if page_state is not None else "Using Z's Multi Tool"
    return details, state, bool(_get(settings, "discord_rpc_show_buttons", True))
