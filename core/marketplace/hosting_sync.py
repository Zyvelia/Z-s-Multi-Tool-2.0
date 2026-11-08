"""Copy AppData publisher staging into a local zmt-marketplace clone and git push."""

from __future__ import annotations

import os
import subprocess
from dataclasses import dataclass
from pathlib import Path

from core.marketplace import publisher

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


def sync_to_git_repo(
    repo_dir: str | Path,
    *,
    commit_message: str | None = None,
    push: bool = True,
) -> HostingSyncResult:
    """Mirror publisher index + packages into *repo_dir* and optionally push."""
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

    publisher.copy_index_for_hosting(repo)

    code, out = _run_git(["status", "--porcelain"], repo)
    if code != 0:
        return HostingSyncResult(False, f"git status failed:\n{out}")
    if not out:
        return HostingSyncResult(True, "Nothing new to upload (working tree clean).", committed=False)

    for rel in ("index.json", "packages"):
        if (repo / rel).exists():
            code, add_out = _run_git(["add", rel], repo)
            if code != 0:
                return HostingSyncResult(False, f"git add failed:\n{add_out}")

    msg = (commit_message or "").strip() or "Update marketplace index and packages"
    code, commit_out = _run_git(["commit", "-m", msg], repo)
    if code != 0:
        return HostingSyncResult(False, f"git commit failed:\n{commit_out}")

    if not push:
        return HostingSyncResult(True, f"Committed locally:\n{commit_out}", committed=True)

    code, push_out = _run_git(["push"], repo)
    if code != 0:
        return HostingSyncResult(
            False,
            f"Committed but push failed (run git push manually):\n{push_out}",
            committed=True,
        )
    return HostingSyncResult(
        True,
        f"Pushed to GitHub.\n{push_out or commit_out}",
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
    msg = publish_summary or "Update marketplace index and packages"
    return sync_to_git_repo(repo, commit_message=msg, push=True)


def push_from_settings(settings) -> HostingSyncResult:
    repo = str((settings or {}).get("marketplace_git_dir") or "").strip()
    if not repo:
        return HostingSyncResult(
            False,
            "Set the local clone path of zmt-marketplace in Settings → Module Marketplace.",
        )
    return sync_to_git_repo(repo, push=True)
