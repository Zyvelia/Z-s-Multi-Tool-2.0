"""GitHub Releases backend for .zmod packages (zmt-marketplace).

Packages are published as Release assets. The git catalog only carries index.json;
clients resolve downloads via release["url"] (see index.resolve_package_url).
"""

from __future__ import annotations

import os
import shutil
import subprocess
from dataclasses import dataclass
from pathlib import Path

MARKETPLACE_OWNER = "Zyvelia"
MARKETPLACE_REPO = "zmt-marketplace"


def release_tag(module_id: str, build: int) -> str:
    mid = (module_id or "").strip()
    return f"zmod-{mid}-build-{int(build)}"


def asset_filename(build: int) -> str:
    return f"build-{int(build)}.zmod"


def asset_download_url(
    module_id: str,
    build: int,
    *,
    owner: str = MARKETPLACE_OWNER,
    repo: str = MARKETPLACE_REPO,
) -> str:
    tag = release_tag(module_id, build)
    name = asset_filename(build)
    return f"https://github.com/{owner}/{repo}/releases/download/{tag}/{name}"


def repo_slug(*, owner: str = MARKETPLACE_OWNER, repo: str = MARKETPLACE_REPO) -> str:
    return f"{owner}/{repo}"


@dataclass
class ReleaseUploadResult:
    ok: bool
    message: str
    uploaded: int = 0
    skipped: int = 0
    failed: int = 0


def _run_gh(args: list[str], *, timeout_sec: int = 600) -> tuple[int, str]:
    env = os.environ.copy()
    env.setdefault("GH_PROMPT_DISABLED", "1")
    env.setdefault("GIT_TERMINAL_PROMPT", "0")
    try:
        proc = subprocess.run(
            ["gh", *args],
            capture_output=True,
            text=True,
            encoding="utf-8",
            errors="replace",
            env=env,
            timeout=timeout_sec,
        )
    except FileNotFoundError:
        return 127, "gh CLI not found on PATH (install GitHub CLI)."
    except subprocess.TimeoutExpired:
        return 124, f"gh {' '.join(args)} timed out after {timeout_sec}s."
    out = ((proc.stdout or "") + (proc.stderr or "")).strip()
    return proc.returncode, out


def _gh_available() -> bool:
    return shutil.which("gh") is not None


def release_exists(tag: str, *, owner: str = MARKETPLACE_OWNER, repo: str = MARKETPLACE_REPO) -> bool:
    code, _ = _run_gh(["release", "view", tag, "--repo", repo_slug(owner=owner, repo=repo)])
    return code == 0


def ensure_package_release(
    zmod_path: Path,
    module_id: str,
    build: int,
    *,
    owner: str = MARKETPLACE_OWNER,
    repo: str = MARKETPLACE_REPO,
    clobber: bool = True,
) -> tuple[bool, str]:
    """Create or update a GitHub Release whose sole asset is the .zmod file."""
    zmod_path = Path(zmod_path)
    if not zmod_path.is_file():
        return False, f"Missing package file: {zmod_path}"
    if not _gh_available():
        return False, "gh CLI not found on PATH (install GitHub CLI)."

    tag = release_tag(module_id, build)
    title = f"{module_id} build {int(build)}"
    slug = repo_slug(owner=owner, repo=repo)
    asset_arg = f"{zmod_path}#{asset_filename(build)}"

    if release_exists(tag, owner=owner, repo=repo):
        args = ["release", "upload", tag, asset_arg, "--repo", slug]
        if clobber:
            args.append("--clobber")
        code, out = _run_gh(args)
        if code != 0:
            return False, f"gh release upload {tag} failed:\n{out}"
        return True, f"Updated release asset {tag}"

    code, out = _run_gh(
        [
            "release",
            "create",
            tag,
            asset_arg,
            "--repo",
            slug,
            "--title",
            title,
            "--notes",
            f"Marketplace module `{module_id}` build {int(build)}.",
        ]
    )
    if code != 0:
        return False, f"gh release create {tag} failed:\n{out}"
    return True, f"Created release {tag}"


def _resolve_local_zmod(
    packages_root: Path,
    module_id: str,
    build: int,
    file_field: str | None,
) -> Path | None:
    """Locate packages/<id>/build-N.zmod (packages_root is the packages/ dir or its parent)."""
    root = Path(packages_root)
    name = asset_filename(build)
    candidates: list[Path] = []
    if root.name == "packages":
        candidates.append(root / module_id / name)
    else:
        candidates.append(root / "packages" / module_id / name)
        candidates.append(root / module_id / name)
    rel = (file_field or "").replace("\\", "/").strip()
    if rel:
        if rel.startswith("packages/") and root.name == "packages":
            candidates.append(root.parent / rel)
        candidates.append(root / rel)
        candidates.append(root.parent / rel)
    for path in candidates:
        if path.is_file():
            return path
    return None


def upload_packages_for_index(
    index_data: dict,
    packages_root: Path,
    *,
    owner: str = MARKETPLACE_OWNER,
    repo: str = MARKETPLACE_REPO,
) -> ReleaseUploadResult:
    """Upload every release that has a local .zmod under packages_root."""
    packages_root = Path(packages_root)
    if not _gh_available():
        return ReleaseUploadResult(
            False,
            "gh CLI not found on PATH — skipped GitHub Release uploads. "
            "Install GitHub CLI and sign in (gh auth login), then re-run.",
        )

    uploaded = skipped = failed = 0
    errors: list[str] = []
    for listing in index_data.get("modules") or []:
        mid = (listing.get("id") or "").strip()
        if not mid:
            continue
        for release in listing.get("releases") or []:
            try:
                build = int(release.get("build") or 0)
            except (TypeError, ValueError):
                continue
            if build < 1:
                continue
            zmod = _resolve_local_zmod(packages_root, mid, build, release.get("file"))
            if zmod is None:
                skipped += 1
                continue
            ok, msg = ensure_package_release(zmod, mid, build, owner=owner, repo=repo)
            if ok:
                uploaded += 1
            else:
                failed += 1
                errors.append(msg)

    if failed:
        detail = "\n".join(errors[:8])
        more = f"\n…and {len(errors) - 8} more." if len(errors) > 8 else ""
        return ReleaseUploadResult(
            False,
            f"Release upload finished with errors ({uploaded} ok, {failed} failed, {skipped} missing locally).\n{detail}{more}",
            uploaded=uploaded,
            skipped=skipped,
            failed=failed,
        )
    return ReleaseUploadResult(
        True,
        f"GitHub Releases: {uploaded} uploaded/updated, {skipped} skipped (no local .zmod).",
        uploaded=uploaded,
        skipped=skipped,
        failed=failed,
    )
