"""Install declared ZMod Python dependencies into the shared marketplace folder."""

from __future__ import annotations

import importlib
from typing import Callable, Iterable, Optional

from core.marketplace import dirs, pydeps


def pip_meta_from_tool(tool: dict | None) -> dict:
    """Merge pip-related fields from a plugin register() dict."""
    if not tool:
        return {}
    out: dict = {}
    for key in (
        "python_dependencies",
        "python_dependency_urls",
        "python_pip_specs",
        "python_dependency_imports",
    ):
        val = tool.get(key)
        if val:
            out[key] = val
    return out


def has_python_dependencies(meta: dict) -> bool:
    return bool(_specs_from_tool_meta(meta))


def declared_dependency_labels(meta: dict) -> list[str]:
    labels: list[str] = []
    for name in (meta.get("python_dependencies") or {}):
        labels.append(str(name))
    for url in meta.get("python_dependency_urls") or meta.get("python_pip_specs") or []:
        u = str(url)
        if "github.com" in u:
            labels.append(u.rsplit("/", 1)[-1].replace(".git", "") or "git dependency")
        else:
            labels.append(u[:48])
    return labels


def _import_lists(meta: dict) -> tuple[list[str], list[str]]:
    required = [
        str(m).strip()
        for m in (meta.get("python_dependency_imports_required") or [])
        if str(m).strip()
    ]
    optional = [
        str(m).strip()
        for m in (meta.get("python_dependency_imports_optional") or [])
        if str(m).strip()
    ]
    if not required and not optional:
        required = [
            str(m).strip()
            for m in (meta.get("python_dependency_imports") or [])
            if str(m).strip()
        ]
    return required, optional


def _imports_ok_list(modules: list[str]) -> bool:
    for mod in modules:
        try:
            importlib.import_module(mod)
        except ImportError:
            return False
    return True


def dependency_status(meta: dict) -> tuple[bool, str]:
    """Whether declared deps are installed and importable."""
    if not has_python_dependencies(meta):
        return True, ""
    pydeps.activate()
    required, optional = _import_lists(meta)
    if required and _imports_ok_list(required):
        root = dirs.dependency_root()
        note = ""
        missing_opt = [m for m in optional if not _imports_ok_list([m])]
        if missing_opt:
            note = f" Optional not loaded: {', '.join(missing_opt)}."
        return True, f"Python dependencies ready - {root}{note}"
    imports = required or [
        str(m).strip() for m in (meta.get("python_dependency_imports") or []) if str(m).strip()
    ]
    if imports and _imports_ok_list(imports):
        root = dirs.dependency_root()
        return True, f"Python dependencies ready - {root}"
    specs = _specs_from_tool_meta(meta)
    missing = missing_specs(specs)
    failed = [m for m in imports if not _imports_ok_list([m])]
    if missing:
        short = ", ".join(missing[:5])
        if len(missing) > 5:
            short += "…"
        return False, f"Python packages not installed yet ({short})"
    if failed:
        return False, f"Installed but not importable: {', '.join(failed)} (try Install dependencies again)"
    root = dirs.dependency_root()
    return True, f"Python dependencies ready — {root}"


def marketplace_row_fields(meta: dict) -> dict:
    """Extra keys for Marketplace module cards."""
    has_py = has_python_dependencies(meta)
    ready, detail = dependency_status(meta) if has_py else (True, "")
    native = dict(meta.get("native_dependencies") or {})
    return {
        "pip_meta": meta,
        "has_python_deps": has_py,
        "python_deps_ready": ready if has_py else True,
        "python_deps_detail": detail,
        "native_dep_packs": list(native.keys()),
        "needs_setup": has_py and not ready,
    }


def _specs_from_tool_meta(meta: dict) -> list[str]:
    specs: list[str] = []
    for name, ver in (meta.get("python_dependencies") or {}).items():
        name = str(name).strip()
        if not name:
            continue
        ver = str(ver).strip() if ver is not None else ""
        if ver and ver.startswith(("git+", "http://", "https://")):
            specs.append(ver)
        elif ver:
            specs.append(f"{name}{ver}" if ver.startswith(("=", "<", ">", "!")) else f"{name}=={ver}")
        else:
            specs.append(name)
    for url in meta.get("python_dependency_urls") or meta.get("python_pip_specs") or []:
        u = str(url).strip()
        if u:
            specs.append(u)
    return specs


def missing_specs(specs: Iterable[str]) -> list[str]:
    """Return pip specs that do not appear installed in dependency_root."""
    if not specs:
        return []
    root = dirs.dependency_root()
    installed = pydeps._installed(root)  # noqa: SLF001 — shared installer
    missing: list[str] = []
    for spec in specs:
        s = str(spec).strip()
        if s.startswith(("git+", "http://", "https://")):
            # Git installs are verified via python_dependency_imports, not dist-info name.
            continue
        key = pydeps.normalize_name(
            s.split("[")[0].split("@")[0].split("==")[0].split(">=")[0]
        )
        if key not in installed:
            missing.append(s)
    return missing


def _imports_ok(meta: dict) -> bool:
    required, optional = _import_lists(meta)
    if required:
        return _imports_ok_list(required)
    for mod in meta.get("python_dependency_imports") or []:
        mod = str(mod).strip()
        if not mod:
            continue
        try:
            importlib.import_module(mod)
        except ImportError:
            return False
    return True


def ensure_pip_specs(
    specs: list[str],
    *,
    on_line: Optional[Callable[[str], None]] = None,
) -> list[str]:
    """
    pip install --target <dependency_root> for each spec (internet required).
    Returns normalized distribution names installed/updated.
    """
    if not specs:
        return []

    from core.marketplace.pip_host import pip_install_into

    target = dirs.dependency_root()
    pip_install_into(target, list(specs), on_line=on_line)
    pydeps.activate()
    return [pydeps.normalize_name(s) for s in specs if not str(s).startswith(("git+", "http"))]


def ensure_tool_dependencies(meta: dict, *, on_line: Optional[Callable[[str], None]] = None) -> list[str]:
    specs = _specs_from_tool_meta(meta)
    pydeps.activate()
    if _imports_ok(meta):
        return []
    need = missing_specs(specs)
    if not need:
        need = [s for s in specs if not str(s).startswith(("git+", "http://", "https://"))]
    git_specs = [s for s in specs if str(s).startswith(("git+", "http://", "https://"))]
    if git_specs and not _imports_ok(meta):
        need = list(dict.fromkeys([*need, *git_specs]))
    installed = ensure_pip_specs(need, on_line=on_line)
    pydeps.activate()
    if not _imports_ok(meta):
        raise RuntimeError(
            "Packages were installed but imports still failed. "
            f"Expected: {', '.join(meta.get('python_dependency_imports') or [])}. "
            "Check firewall/proxy or set ZMT_PIP_PYTHON to a working Python."
        )
    return installed
