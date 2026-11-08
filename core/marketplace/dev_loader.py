"""Developer-build helpers: find and load developer/publisher.py.

The normal route is a bundled import (``from developer import publisher``).
If PyInstaller didn't bundle it, a Developer Build can still load the loose
``developer/publisher.py`` sitting in the project folder, which also means you
can edit the publisher without rebuilding the exe.

Public builds are never affected: the disk fallback only runs for a frozen exe
whose name contains "developer" (e.g. ZsMultiToolDeveloper.exe), or when
running from source.
"""

from __future__ import annotations

import importlib.util
import sys
from pathlib import Path


def is_developer_build() -> bool:
    if getattr(sys, "frozen", False):
        return "developer" in Path(sys.executable).stem.lower()
    return True  # running from source


def candidate_paths() -> list[Path]:
    out: list[Path] = []
    if getattr(sys, "frozen", False):
        exe_dir = Path(sys.executable).resolve().parent
        # DeveloperBuild\ZsMultiToolDeveloper.exe lives inside the project
        # folder, so the project's developer\ folder is one level up.
        out += [
            exe_dir / "developer" / "publisher.py",
            exe_dir.parent / "developer" / "publisher.py",
            exe_dir.parent.parent / "developer" / "publisher.py",
        ]
        meipass = getattr(sys, "_MEIPASS", None)
        if meipass:
            out.append(Path(meipass) / "developer" / "publisher.py")
    else:
        out.append(Path(__file__).resolve().parents[2] / "developer" / "publisher.py")
    return out


def has_developer_publisher() -> bool:
    """Whether Marketplace should show publish controls (developer builds only).

    Full ``developer.publisher`` (wheels/native bundling) is used when present;
    otherwise publish falls back to :mod:`core.marketplace.publisher`.
    """
    if not is_developer_build():
        return False
    return True


def load_publisher_from_disk():
    """Return (module, path) for the first loadable publisher.py, else raise.

    Raises the *real* import error of the file that was found, so the caller
    can show it; raises FileNotFoundError listing searched paths otherwise.
    """
    if not is_developer_build():
        raise FileNotFoundError("Disk fallback is disabled for public builds.")
    tried = candidate_paths()
    for path in tried:
        if not path.is_file():
            continue
        spec = importlib.util.spec_from_file_location("zmt_developer_publisher", path)
        if spec is None or spec.loader is None:
            continue
        module = importlib.util.module_from_spec(spec)
        sys.modules["zmt_developer_publisher"] = module
        try:
            spec.loader.exec_module(module)
        except Exception:
            sys.modules.pop("zmt_developer_publisher", None)
            raise
        return module, path
    raise FileNotFoundError(
        "developer/publisher.py was not found. Looked in:\n  "
        + "\n  ".join(str(p) for p in tried)
    )
