"""Shared UI for ZMod Python dependency install / status."""

from __future__ import annotations

from PySide6.QtCore import QThread, Signal
from PySide6.QtWidgets import QFrame, QHBoxLayout, QLabel, QMessageBox, QPushButton

from core.marketplace.deps_runtime import (
    declared_dependency_labels,
    dependency_status,
    ensure_tool_dependencies,
    has_python_dependencies,
)

# Keep running install threads alive until QThread.finished — otherwise Python
# GC can destroy the QObject while run() is still executing (crash:
# "QThread: Destroyed while thread is still running").
_ACTIVE_INSTALL_JOBS: list["_Job"] = []


class _Job(QThread):
    finished_ok = Signal(object)
    failed = Signal(str)

    def __init__(self, fn):
        super().__init__()
        self.setObjectName("ModuleDepInstall")
        self._fn = fn

    def run(self):
        try:
            self.finished_ok.emit(self._fn())
        except Exception as exc:
            self.failed.emit(str(exc))


def _track_job(job: _Job) -> None:
    if job not in _ACTIVE_INSTALL_JOBS:
        _ACTIVE_INSTALL_JOBS.append(job)

    def _release():
        try:
            _ACTIVE_INSTALL_JOBS.remove(job)
        except ValueError:
            pass
        job.deleteLater()

    job.finished.connect(_release)


def run_install_dependencies(
    pip_meta: dict,
    *,
    parent=None,
    on_ok=None,
    module_name: str = "",
    silent_success: bool = False,
):
    title = module_name or "Module dependencies"

    job = _Job(lambda: ensure_tool_dependencies(pip_meta))
    _track_job(job)

    def ok(_result):
        ready, detail = dependency_status(pip_meta)
        if not ready:
            QMessageBox.warning(parent, title, detail or "Install finished but checks still failed.")
        elif not silent_success:
            QMessageBox.information(parent, title, detail or "Dependencies installed.")
        if on_ok:
            on_ok()

    job.finished_ok.connect(ok)
    job.failed.connect(lambda err: QMessageBox.warning(parent, title, err))
    job.start()
    return job


class ModuleDepsBanner(QFrame):
    """Shown at top of a module when optional Python deps are missing."""

    def __init__(self, parent, pip_meta: dict, *, module_name: str = "", on_changed=None):
        super().__init__(parent)
        self._meta = dict(pip_meta or {})
        self._module_name = module_name
        self._on_changed = on_changed
        self.setObjectName("Panel")
        lay = QHBoxLayout(self)
        lay.setContentsMargins(12, 8, 12, 8)
        self._text = QLabel()
        self._text.setWordWrap(True)
        lay.addWidget(self._text, 1)
        self._btn = QPushButton("Install dependencies")
        self._btn.setObjectName("Primary")
        self._btn.clicked.connect(self._install)
        lay.addWidget(self._btn)
        self._refresh_gen = 0
        self.refresh()

    def refresh(self):
        if not has_python_dependencies(self._meta):
            self.hide()
            return
        self._refresh_gen += 1
        gen = self._refresh_gen
        self._btn.setEnabled(False)
        self._text.setText("Checking Python dependencies…")
        self.show()

        job = _Job(lambda: dependency_status(self._meta))
        _track_job(job)

        def apply(status):
            if gen != self._refresh_gen:
                return
            self._btn.setEnabled(True)
            ready, detail = status
            if ready:
                self.hide()
                return
            labels = declared_dependency_labels(self._meta)
            hint = detail or ("Needs: " + ", ".join(labels))
            self._text.setText(
                "This module needs extra Python packages (shared Marketplace folder — "
                "won't replace your main app libraries). " + hint
            )
            self.show()

        def on_fail(err: str):
            if gen != self._refresh_gen:
                return
            self._btn.setEnabled(True)
            self._text.setText(f"Could not check dependencies: {err}")

        job.finished_ok.connect(apply)
        job.failed.connect(on_fail)
        job.start()

    def _install(self):
        run_install_dependencies(
            self._meta,
            parent=self.window(),
            module_name=self._module_name,
            on_ok=lambda: (self.refresh(), self._on_changed and self._on_changed()),
        )
