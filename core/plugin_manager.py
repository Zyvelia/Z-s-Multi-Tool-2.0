import importlib
import os
import sys


def _resolve_page(spec):
    if not isinstance(spec, str):
        return spec
    mod_name, cls_name = spec.rsplit(":", 1)
    return getattr(importlib.import_module(mod_name), cls_name)


def resolve_qt_page(spec):
    """Import and return a ZMod Qt page class (safe to call off the UI thread)."""
    return _resolve_page(spec)


class PluginManager:

    def __init__(self):
        self.tools = []

    # =====================================================
    # TOOL REGISTRATION
    # =====================================================

    def register(self, tool: dict):
        """
        Tool format:
        {
            "name": str,
            "category": str,
            "desc": str,
            "open": callable,          # legacy
            "page_class": type,        # preferred — auto-wrapped with settings + themes
        }
        """
        tool = dict(tool)
        name = tool.get("name", "")

        qt_page = tool.pop("qt_page", None)
        tool.pop("page_class", None)
        tool.pop("widget", None)
        if qt_page is not None:
            tool["_qt_page_spec"] = qt_page

            def _open_qt(manager, pc=qt_page, mid=name):
                from core.qt.module_shell import open_qt_module

                return open_qt_module(manager, mid, _resolve_page(pc))

            tool["open_qt"] = _open_qt

        self.tools.append(tool)

    def get_tools(self):
        return self.tools

    def clear(self):
        self.tools.clear()

    # =====================================================
    # PLUGIN LOADER
    # =====================================================

    def load_plugins(self, module_folder="modules", *, lazy: bool | None = None):
        """
        Auto-import modules and let them self-register
        via `register(manager)` function.

        When *lazy* is true (default from settings), only read ``register({...})``
        metadata from source files at startup; import each package when a tool
        is opened.
        """

        self.clear()

        if lazy is None:
            try:
                from core.settings import SettingsManager

                lazy = bool(SettingsManager().get("lazy_load_plugins", True))
            except Exception:
                lazy = True

        print(
            "[PluginManager] Loading plugins"
            + (" (lazy metadata scan)…" if lazy else "…")
        )
        self._lazy_mode = lazy

        # Put any previously-installed Marketplace module dependencies
        # (bundled Python wheels, native asset packs like VLC/ffmpeg) on
        # sys.path / the DLL search path *before* importing any module that
        # might need them.
        try:
            from core.marketplace import pydeps
            pydeps.activate()
        except Exception as exc:
            print("[PluginManager] pydeps.activate() failed:", exc)
        try:
            from core.marketplace import native_assets
            native_assets.apply_pending_native_installs()
            native_assets.activate_installed()
            # Point python-vlc at the marketplace-installed libvlc.dll so it
            # doesn't fall back to a relative CWD lookup that fails in frozen builds.
            from core.marketplace import dirs as _mpdirs
            import os as _os
            _vlc_dir = _mpdirs.native_assets_root() / "vlc-win64"
            if _vlc_dir.is_dir():
                _os.environ.setdefault("PYTHON_VLC_LIB_PATH", str(_vlc_dir / "libvlc.dll"))
        except Exception as exc:
            print("[PluginManager] native_assets.activate_installed() failed:", exc)

        # When frozen (PyInstaller), --add-data files are extracted to
        # sys._MEIPASS at runtime, NOT to the exe's working directory.
        # sys._MEIPASS is already on sys.path (bootloader adds it), so the
        # dotted import name "modules.xxx" still resolves fine — we just
        # need to point the directory SCAN at the right place.
        if getattr(sys, "frozen", False):
            base_path = sys._MEIPASS
        else:
            base_path = os.getcwd()

        scan_path = os.path.join(base_path, module_folder)

        # Public/Client builds must never treat modules that happen to be
        # present inside the frozen PyInstaller image as installed ZMods.
        # PyInstaller can pull individual `modules.*` packages into a Client
        # because Core has optional runtime references to them. If we scan
        # the frozen `modules/` directory here, those unrelated dependencies
        # become visible as user-installed tools.
        #
        # Developer builds (and normal source runs) are allowed to scan the
        # bundled source tree so the Publisher can develop/test ZMods.
        try:
            from core.marketplace.dev_loader import is_developer_build
            allow_bundled_scan = bool(is_developer_build())
        except Exception:
            allow_bundled_scan = not getattr(sys, "frozen", False)

        self._enable_marketplace_overlay()
        if allow_bundled_scan and os.path.exists(scan_path):
            if lazy:
                self._scan_and_register_lazy(scan_path, module_folder)
            else:
                self._scan_and_load(scan_path, module_folder)
            self._tag_untagged("bundled")
        elif allow_bundled_scan:
            print(f"[PluginManager] No bundled modules folder at {scan_path}")
        else:
            print("[PluginManager] Client build: skipping bundled modules; only Marketplace ZMods are loaded")

        overlay_path = self._overlay_path()
        if overlay_path and os.path.isdir(overlay_path) and os.listdir(overlay_path):
            self._forget_overlay_imports()
            self._patch_overlay_package_paths()
            print("[PluginManager] Scanning marketplace overlay:", overlay_path)
            if lazy:
                self._scan_and_register_lazy(overlay_path, module_folder)
            else:
                self._scan_and_load(overlay_path, module_folder)
            self._tag_untagged("marketplace")

        self._dedupe_tools()
        self._apply_installed_meta()

        print(f"[PluginManager] Loaded plugins: {len(self.tools)}")

    def ensure_tool_loaded(self, tool_name: str) -> None:
        """Import a lazy ZMod package so ``register()`` side effects run."""
        name = (tool_name or "").strip()
        if not name:
            return
        lazy_tools = [
            t for t in self.tools if t.get("name") == name and t.get("_lazy")
        ]
        if not lazy_tools:
            return
        mod_name = str(lazy_tools[0].get("_lazy_module") or "").strip()
        if not mod_name:
            return
        print(f"[PluginManager] Loading module for {name}: {mod_name}")
        module = importlib.import_module(mod_name)
        before = len(self.tools)
        if hasattr(module, "register"):
            module.register(self)
            self._bind_loaded_module(module, before)
        self.tools = [
            t
            for t in self.tools
            if not (t.get("_lazy") and t.get("name") == name)
        ]
        self._dedupe_tools()
        self._apply_installed_meta()

    def _register_lazy_tool(self, meta: dict, module_name: str) -> None:
        tool = dict(meta)
        tool["_lazy_module"] = module_name
        self.register(tool)
        if self.tools:
            self.tools[-1]["_lazy"] = True

    def _scan_and_register_lazy(self, scan_path, dotted_prefix, depth=0, max_depth=None):
        from pathlib import Path

        from core.marketplace.discover import register_dict_from_path

        for item in sorted(os.listdir(scan_path)):
            if item == "__pycache__" or item.startswith("."):
                continue

            path = os.path.join(scan_path, item)

            try:
                if os.path.isdir(path):
                    init_py = os.path.join(path, "__init__.py")
                    if os.path.exists(init_py):
                        module_name = f"{dotted_prefix}.{item}"
                        meta = register_dict_from_path(Path(init_py))
                        if meta:
                            print("[PluginManager] Indexed package:", module_name)
                            self._register_lazy_tool(meta, module_name)
                        else:
                            print(
                                "[PluginManager] Non-literal register(); importing:",
                                module_name,
                            )
                            module = importlib.import_module(module_name)
                            if hasattr(module, "register"):
                                before = len(self.tools)
                                module.register(self)
                                self._bind_loaded_module(module, before)
                    elif max_depth is None or depth < max_depth:
                        self._scan_and_register_lazy(
                            path,
                            f"{dotted_prefix}.{item}",
                            depth=depth + 1,
                            max_depth=max_depth,
                        )
                elif item.endswith(".py") and item != "__init__.py":
                    src_path = Path(path)
                    try:
                        text = src_path.read_text(encoding="utf-8")
                    except Exception:
                        text = ""
                    if "def register" not in text:
                        continue
                    meta = register_dict_from_path(src_path)
                    module_name = f"{dotted_prefix}.{item[:-3]}"
                    if meta:
                        print("[PluginManager] Indexed file:", module_name)
                        self._register_lazy_tool(meta, module_name)
                    else:
                        module = importlib.import_module(module_name)
                        if hasattr(module, "register"):
                            before = len(self.tools)
                            module.register(self)
                            self._bind_loaded_module(module, before)
            except Exception as e:
                print(f"[PluginManager] Failed indexing {item}: {e}")

    def reload(self):
        importlib.invalidate_caches()
        self.load_plugins()

    def _overlay_path(self):
        try:
            from core.marketplace import dirs

            return str(dirs.overlay_modules())
        except Exception:
            return ""

    def _enable_marketplace_overlay(self):
        overlay = self._overlay_path()
        if not overlay:
            return
        try:
            modules = importlib.import_module("modules")
        except Exception:
            # A public Client may contain no bundled `modules/` package at all.
            # Create a lightweight namespace package so an installed ZMod can
            # still be imported from the Marketplace overlay.
            import types

            modules = types.ModuleType("modules")
            modules.__path__ = []
            modules.__package__ = "modules"
            sys.modules["modules"] = modules
        paths = list(getattr(modules, "__path__", []))
        if overlay in paths:
            paths.remove(overlay)
        modules.__path__ = [overlay] + paths

    def _patch_overlay_package_paths(self):
        overlay = self._overlay_path()
        if not overlay or not os.path.isdir(overlay):
            return
        for dirpath, dirnames, _filenames in os.walk(overlay):
            dirnames[:] = [d for d in dirnames if d != "__pycache__" and not d.startswith(".")]
            rel = os.path.relpath(dirpath, overlay)
            if rel == ".":
                continue
            dotted = "modules." + rel.replace(os.sep, ".")
            try:
                pkg = importlib.import_module(dotted)
            except Exception:
                continue
            if not hasattr(pkg, "__path__"):
                continue
            paths = list(pkg.__path__)
            if dirpath in paths:
                paths.remove(dirpath)
            pkg.__path__ = [dirpath] + paths

    def _forget_overlay_imports(self):
        try:
            from core.marketplace.client import load_installed
            from core.marketplace.reload_app import forget_module_imports
        except Exception:
            return
        for rec in load_installed().values():
            forget_module_imports(rec.get("relpath"))

    def _tag_untagged(self, origin: str):
        from core.marketplace import dirs

        for tool in self.tools:
            if tool.get("_origin"):
                continue
            tool["_origin"] = origin
            tool["_module_id"] = dirs.slug(tool.get("name") or "")
            tool["_build"] = 0 if origin == "bundled" else tool.get("_build") or 0

    def _dedupe_tools(self):
        by_name = {}
        for tool in self.tools:
            name = tool.get("name")
            prev = by_name.get(name)
            if prev is None or tool.get("_origin") == "marketplace":
                by_name[name] = tool
        self.tools = list(by_name.values())

    def _apply_installed_meta(self):
        try:
            from core.marketplace import dirs
            from core.marketplace.client import load_installed
        except Exception:
            return
        records = load_installed()
        for tool in self.tools:
            mid = tool.get("_module_id") or dirs.slug(tool.get("name") or "")
            rec = records.get(mid)
            if not rec:
                continue
            tool["_module_id"] = mid
            tool["_build"] = int(rec.get("build") or 0)
            tool["_origin"] = rec.get("origin") or tool.get("_origin")
            tool["_label"] = rec.get("label")
            # Preserve Remote Hub opt-in metadata from marketplace manifests.
            # This lets installed ZMods remain discoverable even when the
            # registration metadata is not re-evaluated during an app reload.
            remote = rec.get("remote")
            if isinstance(remote, dict) and remote.get("enabled") and not isinstance(tool.get("remote"), dict):
                tool["remote"] = dict(remote)

    def _bind_loaded_module(self, module, before_count: int):
        """Remember the real import path of a just-registered ZMod.

        Marketplace overlays can land at ``modules.Media.Media Player`` (spaces
        included). Remote Hub factories must use that live name, not a path
        baked into an older .zmod manifest.
        """
        import_name = getattr(module, "__name__", "") or ""
        for tool in self.tools[before_count:]:
            tool["_import_name"] = import_name
            remote = tool.get("remote")
            if not isinstance(remote, dict):
                continue
            factory = str(remote.get("server_factory") or "").strip()
            attr = factory.partition(":")[2] if ":" in factory else factory
            attr = attr.split(".")[-1].strip()
            if not attr and hasattr(module, "create_remote_server"):
                attr = "create_remote_server"
            if attr and hasattr(module, attr):
                remote["server_factory"] = f"{import_name}:{attr}"
            elif not factory and hasattr(module, "create_remote_server"):
                remote["server_factory"] = f"{import_name}:create_remote_server"

    def _scan_and_load(self, scan_path, dotted_prefix, depth=0, max_depth=None):
        """
        Scans `scan_path` and imports/registers whatever it finds.

        - A directory containing __init__.py is a tool package: import it
          and call its register(manager) if present. Recursion stops here
          — a tool package's own internal subfolders are never mistaken
          for more category folders.
        - A directory WITHOUT __init__.py is treated as a plain category
          folder (e.g. modules/Files/, modules/Security/Network/) used
          only to group tool folders in the filesystem — it has no
          registration of its own, so we recurse into it looking for
          tool packages instead of importing it directly. Category
          nesting can now go arbitrarily deep (modules/Cat/Subcat/Tool/,
          etc). Set `max_depth` to cap how many category levels deep the
          scan will go; leave it as None for unlimited recursion.
        - A loose .py file (not __init__.py) is a single-file module.
        """

        for item in sorted(os.listdir(scan_path)):

            if item == "__pycache__" or item.startswith("."):
                continue

            path = os.path.join(scan_path, item)

            try:
                if os.path.isdir(path):
                    if os.path.exists(os.path.join(path, "__init__.py")):
                        # ---------------- PACKAGE MODULE ----------------
                        module_name = f"{dotted_prefix}.{item}"
                        print("[PluginManager] Import package:", module_name)

                        module = importlib.import_module(module_name)

                        # call register(manager)
                        if hasattr(module, "register"):
                            before = len(self.tools)
                            module.register(self)
                            self._bind_loaded_module(module, before)

                    elif max_depth is None or depth < max_depth:
                        # ---------------- CATEGORY FOLDER ----------------
                        print("[PluginManager] Scanning category folder:", item)
                        self._scan_and_load(
                            path,
                            f"{dotted_prefix}.{item}",
                            depth=depth + 1,
                            max_depth=max_depth,
                        )

                    else:
                        print(f"[PluginManager] Skipping (no __init__.py, too deep): {item}")

                # ---------------- SINGLE FILE MODULE ----------------
                elif item.endswith(".py") and item != "__init__.py":
                    try:
                        with open(path, encoding="utf-8") as fh:
                            src = fh.read()
                    except Exception:
                        src = ""
                    if "def register" not in src:
                        continue
                    module_name = f"{dotted_prefix}.{item[:-3]}"
                    print("[PluginManager] Import file:", module_name)

                    module = importlib.import_module(module_name)

                    if hasattr(module, "register"):
                        before = len(self.tools)
                        module.register(self)
                        self._bind_loaded_module(module, before)

            except Exception as e:
                print(f"[PluginManager] Failed loading {item}: {e}")