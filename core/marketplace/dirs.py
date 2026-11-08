from __future__ import annotations

from pathlib import Path

from core import paths


def root() -> Path:
    p = Path(paths.data_path("marketplace"))
    p.mkdir(parents=True, exist_ok=True)
    return p


def overlay_modules() -> Path:
    p = root() / "modules"
    p.mkdir(parents=True, exist_ok=True)
    return p


def history_dir(module_id: str) -> Path:
    p = root() / "history" / slug(module_id)
    p.mkdir(parents=True, exist_ok=True)
    return p


def publisher_root() -> Path:
    p = root() / "publisher"
    (p / "packages").mkdir(parents=True, exist_ok=True)
    return p


def publisher_index_path() -> Path:
    return publisher_root() / "index.json"


def publisher_state_path() -> Path:
    return publisher_root() / "state.json"


def installed_db_path() -> Path:
    return root() / "installed.json"


def slug(value: str) -> str:
    out = []
    prev_dash = False
    for ch in (value or "").strip().lower():
        if ch.isalnum():
            out.append(ch)
            prev_dash = False
        elif not prev_dash:
            out.append("-")
            prev_dash = True
    return "".join(out).strip("-") or "module"


def author_profile_path() -> Path:
    p = root() / "publisher"
    p.mkdir(parents=True, exist_ok=True)
    return p / "author_profile.json"


def submissions_dir() -> Path:
    p = root() / "submissions"
    p.mkdir(parents=True, exist_ok=True)
    return p


def dependency_root() -> Path:
    """Shared, per-user home for Python wheels bundled inside .zmod files.

    Shared across modules (not per-module) because two modules declaring the
    same package should install it once, exactly like a normal site-packages.
    See core/marketplace/pydeps.py for the installer/activator.
    """
    p = root() / "dependencies"
    p.mkdir(parents=True, exist_ok=True)
    return p


def native_assets_root() -> Path:
    """Home for native (non-Python) asset packs bundled inside .zmod files.

    Laid out as <root>/<pack_name>/... ; see core/marketplace/native_assets.py.
    """
    p = root() / "native"
    p.mkdir(parents=True, exist_ok=True)
    return p
