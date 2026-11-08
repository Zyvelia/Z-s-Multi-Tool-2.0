"""Custom catalog / shell colors — save, import, export (global + per-module)."""

from __future__ import annotations

import json
from pathlib import Path
from typing import TYPE_CHECKING

from core import paths
from core.marketplace import dirs

if TYPE_CHECKING:
    from pages.catalog_theme import CatalogThemeBundle

CUSTOM_THEME_ID = "custom"

EDITOR_KEYS = (
    ("BG", "Background"),
    ("PANEL", "Panel"),
    ("PANEL_2", "Panel (raised)"),
    ("BORDER", "Border"),
    ("ACCENT", "Accent"),
    ("ACCENT_HOVER", "Accent hover"),
    ("TEXT", "Text"),
    ("MUTED", "Muted text"),
    ("SUCCESS", "Success"),
    ("ERROR", "Error"),
    ("DANGER", "Danger"),
)

STYLE_DEFAULTS: dict = {
    "font_family": "Segoe UI",
    "mono_family": "Consolas",
    "font_size": 13,
    "gradient_enabled": False,
    "gradient_start": "",
    "gradient_end": "",
    "panel_gradient_enabled": False,
    "panel_gradient_end": "",
    "animations_enabled": True,
    "animation_ms": 300,
}

_CUSTOM_FILE = Path(paths.data_path("appearance", "custom_theme.json"))
_MODULE_DIR = Path(paths.data_path("appearance", "modules"))


def _module_file(module_id: str) -> Path:
    return _MODULE_DIR / f"{dirs.slug(module_id)}.json"


def _parse_hex(color: str) -> tuple[int, int, int]:
    c = (color or "").strip().lstrip("#")
    if len(c) == 3:
        c = "".join(ch * 2 for ch in c)
    if len(c) != 6:
        return 0, 0, 0
    return int(c[0:2], 16), int(c[2:4], 16), int(c[4:6], 16)


def _luminance(hex_color: str) -> float:
    r, g, b = _parse_hex(hex_color)
    return 0.299 * r + 0.587 * g + 0.114 * b


def on_accent_for(accent: str) -> str:
    return "#0b0d10" if _luminance(accent) > 150 else "#f5f5f5"


def default_custom_colors() -> dict[str, str]:
    from pages.catalog_theme import resolve_catalog_theme

    t = resolve_catalog_theme("neon").t
    return {key: str(getattr(t, key)) for key, _ in EDITOR_KEYS}


def default_style(colors: dict[str, str] | None = None) -> dict:
    c = colors or default_custom_colors()
    out = dict(STYLE_DEFAULTS)
    out["gradient_start"] = c.get("BG", "#000000")
    out["gradient_end"] = c.get("PANEL", "#0a0008")
    out["panel_gradient_end"] = c.get("PANEL_2", "#14000e")
    return out


def merge_style(user: dict | None, colors: dict[str, str]) -> dict:
    base = default_style(colors)
    if not user:
        return base
    for key in STYLE_DEFAULTS:
        if key in user and user[key] is not None:
            base[key] = user[key]
    if isinstance(base.get("font_size"), str) and base["font_size"].isdigit():
        base["font_size"] = int(base["font_size"])
    try:
        base["font_size"] = int(base.get("font_size") or 13)
    except (TypeError, ValueError):
        base["font_size"] = 13
    try:
        base["animation_ms"] = int(base.get("animation_ms") or 300)
    except (TypeError, ValueError):
        base["animation_ms"] = 300
    base["animation_ms"] = max(80, min(800, base["animation_ms"]))
    base["font_size"] = max(10, min(18, base["font_size"]))
    for gkey in ("gradient_start", "gradient_end", "panel_gradient_end"):
        v = str(base.get(gkey) or "").strip()
        if v and not v.startswith("#"):
            base[gkey] = "#" + v
    return base


def load_custom_record(module_id: str | None = None) -> dict | None:
    path = _module_file(module_id) if module_id else _CUSTOM_FILE
    try:
        if path.is_file():
            data = json.loads(path.read_text(encoding="utf-8"))
            if isinstance(data, dict) and isinstance(data.get("colors"), dict):
                return data
    except (OSError, json.JSONDecodeError):
        pass
    return None


def save_custom_record(record: dict, module_id: str | None = None) -> None:
    path = _module_file(module_id) if module_id else _CUSTOM_FILE
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(record, indent=2), encoding="utf-8")


def sync_settings_custom(settings, record: dict | None, module_id: str | None = None) -> None:
    if module_id:
        themes = dict(settings.get("module_custom_themes") or {})
        if record:
            themes[module_id] = record
        else:
            themes.pop(module_id, None)
        settings.set("module_custom_themes", themes)
        return
    if record:
        settings.set("custom_theme", record)
    else:
        settings.data.pop("custom_theme", None)
        settings.save()


def get_custom_from_settings(settings, module_id: str | None = None) -> dict | None:
    if module_id and settings:
        raw = (settings.get("module_custom_themes") or {}).get(module_id)
        if isinstance(raw, dict) and raw.get("colors"):
            return raw
        file_rec = load_custom_record(module_id)
        if file_rec:
            return file_rec
        return None
    if settings:
        raw = settings.get("custom_theme")
        if isinstance(raw, dict) and raw.get("colors"):
            return raw
    return load_custom_record(None)


def merge_colors(user: dict[str, str]) -> dict[str, str]:
    from pages.catalog_theme import resolve_catalog_theme

    base = resolve_catalog_theme("neon").t
    out: dict[str, str] = {}
    for name in dir(base):
        if name.isupper() and not name.startswith("_"):
            val = getattr(base, name, None)
            if isinstance(val, str) and val.startswith("#"):
                out[name] = val
    for key, _ in EDITOR_KEYS:
        v = (user.get(key) or "").strip()
        if v:
            if not v.startswith("#"):
                v = "#" + v
            out[key] = v
    accent = out.get("ACCENT", "#E6007E")
    out.setdefault("ACCENT_DIM", accent)
    out.setdefault("ACCENT_MUTED", out.get("PANEL_2", "#14000e"))
    out.setdefault("ACCENT_GLOW", out.get("PANEL", "#0a0008"))
    out.setdefault("PANEL_HOVER", out.get("PANEL_2", "#14000e"))
    out.setdefault("DANGER_BG", out.get("PANEL", "#0a0008"))
    out.setdefault("DANGER_HOVER", out.get("DANGER", "#ff4d8d"))
    out.setdefault("FAINT", out.get("MUTED", "#A07890"))
    hues = out.get("ACCENT_HUES")
    if not isinstance(hues, list):
        out["ACCENT_HUES"] = [accent, out.get("ACCENT_HOVER", accent), out.get("SUCCESS", accent)]
    return out


def build_custom_bundle(record: dict) -> CatalogThemeBundle:
    from pages.catalog_theme import _bundle

    colors = merge_colors(record.get("colors") or {})
    style = merge_style(record.get("style"), colors)
    accent = colors["ACCENT"]
    theme_kw = {k: v for k, v in colors.items() if k != "ACCENT_HUES"}
    if style.get("font_family"):
        theme_kw["FONT_FAMILY"] = str(style["font_family"])
    if style.get("mono_family"):
        theme_kw["MONO_FAMILY"] = str(style["mono_family"])
    return _bundle(
        id=CUSTOM_THEME_ID,
        name=str(record.get("name") or "Custom"),
        description=str(record.get("description") or "Your colors"),
        on_accent=on_accent_for(accent),
        scroll_track=colors.get("BG", "#000000"),
        scroll_thumb=colors.get("ACCENT_DIM", accent),
        scroll_thumb_hover=colors.get("ACCENT_HOVER", accent),
        appearance=style,
        ACCENT_HUES=colors.get("ACCENT_HUES") or [accent],
        **theme_kw,
    )


def motion_appearance_for(settings, module_id: str | None = None) -> dict:
    """Spinner / loading dots timing from global or module custom theme."""
    record = get_custom_from_settings(settings, module_id=module_id) if settings else None
    if not record and module_id and settings:
        record = get_custom_from_settings(settings, module_id=None)
    colors = merge_colors((record or {}).get("colors") or {})
    return merge_style((record or {}).get("style"), colors)


def export_theme_json(record: dict, dest: Path) -> None:
    dest.write_text(json.dumps(record, indent=2), encoding="utf-8")


def import_theme_json(path: Path) -> dict:
    data = json.loads(path.read_text(encoding="utf-8"))
    if not isinstance(data, dict):
        raise ValueError("Theme file must be a JSON object.")
    colors = data.get("colors")
    if not isinstance(colors, dict):
        raise ValueError("Theme file needs a “colors” object.")
    merged = default_custom_colors()
    merged.update({str(k): str(v) for k, v in colors.items()})
    style = merge_style(data.get("style") if isinstance(data.get("style"), dict) else None, merged)
    return {
        "name": str(data.get("name") or "Imported"),
        "description": str(data.get("description") or ""),
        "colors": merged,
        "style": style,
    }
