"""Find bundled tool packages without importing their UI."""

from __future__ import annotations

import ast
import sys
from pathlib import Path

from core import paths
from core.marketplace import dirs


def bundled_modules_root() -> Path:
    return Path(paths.resource_path("modules"))


def bundled_module_roots() -> list[Path]:
    """Directories to scan for publishable module trees (dev may use loose modules/)."""
    roots: list[Path] = []
    seen: set[str] = set()

    def add(path: Path) -> None:
        if not path.is_dir():
            return
        key = str(path.resolve()).lower()
        if key in seen:
            return
        seen.add(key)
        roots.append(path)

    add(bundled_modules_root())
    try:
        from core.marketplace.dev_loader import is_developer_build

        if is_developer_build() and getattr(sys, "frozen", False):
            exe_dir = Path(sys.executable).resolve().parent
            for candidate in (
                exe_dir / "modules",
                exe_dir.parent / "modules",
                exe_dir.parent.parent / "modules",
            ):
                add(candidate)
    except Exception:
        pass
    return roots


def _literal_dict_node(node: ast.Dict) -> dict:
    """Literal keys/values from a dict AST node; skips ``**spread`` entries."""
    out: dict = {}
    for key_node, value_node in zip(node.keys, node.values):
        if key_node is None or isinstance(value_node, ast.Starred):
            continue
        try:
            key = ast.literal_eval(key_node)
            value = ast.literal_eval(value_node)
        except Exception:
            continue
        out[key] = value
    return out


def _pip_meta_from_zmod_deps(init_path: Path, init_tree: ast.AST) -> dict:
    """Merge ``*_PIP_META`` from ``zmod_deps.py`` when register() uses ``**META``."""
    wanted: set[str] = set()
    for node in ast.walk(init_tree):
        if not isinstance(node, ast.ImportFrom):
            continue
        mod = node.module or ""
        if mod not in ("zmod_deps", ".zmod_deps"):
            continue
        for alias in node.names:
            if alias.name.endswith("_PIP_META"):
                wanted.add(alias.name)
    if not wanted:
        return {}
    deps_path = init_path.parent / "zmod_deps.py"
    if not deps_path.is_file():
        return {}
    try:
        deps_tree = ast.parse(deps_path.read_text(encoding="utf-8"), filename=str(deps_path))
    except Exception:
        return {}
    merged: dict = {}
    for node in deps_tree.body:
        if not isinstance(node, ast.Assign):
            continue
        for target in node.targets:
            if not isinstance(target, ast.Name) or target.id not in wanted:
                continue
            try:
                extra = ast.literal_eval(node.value)
            except Exception:
                continue
            if isinstance(extra, dict):
                merged.update(extra)
    return merged


def register_dict_from_path(init_path: Path) -> dict | None:
    """Extract the literal metadata passed to register() without importing the module."""
    try:
        text = init_path.read_text(encoding="utf-8")
        tree = ast.parse(text, filename=str(init_path))
    except Exception:
        return None
    for node in ast.walk(tree):
        if not isinstance(node, ast.Call):
            continue
        fn = node.func
        name = getattr(fn, "attr", None) or getattr(fn, "id", None)
        if name != "register" or not node.args:
            continue
        arg = node.args[0]
        if not isinstance(arg, ast.Dict):
            continue
        out = _literal_dict_node(arg)
        if not out.get("name"):
            try:
                full = ast.literal_eval(arg)
                if isinstance(full, dict):
                    out = full
            except Exception:
                pass
        if not out.get("name"):
            continue
        out = {**out, **_pip_meta_from_zmod_deps(init_path, tree)}
        return out
    return None


def iter_tool_packages(root: Path):
    if not root.exists():
        return
    for init in root.rglob("__init__.py"):
        if "__pycache__" in init.parts:
            continue
        meta = register_dict_from_path(init)
        if not meta:
            continue
        package_dir = init.parent
        try:
            rel = package_dir.relative_to(root).as_posix()
        except ValueError:
            continue
        yield {
            "id": dirs.slug(meta.get("name") or package_dir.name),
            "root": package_dir,
            "relpath": rel,
            "meta": meta,
        }


def list_bundled_tools() -> list[dict]:
    by_id: dict[str, dict] = {}
    for root in bundled_module_roots():
        for tool in iter_tool_packages(root):
            by_id[tool["id"]] = tool
    return list(by_id.values())
