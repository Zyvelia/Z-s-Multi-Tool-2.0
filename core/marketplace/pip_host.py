"""Run pip with a real Python interpreter (not a frozen PyInstaller exe)."""

from __future__ import annotations

import os
import shutil
import subprocess
import sys
import tempfile
import time
from pathlib import Path
from typing import Callable, Optional

_NO_WINDOW = getattr(subprocess, "CREATE_NO_WINDOW", 0)
_PREFIX: list[str] | None = None


def _child_env() -> dict[str, str]:
    env = dict(os.environ)
    for key in list(env):
        if key in ("PYTHONHOME", "PYTHONPATH", "_MEIPASS2") or key.startswith("_PYI"):
            env.pop(key, None)
    return env


def _run(cmd: list[str], timeout: int = 600) -> subprocess.CompletedProcess:
    return subprocess.run(
        cmd,
        stdin=subprocess.DEVNULL,
        stdout=subprocess.PIPE,
        stderr=subprocess.PIPE,
        text=True,
        encoding="utf-8",
        errors="replace",
        timeout=timeout,
        env=_child_env(),
        creationflags=_NO_WINDOW,
    )


def python_cmd_prefix() -> list[str]:
    """Command prefix for a Python that can run ``-m pip`` (e.g. ``['py', '-3.14']``)."""
    global _PREFIX
    if _PREFIX:
        return _PREFIX

    override = (
        os.environ.get("ZMT_PIP_PYTHON")
        or os.environ.get("ZMT_PUBLISHER_PYTHON")
        or ""
    ).strip()
    candidates: list[list[str]] = []
    if override:
        candidates.append([override])

    if not getattr(sys, "frozen", False):
        candidates.append([sys.executable])
    else:
        ver = f"{sys.version_info.major}.{sys.version_info.minor}"
        if shutil.which("py"):
            candidates += [["py", f"-{ver}"], ["py", "-3"]]
        for name in ("python", "python3"):
            exe = shutil.which(name)
            if exe:
                candidates.append([exe])

    for cand in candidates:
        try:
            proc = _run([*cand, "-m", "pip", "--version"], timeout=60)
        except (OSError, subprocess.TimeoutExpired):
            continue
        if proc.returncode == 0:
            _PREFIX = cand
            return cand

    raise RuntimeError(
        "Installing module dependencies needs a real Python with pip on this PC.\n\n"
        "Install Python from python.org (include pip), or set the ZMT_PIP_PYTHON "
        "environment variable to the full path of python.exe.\n\n"
        "The Z's Multi Tool app exe cannot run pip itself."
    )


def _rename_aside(path: Path) -> None:
    if not path.exists():
        return
    stale = path.with_name(f"{path.name}.old-{int(time.time())}")
    try:
        os.replace(path, stale)
    except OSError:
        if path.is_dir():
            shutil.rmtree(path, ignore_errors=True)
        else:
            path.unlink(missing_ok=True)


def _copy_file_into(src: Path, dest: Path) -> None:
    dest.parent.mkdir(parents=True, exist_ok=True)
    try:
        shutil.copy2(src, dest)
    except PermissionError:
        _rename_aside(dest)
        shutil.copy2(src, dest)


def _copy_tree_into(src: Path, dest: Path) -> None:
    if not dest.exists():
        shutil.copytree(src, dest)
        return
    for root, dirs, files in os.walk(src):
        rel = Path(root).relative_to(src)
        out_dir = dest / rel
        out_dir.mkdir(parents=True, exist_ok=True)
        for name in files:
            _copy_file_into(Path(root) / name, out_dir / name)


def _merge_into_target(stage: Path, target: Path) -> list[str]:
    """Copy staged pip --target tree into the live dependency folder."""
    locked: list[str] = []
    target.mkdir(parents=True, exist_ok=True)
    for src in stage.iterdir():
        dest = target / src.name
        try:
            if src.is_dir():
                _copy_tree_into(src, dest)
            else:
                _copy_file_into(src, dest)
        except OSError as exc:
            locked.append(f"{src.name} ({exc})")
    return locked


def pip_install_into(
    target: Path,
    specs: list[str],
    *,
    on_line: Optional[Callable[[str], None]] = None,
) -> None:
    if not specs:
        return
    target = Path(target)
    target.mkdir(parents=True, exist_ok=True)

    def log(msg: str) -> None:
        if on_line:
            on_line(msg)

    prefix = python_cmd_prefix()
    log(f"Using {' '.join(prefix)}")
    with tempfile.TemporaryDirectory(prefix="zmt-pip-stage-") as td:
        stage = Path(td)
        log(f"Downloading packages…")
        cmd = [
            *prefix,
            "-m",
            "pip",
            "install",
            "--disable-pip-version-check",
            "--target",
            str(stage),
            *specs,
        ]
        proc = _run(cmd, timeout=1200)
        if proc.returncode != 0:
            tail = (proc.stderr or proc.stdout or "pip failed").strip()[-2000:]
            raise RuntimeError(tail or "pip install failed")
        log(f"Merging into {target}…")
        locked = _merge_into_target(stage, target)
    if locked:
        raise RuntimeError(
            "Some packages could not be merged (files still in use).\n"
            "Quit Z's Multi Tool completely, click Install again, then reopen.\n\n"
            + "\n".join(locked[:8])
        )
    if proc.stdout and on_line:
        for line in proc.stdout.splitlines()[-8:]:
            log(line)
