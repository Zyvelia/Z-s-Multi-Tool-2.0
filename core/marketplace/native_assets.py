"""Native (non-Python) binary dependencies for Marketplace modules.

pip can bundle a Python wheel; it can't bundle libvlc.dll, VLC's plugins\\
folder, or ffmpeg.exe. This module does the equivalent job for that kind
of dependency: a module declares which "packs" it needs, the Publisher
stages the actual files for each pack, and package.py zips them into the
.zmod next to the Python dependency wheels.

    manager.register({
        ...
        "native_dependencies": {"vlc-win64": "3.0.21"},
    })

Add new packs to NATIVE_ASSET_PACKS below; nothing else in the pipeline
needs to change to support one.
"""

from __future__ import annotations

import shutil
import tempfile
import zipfile
from pathlib import Path

# --- registry -------------------------------------------------------------
#
# kind="local":
#   Copy files/folders that are already vendored in the project (e.g. this
#   repo already ships libvlc.dll + plugins/ at its root for the bundled
#   Media Player). `sources` is a list of (repo-relative-path, arcname)
#   pairs; arcname is the path the files will live at once extracted.
#
# kind="download":
#   Fetch a zip from `url`, optionally verify it against `sha256`, then
#   pull `glob` (relative to the extracted archive) out of it as the pack's
#   contents. Downloads are cached under a local dependency-cache folder so
#   re-publishing doesn't re-fetch the same version.
#
NATIVE_ASSET_PACKS: dict[str, dict] = {
    "vlc-win64": {
        # Official portable VLC build from VideoLAN. Downloaded once, cached,
        # and trimmed to just what python-vlc needs (libvlc, libvlccore and
        # plugins/) so the .zmod doesn't carry the whole player.
        #
        # "sha256" is optional: leave it None on the first publish, the
        # Publisher prints the real hash, then paste it here to pin it.
        "version": "3.0.21",
        "kind": "download",
        "url": "https://get.videolan.org/vlc/3.0.21/win64/vlc-3.0.21-win64.zip",
        "sha256": "a0b7ec02b50adf6417eed014fb8df50af39690505a4225b85b3dc2ed17d14843",
        "glob": "vlc-*",
        "include": ["libvlc.dll", "libvlccore.dll", "plugins"],
    },
    "ffmpeg-win64": {
        # Version-pinned build hosted as a permanent GitHub release asset
        # (github.com/GyanD/codexffmpeg).  Unlike gyan.dev's rolling
        # "ffmpeg-release-essentials.zip" URL, this file never changes, so the
        # sha256 below stays valid.
        #
        # To move to a newer ffmpeg:
        #   1. Pick a release tag at https://github.com/GyanD/codexffmpeg/releases
        #      and change the version in BOTH "version" and "url" below.
        #   2. Recompute "sha256":
        #        PowerShell:  Get-FileHash .\ffmpeg-<ver>-essentials_build.zip -Algorithm SHA256
        #   3. Keep "version" changing every time - staged packs are cached per
        #      pack version, so re-using a version string re-uses the OLD files.
        "version": "7.1-essentials",
        "kind": "download",
        "url": "https://github.com/GyanD/codexffmpeg/releases/download/7.1/ffmpeg-7.1-essentials_build.zip",
        "sha256": "fa7d4d7e795db0e2503f49f105f46ed5852386f0cfdd819899be3b65ebde24fc",
        "glob": "*/bin",
    },
}


def known_packs() -> list[str]:
    return sorted(NATIVE_ASSET_PACKS)


_PENDING_DIR = "_pending"


def apply_pending_native_installs(root: Path | None = None) -> list[str]:
    """Merge ``native/_pending/<pack>/`` into ``native/<pack>/`` (run at startup)."""
    if root is None:
        from core.marketplace import dirs

        root = dirs.native_assets_root()
    root = Path(root)
    pending_root = root / _PENDING_DIR
    if not pending_root.is_dir():
        return []
    applied: list[str] = []
    for pack_src in sorted(pending_root.iterdir()):
        if not pack_src.is_dir():
            continue
        pack_name = pack_src.name
        dest = root / pack_name
        if dest.exists():
            shutil.rmtree(dest, ignore_errors=True)
        try:
            shutil.move(str(pack_src), str(dest))
            applied.append(pack_name)
            continue
        except OSError:
            pass
        try:
            shutil.copytree(pack_src, dest, dirs_exist_ok=True)
            shutil.rmtree(pack_src, ignore_errors=True)
            applied.append(pack_name)
        except OSError as exc:
            print(f"[native_assets] Pending install for {pack_name} failed: {exc}")
    try:
        if pending_root.is_dir() and not any(pending_root.iterdir()):
            pending_root.rmdir()
    except OSError:
        pass
    if applied:
        print(f"[native_assets] Applied pending native packs: {', '.join(applied)}")
    return applied


def activate_installed(root: Path | None = None) -> None:
    """Put every installed native asset pack's files on the DLL search path.

    Call at startup (alongside ``pydeps.activate()``), before any Marketplace
    module that depends on one of these packs is imported. Safe to call
    often; a missing root or an unsupported OS is a silent no-op.
    """
    import os

    if not hasattr(os, "add_dll_directory"):
        return
    if root is None:
        from core.marketplace import dirs

        root = dirs.native_assets_root()
    root = Path(root)
    if not root.is_dir():
        return
    for pack_dir in sorted(root.iterdir()):
        if not pack_dir.is_dir() or pack_dir.name.startswith("_"):
            continue
        candidates = [pack_dir] + [c for c in pack_dir.iterdir() if c.is_dir()]
        for d in candidates:
            try:
                os.add_dll_directory(str(d))
            except OSError:
                pass


def _sha256(path: Path) -> str:
    import hashlib

    h = hashlib.sha256()
    with open(path, "rb") as fh:
        for chunk in iter(lambda: fh.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest()


def _stage_local(pack: dict, project_root: Path, staging: Path) -> None:
    for rel_source, arcname in pack["sources"]:
        src = project_root / rel_source
        dest = staging / arcname
        if not src.exists():
            raise FileNotFoundError(
                f"Native asset pack expects '{rel_source}' at the project root "
                f"but it was not found ({src}). Either vendor the file there "
                "or switch this pack to kind='download' in native_assets.py."
            )
        dest.parent.mkdir(parents=True, exist_ok=True)
        if src.is_dir():
            shutil.copytree(src, dest, dirs_exist_ok=True)
        else:
            shutil.copy2(src, dest)


def _stage_download(pack: dict, cache_dir: Path, staging: Path) -> None:
    cache_dir.mkdir(parents=True, exist_ok=True)
    url = pack["url"]
    archive = cache_dir / (url.rsplit("/", 1)[-1] or "download.zip")

    if not archive.exists():
        # Uses Windows curl first (frozen PyInstaller builds can have a broken
        # _ssl.pyd), follows GitHub's redirect, and writes atomically.
        from core.marketplace import index as _index

        _index.fetch_to_file(url, archive, timeout=1800)

    expected = pack.get("sha256")
    if expected:
        got = _sha256(archive)
        if got.lower() != str(expected).lower():
            archive.unlink(missing_ok=True)
            raise ValueError(
                f"Downloaded native asset archive hash does not match "
                f"native_assets.py for this pack ({got} != {expected})."
            )
    else:
        print(
            f"[native_assets] WARNING: no sha256 pinned for {url}; "
            f"the download is not integrity-checked. Got {_sha256(archive)} "
            "- pin it as \"sha256\" in native_assets.py once verified."
        )

    with tempfile.TemporaryDirectory(prefix="zmt-native-extract-") as td:
        extract_dir = Path(td)
        with zipfile.ZipFile(archive, "r") as zf:
            for info in zf.infolist():
                name = info.filename.replace("\\", "/")
                if Path(name).is_absolute() or ".." in Path(name).parts:
                    raise RuntimeError("Native asset archive contains an unsafe path.")
            zf.extractall(extract_dir)

        glob = pack.get("glob") or "*"
        matches = sorted(extract_dir.glob(glob))
        if not matches:
            raise RuntimeError(
                f"Native asset archive for {url} did not contain anything "
                f"matching '{glob}'. The upstream build layout may have changed."
            )
        source_dir = matches[0]
        staging.mkdir(parents=True, exist_ok=True)
        include = pack.get("include")
        for item in source_dir.iterdir():
            if include and item.name not in include:
                continue
            dest = staging / item.name
            if item.is_dir():
                shutil.copytree(item, dest, dirs_exist_ok=True)
            else:
                shutil.copy2(item, dest)
        if include:
            missing = [n for n in include if not (staging / n).exists()]
            if missing:
                raise RuntimeError(
                    f"Native asset archive for {url} is missing: "
                    + ", ".join(missing)
                )


def stage_pack(pack_name: str, project_root: Path, cache_dir: Path) -> Path:
    """Return a directory containing pack_name's files, ready to be zipped.

    Raises KeyError for an unregistered pack name, and FileNotFoundError /
    RuntimeError / ValueError for staging failures (missing local vendor
    files, a failed or unverified download, etc.) — callers should let
    these surface as a publish-time error rather than silently skipping
    the pack, since a module published without it will fail at runtime
    on the Client instead.
    """
    pack = NATIVE_ASSET_PACKS[pack_name]
    staging = cache_dir / "staged" / f"{pack_name}-{pack['version']}"
    if staging.exists():
        return staging

    work = cache_dir / "staged" / f".{pack_name}-{pack['version']}.building"
    if work.exists():
        shutil.rmtree(work, ignore_errors=True)
    work.mkdir(parents=True, exist_ok=True)

    try:
        if pack["kind"] == "local":
            _stage_local(pack, project_root, work)
        elif pack["kind"] == "download":
            _stage_download(pack, cache_dir / "downloads", work)
        else:
            raise ValueError(f"Unknown native asset pack kind: {pack['kind']!r}")
    except Exception:
        shutil.rmtree(work, ignore_errors=True)
        raise

    work.replace(staging)
    return staging
