"""Install and activate the Python dependencies bundled inside .zmod files.

Why this exists
---------------
The Marketplace modules run *inside the host app's own interpreter*, so the
host is already "Python that users don't have to install".  The only thing a
module needs is its third-party packages on ``sys.path``.  A wheel is just a
zip file, so we unpack the bundled wheels ourselves instead of downloading a
second Python runtime + get-pip.py and running ``pip install --target``.

That removes three failure modes of the old approach:

* it needed internet access (python.org + bootstrap.pypa.io) on first install;
* the private runtime could be a different Python version (3.13) than the
  host (3.14), so compiled wheels installed fine but failed to import;
* ``python_deps`` was only put on ``sys.path`` when the Marketplace page was
  opened, i.e. *after* installed modules had already tried to import at
  startup.  :func:`activate` is now called before plugins load.

``site.addsitedir`` is deliberately not used: PyInstaller ships a stub
``site`` module, so ``.pth`` files (needed by pywin32, among others) would
silently be ignored in the frozen app.  :func:`activate` handles them itself.
"""

from __future__ import annotations

import time

import json
import os
import re
import sys
import time
import zipfile
from pathlib import Path

from core.marketplace import dirs

_STALE_FILE = ".zmt_stale.json"
_DONE_FILE = "zmt-files.json"          # written LAST inside each .dist-info
_dll_handles: list = []                # keep os.add_dll_directory handles alive
_dll_dirs_added: set[str] = set()
_pth_done: set[tuple[str, float]] = set()


def _norm(name: str) -> str:
    return re.sub(r"[-_.]+", "_", str(name)).lower()


def normalize_name(name: str) -> str:
    """Public alias for comparing PyPI distribution names."""
    return _norm(name.split("==")[0].strip())


# --------------------------------------------------------------------------
# Activation (call at app startup, before any module is imported)
# --------------------------------------------------------------------------

def activate() -> Path:
    """Make the per-user dependency folder importable.  Safe to call often."""
    import importlib

    root = dirs.dependency_root()
    p = str(root)
    if p in sys.path:
        sys.path.remove(p)
    sys.path.insert(0, p)

    _cleanup_stale(root)
    _process_pth_files(root)
    _add_dll_directories(root)
    importlib.invalidate_caches()
    return root


def _process_pth_files(root: Path) -> None:
    """Minimal replacement for site.addsitedir (see module docstring)."""
    import builtins

    for pth in sorted(root.glob("*.pth")):
        try:
            stamp = (str(pth), pth.stat().st_mtime)
            if stamp in _pth_done:
                continue
            lines = pth.read_text(encoding="utf-8", errors="replace").splitlines()
        except OSError:
            continue
        _pth_done.add(stamp)
        sitedir = str(pth.parent.resolve())
        for raw in lines:
            line = raw.strip()
            if not line or line.startswith("#"):
                continue
            if line.startswith("import"):
                try:
                    # site.addpackage passes sitedir into import lines (pywin32,
                    # legacy protobuf nspkg.pth, etc.).
                    g = {
                        "__builtins__": builtins,
                        "__file__": str(pth),
                        "__name__": "__zmt_pth__",
                    }
                    l = {"sitedir": sitedir}
                    exec(line, g, l)  # noqa: S102
                except Exception as exc:
                    print(f"[pydeps] {pth.name}: {exc}")
                continue
            entry = (pth.parent / line).resolve()
            if entry.is_dir() and str(entry) not in sys.path:
                sys.path.append(str(entry))


def _add_dll_directories(root: Path) -> None:
    """Windows ignores sys.path when resolving a .pyd's dependent DLLs."""
    if not hasattr(os, "add_dll_directory"):
        return
    candidates = [root]
    try:
        for child in root.iterdir():
            if child.is_dir() and (child.name.endswith(".libs") or child.name == "pywin32_system32"):
                candidates.append(child)
    except OSError:
        return
    for d in candidates:
        key = str(d)
        if key in _dll_dirs_added:
            continue
        try:
            _dll_handles.append(os.add_dll_directory(key))
            _dll_dirs_added.add(key)
        except OSError:
            pass


# --------------------------------------------------------------------------
# Installing wheels
# --------------------------------------------------------------------------

def _stale_list(root: Path) -> list[str]:
    try:
        return list(json.loads((root / _STALE_FILE).read_text(encoding="utf-8")))
    except Exception:
        return []


def _remember_stale(root: Path, path: Path) -> None:
    items = _stale_list(root)
    items.append(str(path))
    (root / _STALE_FILE).write_text(json.dumps(items), encoding="utf-8")


def _cleanup_stale(root: Path) -> None:
    items = _stale_list(root)
    if not items:
        return
    left = []
    for item in items:
        try:
            Path(item).unlink()
        except FileNotFoundError:
            pass
        except OSError:
            left.append(item)     # still locked; try again next launch
    try:
        if left:
            (root / _STALE_FILE).write_text(json.dumps(left), encoding="utf-8")
        else:
            (root / _STALE_FILE).unlink()
    except OSError:
        pass


def _write(root: Path, dest: Path, data: bytes) -> None:
    try:
        dest.write_bytes(data)
    except PermissionError:
        # A loaded .pyd/.dll can't be overwritten on Windows, but it CAN be
        # renamed.  Move it aside; it's deleted on the next launch.
        stale = dest.with_name(f"{dest.name}.old-{int(time.time())}")
        os.replace(dest, stale)
        _remember_stale(root, stale)
        dest.write_bytes(data)


def _remove(root: Path, path: Path) -> None:
    try:
        path.unlink()
    except FileNotFoundError:
        pass
    except PermissionError:
        stale = path.with_name(f"{path.name}.old-{int(time.time())}")
        os.replace(path, stale)
        _remember_stale(root, stale)


def _installed(root: Path) -> dict[str, tuple[str, Path, bool]]:
    """{normalized_name: (version, dist_info_dir, complete)}"""
    out: dict[str, tuple[str, Path, bool]] = {}
    for d in root.glob("*.dist-info"):
        stem = d.name[: -len(".dist-info")]
        name, _, ver = stem.partition("-")
        out[_norm(name)] = (ver, d, (d / _DONE_FILE).exists())
    return out


def _uninstall(root: Path, dist_info: Path) -> None:
    files: list[str] = []
    done = dist_info / _DONE_FILE
    if done.exists():
        try:
            files = list(json.loads(done.read_text(encoding="utf-8")))
        except Exception:
            files = []
    elif (dist_info / "RECORD").exists():
        for line in (dist_info / "RECORD").read_text(encoding="utf-8", errors="replace").splitlines():
            files.append(line.split(",", 1)[0])
    for rel in files:
        target = (root / rel).resolve()
        if root.resolve() in target.parents and target.is_file():
            _remove(root, target)
    for f in list(dist_info.glob("*")):
        _remove(root, f)
    try:
        dist_info.rmdir()
    except OSError:
        pass


def _check_compatible(wheel: Path) -> tuple[str, str]:
    from packaging.tags import sys_tags
    from packaging.utils import parse_wheel_filename

    try:
        name, version, _build, tags = parse_wheel_filename(wheel.name)
    except Exception as exc:
        raise ValueError(f"Not a valid wheel file name: {wheel.name}") from exc
    if not (set(tags) & set(sys_tags())):
        running = f"cp{sys.version_info.major}{sys.version_info.minor}"
        raise RuntimeError(
            f"{wheel.name} was built for a different Python/platform than this "
            f"app ({running}, {sys.platform}). Republish the module with a "
            "Publisher that runs the same Python version as the Client."
        )
    return str(name), str(version)


def install_wheels(wheels: list[Path], target: Path | None = None) -> list[str]:
    """Unpack wheels into the dependency folder.  Returns installed names.

    No pip, no internet, no second Python.  Wheels whose exact version is
    already fully installed are skipped so loaded .pyd files aren't touched.
    """
    root = Path(target) if target else dirs.dependency_root()
    root.mkdir(parents=True, exist_ok=True)
    wheels = [Path(w) for w in wheels]

    # Validate everything first so a bad wheel can't leave a half-installed set.
    checked = [(w, *_check_compatible(w)) for w in wheels]

    installed_names: list[str] = []
    for wheel, name, version in checked:
        have = _installed(root).get(_norm(name))
        if have and have[2] and have[0] == version.replace("-", "_"):
            continue
        if have:
            _uninstall(root, have[1])

        with zipfile.ZipFile(wheel) as zf:
            infos = [i for i in zf.infolist() if not i.filename.endswith("/")]
            dist_info = next(
                (i.filename.split("/")[0] for i in infos
                 if i.filename.split("/")[0].endswith(".dist-info")),
                None,
            )
            if dist_info is None:
                raise ValueError(f"{wheel.name} contains no .dist-info folder.")
            data_prefix = dist_info[: -len(".dist-info")] + ".data/"

            written: list[str] = []
            for n_file, info in enumerate(infos):
                if n_file and n_file % 32 == 0:
                    time.sleep(0)  # release GIL so the Qt UI thread can breathe
                n = info.filename.replace("\\", "/")
                parts = n.split("/")
                if n.startswith("/") or ".." in parts or ":" in parts[0]:
                    raise ValueError(f"{wheel.name} contains an unsafe path: {n}")
                if n.startswith(data_prefix):
                    scheme, _, rest = n[len(data_prefix):].partition("/")
                    if scheme not in ("purelib", "platlib") or not rest:
                        continue           # scripts/headers/data aren't needed
                    rel = rest
                else:
                    rel = n
                dest = root.joinpath(*rel.split("/"))
                dest.parent.mkdir(parents=True, exist_ok=True)
                _write(root, dest, zf.read(info))
                written.append(rel)

            # Marker written last: a dist-info without it means "interrupted".
            (root / dist_info / _DONE_FILE).write_text(json.dumps(written), encoding="utf-8")
        installed_names.append(f"{name}=={version}")
    return installed_names


def uninstall_by_names(names: list[str]) -> list[str]:
    """Remove unpacked wheels by distribution name. Returns names actually removed."""
    root = dirs.dependency_root()
    removed: list[str] = []
    installed = _installed(root)
    for raw in names:
        key = normalize_name(raw)
        have = installed.get(key)
        if not have:
            continue
        _uninstall(root, have[1])
        removed.append(key)
    return removed


def dependency_names_from_record(rec: dict) -> set[str]:
    """Normalized PyPI names this marketplace install may have pulled in."""
    names: set[str] = set()
    for spec in rec.get("installed_py_packages") or []:
        if spec:
            names.add(normalize_name(str(spec)))
    for key in (rec.get("python_dependencies") or {}).keys():
        if key:
            names.add(normalize_name(str(key)))
    return names


def prune_exclusive_to_module(module_record: dict, other_installed: dict[str, dict]) -> list[str]:
    """Uninstall deps that no other installed marketplace module still needs."""
    mine = dependency_names_from_record(module_record)
    if not mine:
        return []
    still_needed: set[str] = set()
    for rec in other_installed.values():
        still_needed |= dependency_names_from_record(rec)
    exclusive = sorted(mine - still_needed)
    return uninstall_by_names(exclusive)
