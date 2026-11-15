"""Sync catalog index.json into a local zmt-marketplace clone and git push.

Packages are published as GitHub Release assets (never git-added). The catalog
commit stages index.json only.
"""

from __future__ import annotations

import os
import subprocess
from dataclasses import dataclass
from datetime import datetime, timezone
from pathlib import Path

from core.marketplace import github_releases, index as indexmod, publisher
from core.marketplace.staging import publisher_staging_root

_GIT_TIMEOUT_SEC = 300


@dataclass
class HostingSyncResult:
    ok: bool
    message: str
    committed: bool = False


def _run_git(args: list[str], cwd: Path, *, timeout_sec: int = _GIT_TIMEOUT_SEC) -> tuple[int, str]:
    env = os.environ.copy()
    # Fail fast instead of hanging the UI waiting for a hidden credential prompt.
    env.setdefault("GIT_TERMINAL_PROMPT", "0")
    env.setdefault("GCM_INTERACTIVE", "0")
    try:
        proc = subprocess.run(
            ["git", *args],
            cwd=str(cwd),
            capture_output=True,
            text=True,
            encoding="utf-8",
            errors="replace",
            env=env,
            timeout=timeout_sec,
        )
    except subprocess.TimeoutExpired:
        cmd = "git " + " ".join(args)
        return (
            124,
            f"{cmd} timed out after {timeout_sec}s.\n"
            "Sign in to GitHub from a terminal (git push in your zmt-marketplace folder), "
            "or turn off auto-push and use Settings → Push marketplace to GitHub now.",
        )
    out = (proc.stdout or "") + (proc.stderr or "")
    return proc.returncode, out.strip()


def _stage_catalog_only(repo: Path) -> tuple[int, str]:
    """Stage index.json only. Never stage packages/ or other .zmod blobs."""
    # Drop any accidentally staged package blobs from a prior attempt.
    _run_git(["reset", "HEAD", "--", "packages"], repo)
    code, out = _run_git(["add", "--", "index.json"], repo)
    if code != 0:
        return code, out
    # README only if already tracked and locally modified — never add new blobs.
    code_ls, ls_out = _run_git(["ls-files", "--", "README.md"], repo)
    if code_ls == 0 and (ls_out or "").strip():
        code_st, st_out = _run_git(["status", "--porcelain", "--", "README.md"], repo)
        if code_st == 0 and (st_out or "").strip():
            _run_git(["add", "--", "README.md"], repo)
    return 0, ""


def _upload_releases_from_staging(index_data: dict) -> github_releases.ReleaseUploadResult:
    staging = publisher_staging_root()
    packages = staging / "packages"
    # Prefer staging packages; fall back to nothing (skipped counts rise).
    return github_releases.upload_packages_for_index(index_data, packages)


def sync_to_git_repo(
    repo_dir: str | Path,
    *,
    commit_message: str | None = None,
    push: bool = True,
    upload_releases: bool = True,
) -> HostingSyncResult:
    """Write annotated index.json into *repo_dir*, upload .zmods as Releases, push catalog."""
    repo = Path(repo_dir).expanduser().resolve()
    if not repo.is_dir():
        return HostingSyncResult(False, f"Marketplace git folder does not exist:\n{repo}")
    git_dir = repo / ".git"
    if not git_dir.is_dir():
        return HostingSyncResult(
            False,
            f"Not a git repository (no .git):\n{repo}\n"
            "Clone https://github.com/Zyvelia/zmt-marketplace there first.",
        )

    # index.json only into the clone — never copy package blobs for the git path.
    publisher.copy_index_for_hosting(repo, copy_packages=False)
    index_path = repo / "index.json"
    if not index_path.is_file():
        return HostingSyncResult(False, f"No index.json after sync:\n{index_path}")

    data = indexmod.load_json(index_path)
    indexmod.annotate_release_urls(data, force=True)
    data["updated"] = datetime.now(timezone.utc).isoformat()
    indexmod.save_json(index_path, data)

    release_note = ""
    if upload_releases:
        up = _upload_releases_from_staging(data)
        release_note = up.message
        if not up.ok and up.failed:
            return HostingSyncResult(
                False,
                f"Catalog prepared but GitHub Release upload failed:\n{up.message}\n"
                "Fix gh auth / retries, then push again. index.json was not committed.",
            )

    code, out = _run_git(["status", "--porcelain"], repo)
    if code != 0:
        return HostingSyncResult(False, f"git status failed:\n{out}")

    # Ignore dirty packages/ — those stay on disk for local use / release upload only.
    catalog_dirty = False
    for line in (out or "").splitlines():
        path = line[3:].strip() if len(line) >= 3 else line
        if path == "index.json" or path.endswith("/index.json"):
            catalog_dirty = True
        elif path == "README.md":
            catalog_dirty = True
    if not catalog_dirty and not (out or "").strip():
        suffix = f"\n{release_note}" if release_note else ""
        return HostingSyncResult(
            True,
            f"Nothing new to upload (catalog clean).{suffix}",
            committed=False,
        )
    if not catalog_dirty:
        # Working tree dirty only under packages/ or other ignored paths.
        suffix = f"\n{release_note}" if release_note else ""
        return HostingSyncResult(
            True,
            f"Catalog unchanged (local package files not committed).{suffix}",
            committed=False,
        )

    code, add_out = _stage_catalog_only(repo)
    if code != 0:
        return HostingSyncResult(False, f"git add failed:\n{add_out}")

    # Guard: refuse if anything under packages/ is staged.
    code, staged = _run_git(["diff", "--cached", "--name-only"], repo)
    if code != 0:
        return HostingSyncResult(False, f"git diff --cached failed:\n{staged}")
    bad = [p for p in (staged or "").splitlines() if p.replace("\\", "/").startswith("packages/")]
    if bad:
        _run_git(["reset", "HEAD", "--", "packages"], repo)
        return HostingSyncResult(
            False,
            "Refusing to commit package blobs. Unstaged packages/ and aborting.\n"
            + "\n".join(bad[:20]),
        )

    msg = (commit_message or "").strip() or "Update marketplace catalog index"
    code, commit_out = _run_git(["commit", "-m", msg], repo)
    if code != 0:
        # Nothing staged after filtering is fine.
        if "nothing to commit" in (commit_out or "").lower():
            suffix = f"\n{release_note}" if release_note else ""
            return HostingSyncResult(True, f"Nothing new to upload.{suffix}", committed=False)
        return HostingSyncResult(False, f"git commit failed:\n{commit_out}")

    if not push:
        suffix = f"\n{release_note}" if release_note else ""
        return HostingSyncResult(
            True,
            f"Committed catalog (index.json only):\n{commit_out}{suffix}",
            committed=True,
        )

    code, push_out = _run_git(["push"], repo)
    if code != 0:
        return HostingSyncResult(
            False,
            f"Committed index.json but push failed (run git push manually):\n{push_out}",
            committed=True,
        )
    suffix = f"\n{release_note}" if release_note else ""
    return HostingSyncResult(
        True,
        f"Pushed catalog index.json to GitHub (packages via Releases).{suffix}\n"
        f"{push_out or commit_out}",
        committed=True,
    )


def maybe_push_after_publish(settings, publish_summary: str | None = None) -> HostingSyncResult | None:
    """If settings enable auto-push, sync the hosting repo. Returns None when skipped."""
    if settings is None:
        return None
    if not bool(settings.get("marketplace_auto_push")):
        return None
    repo = str(settings.get("marketplace_git_dir") or "").strip()
    if not repo:
        return HostingSyncResult(
            False,
            "Auto-push is on but marketplace git folder is empty. "
            "Set it in Settings → Module Marketplace.",
        )
    msg = publish_summary or "Update marketplace catalog index"
    return sync_to_git_repo(repo, commit_message=msg, push=True)


def push_from_settings(settings) -> HostingSyncResult:
    repo = str((settings or {}).get("marketplace_git_dir") or "").strip()
    if not repo:
        return HostingSyncResult(
            False,
            "Set the local clone path of zmt-marketplace in Settings → Module Marketplace.",
        )
    return sync_to_git_repo(repo, push=True)
