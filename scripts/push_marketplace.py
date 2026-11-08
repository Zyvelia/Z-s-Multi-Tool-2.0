"""Sync AppData publisher store to your zmt-marketplace git clone and push.

Usage:
  py -3 scripts/push_marketplace.py
  py -3 scripts/push_marketplace.py "Publish: media-player build 12"

Optional env:
  ZMT_MARKETPLACE_GIT_DIR  overrides settings marketplace_git_dir
"""

from __future__ import annotations

import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
if str(ROOT) not in sys.path:
    sys.path.insert(0, str(ROOT))

from core.marketplace.hosting_sync import sync_to_git_repo
from core.settings import SettingsManager


def main() -> int:
    msg = " ".join(sys.argv[1:]).strip() or None
    settings = SettingsManager()
    repo = (__import__("os").environ.get("ZMT_MARKETPLACE_GIT_DIR") or "").strip()
    if not repo:
        repo = str(settings.get("marketplace_git_dir") or "").strip()
    if not repo:
        print(
            "No marketplace git folder configured.\n"
            "Set marketplace_git_dir in app Settings, or export ZMT_MARKETPLACE_GIT_DIR.",
            file=sys.stderr,
        )
        return 2
    result = sync_to_git_repo(repo, commit_message=msg, push=True)
    print(result.message)
    return 0 if result.ok else 1


if __name__ == "__main__":
    raise SystemExit(main())
