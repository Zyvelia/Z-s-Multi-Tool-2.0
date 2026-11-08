"""Where published index.json + packages live (dev vs AppData vs git clone)."""

from __future__ import annotations

import os
from pathlib import Path


def configured_hosting_repo(*, settings=None) -> Path | None:
    """Local zmt-marketplace git clone, from env or app settings."""
    repo = (os.environ.get("ZMT_MARKETPLACE_GIT_DIR") or "").strip()
    if not repo and settings is not None:
        repo = str(settings.get("marketplace_git_dir") or "").strip()
    if not repo and settings is None:
        try:
            from core.settings import SettingsManager

            repo = str(SettingsManager().get("marketplace_git_dir") or "").strip()
        except Exception:
            repo = ""
    if not repo:
        return None
    p = Path(repo).expanduser().resolve()
    if p.is_dir() and (p / ".git").is_dir():
        return p
    return None


def publisher_staging_root() -> Path:
    """Directory containing index.json and packages/ for the active publisher."""
    try:
        from core.marketplace.dev_loader import is_developer_build

        if is_developer_build():
            from developer import publisher as dev_pub

            return dev_pub.publisher_root()
    except ImportError:
        pass

    from core.marketplace import dirs

    return dirs.publisher_root()
