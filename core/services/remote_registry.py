"""Generic Remote Hub registration for ZMods.

ZMods opt into Remote Hub by returning a literal ``remote`` dictionary from
their ``register(manager)`` metadata.  Remote Hub uses this registry instead
of hard-coded imports of individual modules.

Discovery is metadata-only.  A ZMod is imported for its web server only when
the service is actually started.
"""

from __future__ import annotations

import importlib
import sys
# Older published ZMods may omit server_attr. Keep the well-known Media
# Player / Media Downloader instances on the page manager so Go Live and
# the desktop UI share one HTTP server.
_DEFAULT_SERVER_ATTR = {
    "music": "music_web_server",
    "yt": "yt_web_server",
    "media_downloader": "yt_web_server",
    "mobile_registry": "mobile_registry_server",
    "vault": "vault_web_server",
    "send": "quick_send_web_server",
    "quick_send": "quick_send_web_server",
    "games": "gaming_hub_web_server",
    "notes": "notes_web_server",
    "ai_chat": "ai_chat_web_server",
    "chat": "ai_chat_web_server",
    "stream": "stream_service_web_server",
}


def _safe_int(value, default=0):
    try:
        value = int(value)
        return value if value > 0 else default
    except (TypeError, ValueError):
        return default


def get_remote_services(manager) -> list[dict]:
    """Return the currently loaded ZMods that explicitly opted into Remote Hub."""
    services = []
    seen = set()

    for tool in list(getattr(manager, "get_tools", lambda: [])() or []):
        remote = tool.get("remote")
        if not isinstance(remote, dict) or not remote.get("enabled", False):
            continue

        service_id = str(
            remote.get("service_id")
            or tool.get("_module_id")
            or tool.get("name")
            or ""
        ).strip()
        if not service_id or service_id in seen:
            continue

        import_name = str(tool.get("_import_name") or "").strip()
        factory = _resolve_factory_spec(remote, import_name)
        if not factory:
            # A missing factory is a registration error, not a reason to make
            # the entire Remote Hub fail.
            continue

        service = {
            "service_id": service_id,
            "name": str(remote.get("name") or tool.get("name") or service_id),
            "category": str(tool.get("category") or remote.get("category") or "Other"),
            "desc": str(remote.get("desc") or tool.get("desc") or ""),
            "icon": str(remote.get("icon") or tool.get("icon") or "📦"),
            "local_port": _safe_int(remote.get("local_port"), 0),
            "https_port": _safe_int(remote.get("https_port"), 0),
            "server_factory": factory,
            "server_attr": str(
                remote.get("server_attr") or _DEFAULT_SERVER_ATTR.get(service_id) or ""
            ).strip(),
            "hub_card": bool(remote.get("hub_card", True)),
            "import_name": import_name,
            "tool": tool,
        }
        if not service["local_port"]:
            continue
        if not service["https_port"]:
            continue

        seen.add(service_id)
        services.append(service)

    services.sort(key=lambda item: (item["category"].lower(), item["name"].lower()))
    return services


def _resolve_factory_spec(remote: dict, import_name: str) -> str:
    factory = str(remote.get("server_factory") or "").strip()
    attr = ""
    module_name = ""
    if ":" in factory:
        module_name, _, attr = factory.partition(":")
        attr = attr.split(".")[-1].strip()
        module_name = module_name.strip()
    elif factory:
        attr = factory
    if not attr:
        attr = "create_remote_server"
    if import_name:
        return f"{import_name}:{attr}"
    if module_name and attr:
        return f"{module_name}:{attr}"
    return ""


def load_factory(spec: str, import_name: str = ""):
    """Resolve ``package.module:callable`` lazily, including overlay ZMods."""
    module_name, separator, attr_name = str(spec).partition(":")
    if not separator or not module_name or not attr_name:
        raise ValueError(f"Invalid Remote Hub server factory: {spec!r}")
    attr_name = attr_name.split(".")[-1]
    module = _import_module(module_name, import_name)
    factory = getattr(module, attr_name, None)
    if factory is None and import_name and import_name != module_name:
        module = _import_module(import_name, "")
        factory = getattr(module, attr_name, None)
    if not callable(factory):
        raise TypeError(f"Remote Hub factory is not callable: {spec}")
    return factory


def _import_module(module_name: str, fallback_name: str = ""):
    names = [module_name]
    if fallback_name and fallback_name not in names:
        names.append(fallback_name)
    last_error = None
    for name in names:
        if not name:
            continue
        existing = sys.modules.get(name)
        if existing is not None:
            return existing
        try:
            return importlib.import_module(name)
        except Exception as exc:
            last_error = exc
    if last_error is not None:
        raise last_error
    raise ImportError(f"Could not import Remote Hub factory module {module_name!r}")


def _existing_server(manager, attr: str):
    if not attr or manager is None:
        return None
    existing = getattr(manager, attr, None)
    if existing is not None:
        return existing
    container = getattr(manager, "container", None)
    if container is not None:
        return getattr(container, attr, None)
    return None


def create_server(service: dict, manager):
    """Create a registered server lazily, reusing one already attached to the app."""
    attr = str(service.get("server_attr") or "").strip()
    if attr:
        existing = _existing_server(manager, attr)
        if existing is not None:
            return existing

    factory = load_factory(service["server_factory"], service.get("import_name") or "")
    try:
        server = factory(manager=manager)
    except TypeError:
        # Keep simple third-party ZMods easy to author: factories may omit
        # the manager argument when they do not need it.
        server = factory()

    if attr and manager is not None and server is not None:
        container = getattr(manager, "container", None)
        if container is not None and getattr(container, attr, None) is not None:
            pass
        elif getattr(manager, attr, None) is None:
            setattr(manager, attr, server)
    return server
