"""PageManager stand-in for the Qt shell."""

from __future__ import annotations

from PySide6.QtCore import QTimer

from core.qt.loading_view import _ResolvePageJob
from core.qt.music_preload import (
    MEDIA_DL_TOOL_NAME,
    MEDIA_TOOL_NAME,
    consume_warmed_page,
    finish_pending_open,
    preimported_page_class,
    warmed_page,
)

_OPEN_HINTS = {
    MEDIA_TOOL_NAME: "Opening music player…",
    MEDIA_DL_TOOL_NAME: "Opening media downloader…",
}


class PageBridge:
    _detached_resolve_jobs: list = []

    def __init__(self, container, window, plugin_manager, settings):
        self.container = container
        self.window = window
        self.plugin_manager = plugin_manager
        self.settings = settings
        self.pages = {}
        self.current = None
        self.current_name = None
        self._tool_load_gen = 0
        self._tool_load_job = None

    @classmethod
    def _detach_resolve_job(cls, job):
        if job is None:
            return
        cls._detached_resolve_jobs.append(job)

        def _release():
            try:
                cls._detached_resolve_jobs.remove(job)
            except ValueError:
                pass
            job.deleteLater()

        job.finished.connect(_release)

    def after(self, ms, callback):
        return self.container.after(ms, callback)

    def add_page(self, name, page):
        self.pages[name] = page

    def show_page(self, name):
        prev = self.current
        if name in ("catalog", "settings", "now", "marketplace"):
            self._tool_load_gen += 1
            if prev is not None and hasattr(prev, "on_hide") and prev is not self.pages.get(name):
                try:
                    prev.on_hide()
                except Exception:
                    pass
            self.window.show_qt_page(name)
            self.current = self.pages.get(name)
            self.current_name = name
            self._discord(name)
            self._restore_default_theme()
            page = self.pages.get(name)
            if page is not None and hasattr(page, "on_show"):
                try:
                    page.on_show()
                except Exception as e:
                    print(f"[PageBridge] on_show failed for {name}: {e}")
            return

        tool = self._tool_by_name(name)
        page = self.pages.get(name) or warmed_page(self, name)
        if page is not None:
            self.pages[name] = page
            consume_warmed_page(name)
            self._present_qt_tool(name, page, prev)
            return

        if tool is None or not tool.get("open_qt"):
            print(f"[PageBridge] Missing Qt page: {name}")
            return
        self.plugin_manager.ensure_tool_loaded(name)
        tool = self._tool_by_name(name) or tool
        self._begin_open_qt_tool(name, tool, prev)

    def get_tools(self):
        return self.plugin_manager.get_tools()

    def _begin_open_qt_tool(self, name, tool, prev):
        self._tool_load_gen += 1
        gen = self._tool_load_gen
        page = self.pages.get(name) or warmed_page(self, name)
        if page is not None:
            self.pages[name] = page
            consume_warmed_page(name)
            self._present_qt_tool(name, page, prev)
            return

        page_class = preimported_page_class(name)
        if page_class is not None:
            hint = _OPEN_HINTS.get(name, f"Opening {name}…")
            self.window.show_qt_loading(hint, module_id=name)
            if prev is not None and hasattr(prev, "on_hide"):
                try:
                    prev.on_hide()
                except Exception:
                    pass
            QTimer.singleShot(
                0, lambda: self._finish_open_qt_tool(name, tool, page_class, gen)
            )
            return

        if self._tool_load_job is not None:
            old = self._tool_load_job
            try:
                old.finished_ok.disconnect()
                old.failed.disconnect()
            except Exception:
                pass
            self._detach_resolve_job(old)
            self._tool_load_job = None

        hint = _OPEN_HINTS.get(name, f"Opening {name}…")
        self.window.show_qt_loading(hint, module_id=name)
        if prev is not None and hasattr(prev, "on_hide"):
            try:
                prev.on_hide()
            except Exception:
                pass

        spec = tool.get("_qt_page_spec")
        if spec is None:
            QTimer.singleShot(0, lambda: self._finish_open_qt_tool_sync(name, tool, gen))
            return

        job = _ResolvePageJob(spec)
        self._tool_load_job = job

        def on_ok(page_class):
            if gen != self._tool_load_gen:
                return
            finished_job = self._tool_load_job
            self._tool_load_job = None
            self._detach_resolve_job(finished_job)
            if finish_pending_open(
                self,
                name,
                gen,
                lambda n, p: self._present_qt_tool(n, p),
            ):
                return
            QTimer.singleShot(0, lambda: self._finish_open_qt_tool(name, tool, page_class, gen))

        def on_fail(err):
            if gen != self._tool_load_gen:
                return
            finished_job = self._tool_load_job
            self._tool_load_job = None
            self._detach_resolve_job(finished_job)
            print(f"[PageBridge] open_qt failed for {name}: {err}")
            self.window.show_qt_page("catalog")
            self.current = self.pages.get("catalog")
            self.current_name = "catalog"

        job.finished_ok.connect(on_ok)
        job.failed.connect(on_fail)
        job.start()

    def _finish_open_qt_tool_sync(self, name, tool, gen):
        if gen != self._tool_load_gen:
            return
        try:
            page = tool["open_qt"](self)
        except Exception as e:
            import traceback

            traceback.print_exc()
            print(f"[PageBridge] open_qt failed for {name}: {e}")
            self.window.show_qt_page("catalog")
            self.current = self.pages.get("catalog")
            self.current_name = "catalog"
            return
        if page is None:
            print(f"[PageBridge] open_qt() returned None for {name}")
            self.window.show_qt_page("catalog")
            self.current = self.pages.get("catalog")
            self.current_name = "catalog"
            return
        self.pages[name] = page
        self._present_qt_tool(name, page)

    def _finish_open_qt_tool(self, name, tool, page_class, gen):
        if gen != self._tool_load_gen:
            return
        module_id = tool.get("_module_id") or name
        try:
            from core.qt.module_shell import open_qt_module

            page = open_qt_module(self, module_id, page_class)
        except Exception as e:
            import traceback

            traceback.print_exc()
            print(f"[PageBridge] open_qt failed for {name}: {e}")
            self.window.show_qt_page("catalog")
            self.current = self.pages.get("catalog")
            self.current_name = "catalog"
            return
        if page is None:
            print(f"[PageBridge] open_qt() returned None for {name}")
            self.window.show_qt_page("catalog")
            self.current = self.pages.get("catalog")
            self.current_name = "catalog"
            return
        self.pages[name] = page
        self._present_qt_tool(name, page)

    def _present_qt_tool(self, name, page, prev=None):
        if prev is None:
            prev = self.current
        if prev is not None and hasattr(prev, "on_hide") and prev is not page:
            try:
                prev.on_hide()
            except Exception:
                pass
        self.window.show_qt_tool(page)
        self.current = page
        self.current_name = name
        self._discord(name)
        if hasattr(page, "on_show"):
            try:
                page.on_show()
            except Exception as e:
                print(f"[PageBridge] on_show failed for {name}: {e}")

    def _tool_by_name(self, name):
        for tool in self.plugin_manager.get_tools():
            if tool.get("name") == name:
                return tool
        return None

    def _discord(self, name, details=None, state=None):
        """Update Discord Rich Presence.

        When called with just a page name the display is:
          details = page name   state = "Using Z's Multi Tool"
        Callers (e.g. MusicPage) may pass explicit details/state to override.
        """
        try:
            if details is None:
                details = name
            if state is None:
                state = "Using Z's Multi Tool"
            mode = str(self.settings.get("discord_rpc_mode") or "auto").lower()
            if mode == "custom":
                self.container.discord_service.apply_settings_presence(None, None)
                return
            self.container.discord_service.apply_settings_presence(details, state)
        except Exception:
            pass

    def discord_media(self, label, playstate, meta=None):
        """Sync the active Media Player track to Discord Rich Presence.

        Use embedded/library title and artist when available. Fall back to the
        filename when title metadata is missing.
        """
        import os

        if str(self.settings.get("discord_rpc_mode") or "auto").lower() != "auto":
            return
        if self.current_name != "Media Player":
            return
        if playstate == "idle" or (not label and not meta):
            self._discord("Media Player")
            return

        meta = meta if isinstance(meta, dict) else {}
        path = str(meta.get("path") or "")
        filename = os.path.basename(path) if path else ""
        title = str(meta.get("title") or "").strip()
        artist = str(meta.get("artist") or "").strip()

        # UI label already uses the metadata title/artist when available.
        # Strip artist from the label only when title metadata is absent.
        if not title:
            title = filename or str(label or "").strip() or "Unknown track"
            if artist and title.startswith(artist + " — "):
                title = title[len(artist) + 3:].strip()
        if not title and label:
            title = str(label).strip()

        if not title:
            title = "Unknown track"

        status = "Paused" if playstate == "paused" else "Playing"
        state = f"{artist} • {status}" if artist else status
        self._discord(title, state=state)

    def _restore_default_theme(self):
        try:
            from core.theme import restore_default_theme

            restore_default_theme()
        except Exception:
            pass
