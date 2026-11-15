"""Recover a stuck zmt-marketplace clone and republish the catalog (index.json only).

Use when a prior push committed or staged huge packages/ blobs and git push hangs
or is rejected. This script:

  1. Resets unpushed local commits back to origin/main (keeps untracked files on disk)
  2. Ensures packages/ is not staged
  3. Writes/annotates index.json with GitHub Release asset URLs
  4. Optionally uploads local .zmod files as GitHub Releases (via gh)
  5. Commits and pushes index.json only

Usage (from Z-s-Multi-Tool-2.0):
  py -3 scripts/recover_marketplace_catalog.py "E:\\path\\to\\zmt-marketplace"
  py -3 scripts/recover_marketplace_catalog.py "E:\\path\\to\\zmt-marketplace" --no-upload
  py -3 scripts/recover_marketplace_catalog.py "E:\\path\\to\\zmt-marketplace" --from-staging

Optional env:
  ZMT_MARKETPLACE_GIT_DIR  default clone path when argv omitted
"""

from __future__ import annotations

import argparse
import os
import subprocess
import sys
from datetime import datetime, timezone
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
if str(ROOT) not in sys.path:
    sys.path.insert(0, str(ROOT))

from core.marketplace import github_releases, index as indexmod, publisher
from core.marketplace.staging import publisher_staging_root


def _run(args: list[str], cwd: Path) -> tuple[int, str]:
    env = os.environ.copy()
    env.setdefault("GIT_TERMINAL_PROMPT", "0")
    env.setdefault("GCM_INTERACTIVE", "0")
    env.setdefault("GH_PROMPT_DISABLED", "1")
    proc = subprocess.run(
        args,
        cwd=str(cwd),
        capture_output=True,
        text=True,
        encoding="utf-8",
        errors="replace",
        env=env,
    )
    return proc.returncode, ((proc.stdout or "") + (proc.stderr or "")).strip()


def _git(args: list[str], cwd: Path) -> tuple[int, str]:
    return _run(["git", *args], cwd)


def recover(
    repo: Path,
    *,
    from_staging: bool = True,
    upload_releases: bool = True,
    push: bool = True,
) -> int:
    repo = repo.expanduser().resolve()
    if not repo.is_dir() or not (repo / ".git").is_dir():
        print(f"Not a git clone: {repo}", file=sys.stderr)
        return 2

    print(f"Repo: {repo}")
    code, out = _git(["fetch", "origin"], repo)
    if code != 0:
        print(f"git fetch failed:\n{out}", file=sys.stderr)
        return 1

    code, ahead = _git(["rev-list", "--count", "origin/main..HEAD"], repo)
    ahead_n = int((ahead or "0").strip() or "0") if code == 0 else 0
    if ahead_n > 0:
        print(f"Resetting {ahead_n} unpushed commit(s) to origin/main …")
        code, out = _git(["reset", "--hard", "origin/main"], repo)
        if code != 0:
            print(f"git reset failed:\n{out}", file=sys.stderr)
            return 1
    else:
        print("No unpushed commits ahead of origin/main.")

    # Unstage any leftover packages without deleting files on disk.
    _git(["reset", "HEAD", "--", "packages"], repo)
    # If packages/ is tracked and modified in the index, leave working tree files alone.
    print("Left local package files on disk (not deleting packages/).")

    if from_staging:
        staging = publisher_staging_root()
        print(f"Copying annotated index from staging: {staging}")
        publisher.copy_index_for_hosting(repo, copy_packages=False)
    elif not (repo / "index.json").is_file():
        print("No index.json in clone and --from-staging not usable.", file=sys.stderr)
        return 2

    index_path = repo / "index.json"
    data = indexmod.load_json(index_path)
    # Rehash from staging packages when present (does not require blobs in the clone).
    staging_packages = publisher_staging_root() / "packages"
    if staging_packages.is_dir():
        indexmod.rehash_index_from_packages(publisher_staging_root())
        if from_staging:
            publisher.copy_index_for_hosting(repo, copy_packages=False)
            data = indexmod.load_json(index_path)
    # Also rehash from clone packages/ if present (local only).
    if (repo / "packages").is_dir():
        indexmod.rehash_index_from_packages(repo)
        data = indexmod.load_json(index_path)

    changed = indexmod.annotate_release_urls(data, force=True)
    data["updated"] = datetime.now(timezone.utc).isoformat()
    indexmod.save_json(index_path, data)
    print(f"Annotated {changed} release URL field(s) in index.json.")

    if upload_releases:
        # Prefer AppData/publisher staging packages; fall back to clone packages on disk.
        upload_root = None
        if staging_packages.is_dir():
            upload_root = staging_packages
        elif (repo / "packages").is_dir():
            upload_root = repo / "packages"
        if upload_root is None:
            print("No local packages/ found — skipping Release uploads (URLs still written).")
        else:
            print(f"Uploading .zmod assets from {upload_root} …")
            up = github_releases.upload_packages_for_index(data, upload_root)
            print(up.message)
            if not up.ok and up.failed:
                print("Release upload had failures — fix gh auth and re-run.", file=sys.stderr)
                return 1

    # Stage index.json only.
    _git(["reset", "HEAD", "--", "packages"], repo)
    code, out = _git(["add", "--", "index.json"], repo)
    if code != 0:
        print(f"git add index.json failed:\n{out}", file=sys.stderr)
        return 1

    code, staged = _git(["diff", "--cached", "--name-only"], repo)
    bad = [p for p in (staged or "").splitlines() if p.replace("\\", "/").startswith("packages/")]
    if bad:
        _git(["reset", "HEAD", "--", "packages"], repo)
        print("Refusing to commit packages/:\n" + "\n".join(bad[:20]), file=sys.stderr)
        return 1

    code, status = _git(["status", "--porcelain", "--", "index.json"], repo)
    if not (status or "").strip():
        print("index.json unchanged vs HEAD — nothing to commit.")
    else:
        msg = "Update marketplace catalog index (Releases URLs; no package blobs)"
        code, out = _git(["commit", "-m", msg], repo)
        if code != 0:
            print(f"git commit failed:\n{out}", file=sys.stderr)
            return 1
        print(out or "Committed index.json.")

    if push:
        code, out = _git(["push", "origin", "HEAD"], repo)
        if code != 0:
            print(f"git push failed:\n{out}", file=sys.stderr)
            return 1
        print(out or "Pushed catalog to origin.")
    print("Done. Clients should use release url fields; packages stay out of git.")
    return 0


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument(
        "repo",
        nargs="?",
        default=(os.environ.get("ZMT_MARKETPLACE_GIT_DIR") or "").strip(),
        help="Path to local zmt-marketplace clone",
    )
    parser.add_argument(
        "--from-staging",
        action=argparse.BooleanOptionalAction,
        default=True,
        help="Copy index.json from AppData/publisher staging (default: true)",
    )
    parser.add_argument(
        "--upload",
        action=argparse.BooleanOptionalAction,
        default=True,
        help="Upload local .zmod files as GitHub Releases via gh (default: true)",
    )
    parser.add_argument(
        "--push",
        action=argparse.BooleanOptionalAction,
        default=True,
        help="git push after committing index.json (default: true)",
    )
    args = parser.parse_args()
    if not args.repo:
        print(
            "Usage: py -3 scripts/recover_marketplace_catalog.py <zmt-marketplace-folder>",
            file=sys.stderr,
        )
        return 2
    return recover(
        Path(args.repo),
        from_staging=bool(args.from_staging),
        upload_releases=bool(args.upload),
        push=bool(args.push),
    )


if __name__ == "__main__":
    raise SystemExit(main())
