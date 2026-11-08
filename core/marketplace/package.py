from __future__ import annotations

import hashlib
import json
import shutil
import tempfile
import time
import zipfile
from datetime import datetime, timezone
from pathlib import Path

from core.marketplace import dirs, versions
from core.version import APP_VERSION

MANIFEST_NAME = "manifest.json"
SUBMISSION_NAME = "submission.json"
PAYLOAD_DIR = "payload"
DEPS_DIR = "deps"
NATIVE_DIR = "native"
CONTENT_PREFIXES = (PAYLOAD_DIR, DEPS_DIR, NATIVE_DIR)


def sha256_file(path: Path) -> str:
    h = hashlib.sha256()
    with open(path, "rb") as fh:
        for chunk in iter(lambda: fh.read(1024 * 1024), b""):
            h.update(chunk)
    return h.hexdigest()


def pack(
    module_id: str,
    meta: dict,
    payload_root: Path,
    rel_under_modules: str,
    dest_zmod: Path,
    build: int,
    *,
    dependency_wheels: list[Path] | None = None,
    native_asset_dirs: dict[str, Path] | None = None,
) -> dict:
    """Build a .zmod.

    ``dependency_wheels`` are Python wheel files (already resolved for the
    Client's runtime by the caller) stored flat under ``deps/`` and
    reinstalled by :func:`unpack` via ``core.marketplace.pydeps``.

    ``native_asset_dirs`` maps a native asset pack name (see
    ``core.marketplace.native_assets``) to a staged directory of files for
    that pack; its contents are stored under ``native/<pack_name>/...`` and
    re-extracted by :func:`unpack`.
    """
    now = datetime.now(timezone.utc)
    manifest = {
        "id": dirs.slug(module_id),
        "name": meta.get("name") or module_id,
        "category": meta.get("category") or "Utilities",
        "desc": meta.get("desc") or "",
        "icon": meta.get("icon") or "📦",
        "qt_page": meta.get("qt_page") or "",
        "remote": meta.get("remote") if isinstance(meta.get("remote"), dict) else {},
        "publisher": meta.get("publisher") or "official",
        "build": int(build),
        "label": versions.label_for(build, now),
        "published_at": now.isoformat(),
        "min_app_version": meta.get("min_app_version") or APP_VERSION,
        "relpath": rel_under_modules.replace("\\", "/"),
        "python_dependencies": dict(meta.get("python_dependencies") or {}),
        "python_dependency_urls": list(meta.get("python_dependency_urls") or []),
        "native_dependencies": dict(meta.get("native_dependencies") or {}),
        "publisher_display": meta.get("publisher_display") or meta.get("author") or "",
    }
    dest_zmod.parent.mkdir(parents=True, exist_ok=True)
    with zipfile.ZipFile(dest_zmod, "w", compression=zipfile.ZIP_DEFLATED) as zf:
        zf.writestr(MANIFEST_NAME, json.dumps(manifest, indent=2))
        payload_root = Path(payload_root)
        for file in payload_root.rglob("*"):
            if not file.is_file():
                continue
            if file.suffix == ".pyc" or "__pycache__" in file.parts:
                continue
            rel = file.relative_to(payload_root).as_posix()
            zf.write(file, f"{PAYLOAD_DIR}/{rel}")

        for wheel in dependency_wheels or []:
            wheel = Path(wheel)
            zf.write(wheel, f"{DEPS_DIR}/{wheel.name}")

        for pack_name, pack_dir in (native_asset_dirs or {}).items():
            pack_dir = Path(pack_dir)
            for file in pack_dir.rglob("*"):
                if not file.is_file():
                    continue
                rel = file.relative_to(pack_dir).as_posix()
                zf.write(file, f"{NATIVE_DIR}/{pack_name}/{rel}")
    manifest["sha256"] = sha256_file(dest_zmod)
    return manifest


def read_manifest_from_zip(zmod: Path) -> dict:
    with zipfile.ZipFile(zmod, "r") as zf:
        if SUBMISSION_NAME in zf.namelist():
            raw = zf.read(SUBMISSION_NAME)
            data = json.loads(raw.decode("utf-8"))
            data["submission"] = True
            return data
        return json.loads(zf.read(MANIFEST_NAME).decode("utf-8"))


def unpack(
    zmod: Path,
    overlay_root: Path,
    expected_sha: str | None = None,
) -> dict:
    if expected_sha:
        got = sha256_file(zmod)
        if got.lower() != expected_sha.lower():
            raise ValueError("Package hash does not match the marketplace listing.")
    with zipfile.ZipFile(zmod, "r") as zf:
        if SUBMISSION_NAME in zf.namelist():
            raise ValueError("This is a submission package, not an installable module build.")
        manifest = json.loads(zf.read(MANIFEST_NAME).decode("utf-8"))
        rel = (manifest.get("relpath") or "").strip("/").replace("\\", "/")
        if not rel or ".." in rel.split("/"):
            raise ValueError("Package path is invalid.")
        target = overlay_root.joinpath(*rel.split("/"))
        if target.exists():
            shutil.rmtree(target)
        for n_entry, info in enumerate(zf.infolist()):
            if n_entry and n_entry % 48 == 0:
                time.sleep(0)
            name = info.filename.replace("\\", "/")
            if name.endswith("/") or not name.startswith(PAYLOAD_DIR + "/"):
                continue
            inner = name[len(PAYLOAD_DIR) + 1 :]
            parts = Path(inner).parts
            if not parts or ".." in parts:
                continue
            dest = target.joinpath(*parts)
            dest.parent.mkdir(parents=True, exist_ok=True)
            dest.write_bytes(zf.read(info))

        manifest["installed_py_packages"] = _install_bundled_wheels(zf)
        manifest.update(_install_bundled_native_assets(zf))
    return manifest


def _install_bundled_wheels(zf: zipfile.ZipFile) -> list[str]:
    wheel_infos = [
        info for info in zf.infolist()
        if not info.filename.endswith("/")
        and info.filename.replace("\\", "/").startswith(DEPS_DIR + "/")
    ]
    if not wheel_infos:
        return []
    from core.marketplace import pydeps

    with tempfile.TemporaryDirectory(prefix="zmt-zmod-deps-") as td:
        staged = []
        for info in wheel_infos:
            name = Path(info.filename.replace("\\", "/")).name
            if not name:
                continue
            dest = Path(td) / name
            dest.write_bytes(zf.read(info))
            staged.append(dest)
        return pydeps.install_wheels(staged, target=dirs.dependency_root())


def _write_native_file(dest: Path, data: bytes) -> bool:
    """Write *data* to *dest*. Return True if a file was left unchanged due to a lock."""
    digest = hashlib.sha256(data).hexdigest()
    if dest.is_file():
        try:
            if sha256_file(dest) == digest:
                return False
        except OSError:
            pass
    dest.parent.mkdir(parents=True, exist_ok=True)
    try:
        dest.write_bytes(data)
        return False
    except PermissionError:
        try:
            if dest.is_file() and sha256_file(dest) == digest:
                return False
        except OSError:
            pass
        return True


def _install_bundled_native_assets(zf: zipfile.ZipFile) -> dict:
    native_infos = [
        info for info in zf.infolist()
        if not info.filename.endswith("/")
        and info.filename.replace("\\", "/").startswith(NATIVE_DIR + "/")
    ]
    if not native_infos:
        return {}
    native_root = dirs.native_assets_root()
    by_pack: dict[str, list[tuple[Path, bytes]]] = {}
    for info in native_infos:
        name = info.filename.replace("\\", "/")
        inner = name[len(NATIVE_DIR) + 1 :]
        parts = Path(inner).parts
        if not parts or ".." in parts:
            continue
        pack_name = parts[0]
        rel = Path(*parts[1:]) if len(parts) > 1 else Path(parts[0])
        if len(parts) == 1:
            continue
        by_pack.setdefault(pack_name, []).append((rel, zf.read(info)))

    pending_restart = False
    with tempfile.TemporaryDirectory(prefix="zmt-native-install-") as td:
        stage_root = Path(td)
        for pack_name, entries in by_pack.items():
            pack_stage = stage_root / pack_name
            for rel, data in entries:
                dest = pack_stage / rel
                dest.parent.mkdir(parents=True, exist_ok=True)
                dest.write_bytes(data)
            live = native_root / pack_name
            locked_any = False
            for rel, data in entries:
                if _write_native_file(live / rel, data):
                    locked_any = True
            if locked_any:
                pending = native_root / "_pending" / pack_name
                if pending.exists():
                    shutil.rmtree(pending, ignore_errors=True)
                shutil.copytree(pack_stage, pending)
                pending_restart = True
                print(
                    f"[marketplace] Queued native pack {pack_name} for apply on next app start "
                    "(VLC/ffmpeg was in use)."
                )
    if pending_restart:
        return {"native_pending_restart": True}
    return {}
