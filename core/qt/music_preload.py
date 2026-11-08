"""Warm heavy Qt modules in the background so opening them feels instant."""

from __future__ import annotations

from PySide6.QtCore import QThread, Signal, QTimer

MEDIA_TOOL_NAME = "Media Player"
MEDIA_DL_TOOL_NAME = "Media Downloader"

_PRELOAD_TOOL_NAMES = (MEDIA_TOOL_NAME, MEDIA_DL_TOOL_NAME)
# Building the full Qt page during preload blocked the GUI for a long time
# (yt-dlp dep check + heavy widgets). Only import the page class; build on open.
_IMPORT_ONLY_PRELOAD = frozenset({MEDIA_DL_TOOL_NAME})

_warm: dict[str, dict] = {}

# Keep preload threads alive until QThread.finished — otherwise Python GC can
# destroy the QObject while run() is still executing (Qt aborts with
# "QThread: Destroyed while thread is still running").
_ACTIVE_PRELOAD_JOBS: list["_ImportMediaPageJob"] = []


def _bucket(tool_name: str) -> dict:
    if tool_name not in _warm:
        _warm[tool_name] = {
            "page_class": None,
            "page_widget": None,
            "importing": False,
            "building": False,
            "error": None,
        }
    return _warm[tool_name]


def _media_tool(page_manager, tool_name: str) -> dict | None:
    for tool in page_manager.plugin_manager.get_tools():
        if tool.get("name") == tool_name:
            return tool
    return None


def warmed_page(page_manager, tool_name: str):
    if tool_name not in _PRELOAD_TOOL_NAMES:
        return page_manager.pages.get(tool_name)
    w = _bucket(tool_name).get("page_widget")
    if w is not None:
        return w
    return page_manager.pages.get(tool_name)


def preimported_page_class(tool_name: str):
    """Page class warmed on a worker thread; UI not constructed yet."""
    if tool_name not in _PRELOAD_TOOL_NAMES:
        return None
    b = _bucket(tool_name)
    if b.get("page_widget") is not None:
        return None
    return b.get("page_class")


def consume_warmed_page(tool_name: str):
    if tool_name not in _PRELOAD_TOOL_NAMES:
        return None
    b = _bucket(tool_name)
    page = b.get("page_widget")
    b["page_widget"] = None
    b["page_class"] = None
    return page


class _ImportMediaPageJob(QThread):
    finished_ok = Signal(object)
    failed = Signal(str)

    def __init__(self, spec: str):
        super().__init__()
        self.setObjectName("ModulePreloadImport")
        self._spec = spec

    def run(self):
        try:
            from core.plugin_manager import resolve_qt_page

            self.finished_ok.emit(resolve_qt_page(self._spec))
        except Exception as exc:
            self.failed.emit(str(exc))


def schedule_module_preload(page_manager, tool_name: str) -> None:
    """Import a module on a worker thread, then build its Qt page on the GUI thread."""
    if tool_name not in _PRELOAD_TOOL_NAMES:
        return
    b = _bucket(tool_name)
    if b.get("page_widget") is not None:
        return
    if page_manager.pages.get(tool_name) is not None:
        return
    if b.get("importing") or b.get("building"):
        return

    tool = _media_tool(page_manager, tool_name)
    if not tool:
        return
    spec = tool.get("_qt_page_spec")
    if not spec:
        return

    b["importing"] = True
    b["error"] = None
    job = _ImportMediaPageJob(spec)
    if job not in _ACTIVE_PRELOAD_JOBS:
        _ACTIVE_PRELOAD_JOBS.append(job)

    def _release_job():
        try:
            _ACTIVE_PRELOAD_JOBS.remove(job)
        except ValueError:
            pass
        job.deleteLater()

    job.finished.connect(_release_job)

    def on_ok(page_class):
        b["importing"] = False
        b["page_class"] = page_class
        if tool_name in _IMPORT_ONLY_PRELOAD:
            import threading

            def warm():
                try:
                    from modules.Media.mediaDl.channel_watcher import get_youtube_dl

                    get_youtube_dl()
                except Exception:
                    pass

            threading.Thread(target=warm, daemon=True, name="MediaDlWarm").start()
            print(f"[module_preload] {tool_name} import ready (UI builds on open)")
            return
        QTimer.singleShot(0, lambda: _build_shell_on_gui(page_manager, tool, page_class))

    def on_fail(err: str):
        b["importing"] = False
        b["error"] = err
        print(f"[module_preload] {tool_name} import failed: {err}")

    job.finished_ok.connect(on_ok)
    job.failed.connect(on_fail)
    job.start()


def schedule_music_preload(page_manager) -> None:
    schedule_module_preload(page_manager, MEDIA_TOOL_NAME)


def schedule_mediadl_preload(page_manager) -> None:
    schedule_module_preload(page_manager, MEDIA_DL_TOOL_NAME)


def schedule_default_preloads(page_manager) -> None:
    """Stagger preloads so startup stays responsive."""
    QTimer.singleShot(400, lambda: schedule_module_preload(page_manager, MEDIA_TOOL_NAME))
    QTimer.singleShot(1100, lambda: schedule_module_preload(page_manager, MEDIA_DL_TOOL_NAME))


def _build_shell_on_gui(page_manager, tool: dict, page_class) -> None:
    tool_name = tool.get("name") or ""
    if tool_name not in _PRELOAD_TOOL_NAMES:
        return
    b = _bucket(tool_name)
    if page_manager.pages.get(tool_name) is not None:
        return
    if b.get("page_widget") is not None:
        return
    if b.get("building"):
        return
    b["building"] = True
    try:
        from core.qt.module_shell import open_qt_module

        module_id = tool.get("_module_id") or tool_name
        page = open_qt_module(page_manager, module_id, page_class)
        page_manager.pages[tool_name] = page
        b["page_widget"] = page
        inner = getattr(page, "_inner", None)
        if inner is not None and hasattr(inner, "warm_up"):
            inner.warm_up()
        elif inner is not None and hasattr(inner, "_ensure_engine"):
            inner._ensure_engine()
        print(f"[module_preload] {tool_name} ready in background")
    except Exception as exc:
        b["error"] = str(exc)
        print(f"[module_preload] {tool_name} build failed: {exc}")
    finally:
        b["building"] = False


def finish_pending_open(page_manager, tool_name: str, gen: int, present_cb) -> bool:
    """
    If warm finished while the loading screen was up, present immediately.
    present_cb(name, page) should match PageBridge._present_qt_tool wiring.
    """
    if gen != getattr(page_manager, "_tool_load_gen", gen):
        return False
    if tool_name not in _PRELOAD_TOOL_NAMES:
        return False
    page = page_manager.pages.get(tool_name) or _bucket(tool_name).get("page_widget")
    if page is None:
        return False
    page_manager.pages[tool_name] = page
    present_cb(tool_name, page)
    return True
