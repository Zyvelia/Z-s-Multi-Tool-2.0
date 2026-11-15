"""Sync AppData publisher catalog to zmt-marketplace (index.json only) and push.

.zmod packages are uploaded as GitHub Release assets (never git-added).
Each index release entry gets a url pointing at the Release download.

Usage:
  py -3 scripts/push_marketplace.py
  py -3 scripts/push_marketplace.py "Publish: media-player build 12"

If the clone is stuck with unpushed package commits, use instead:
  py -3 scripts/recover_marketplace_catalog.py "E:\\path\\to\\zmt-marketplace"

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
