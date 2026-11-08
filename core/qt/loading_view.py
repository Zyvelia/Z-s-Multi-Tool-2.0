"""Full-page loading state while a ZMod is imported and constructed."""

from __future__ import annotations

import math
import re

from PySide6.QtCore import QThread, Signal, Qt, QTimer, QRectF
from PySide6.QtGui import QColor, QFont, QPainter, QPen, QPixmap
from PySide6.QtWidgets import QFrame, QLabel, QProgressBar, QVBoxLayout, QWidget

from core import paths

_MODULE_HINTS: dict[str, str] = {
    "media player": "Library and playback engine may take a moment the first time.",
    "music": "Library and playback engine may take a moment the first time.",
    "media downloader": "Loading yt-dlp, download queue, and watched channels…",
    "downloader": "Loading yt-dlp, download queue, and watched channels…",
    "save editor": "Loading decode pipelines and game profiles…",
    "ai": "Starting agent tools and model hooks…",
    "vault": "Unlocking secure storage…",
    "marketplace": "Syncing module catalog…",
}


class _ResolvePageJob(QThread):
    finished_ok = Signal(object)
    failed = Signal(str)

    def __init__(self, spec):
        super().__init__()
        self.setObjectName("ResolveQtPage")
        self._spec = spec

    def run(self):
        try:
            from core.plugin_manager import resolve_qt_page

            self.finished_ok.emit(resolve_qt_page(self._spec))
        except Exception as exc:
            self.failed.emit(str(exc))


class _LoadingSpinner(QWidget):
    """Accent ring spinner — theme colors from palette."""

    def __init__(self, parent=None):
        super().__init__(parent)
        self.setFixedSize(72, 72)
        self._angle = 0.0
        self._pulse = 0.0
        self._spin_step = 4.2
        self._pulse_step = 0.07
        self._timer = QTimer(self)
        self._timer.setInterval(16)
        self._timer.timeout.connect(self._tick)

    def start(self):
        if not self._timer.isActive():
            self._timer.start()

    def stop(self):
        self._timer.stop()

    def set_motion(self, enabled: bool, duration_ms: int):
        duration_ms = max(80, min(800, int(duration_ms or 300)))
        scale = 300.0 / duration_ms
        self._spin_step = 4.2 * scale
        self._pulse_step = 0.07 * scale
        self._timer.setInterval(max(8, int(16 / scale)))
        self._motion_enabled = enabled

    def _tick(self):
        if not getattr(self, "_motion_enabled", True):
            return
        self._angle = (self._angle + self._spin_step) % 360.0
        self._pulse = (self._pulse + self._pulse_step) % (2 * math.pi)
        self.update()

    def paintEvent(self, _event):
        painter = QPainter(self)
        painter.setRenderHint(QPainter.RenderHint.Antialiasing)
        w, h = self.width(), self.height()
        cx, cy = w / 2, h / 2
        radius = min(w, h) * 0.36

        accent = self.palette().highlight().color()
        muted = self.palette().mid().color()
        track = QColor(muted)
        track.setAlpha(55)
        glow = QColor(accent)
        glow.setAlpha(int(40 + 35 * (0.5 + 0.5 * math.sin(self._pulse))))

        painter.setPen(Qt.PenStyle.NoPen)
        painter.setBrush(glow)
        painter.drawEllipse(QRectF(cx - radius - 6, cy - radius - 6, (radius + 6) * 2, (radius + 6) * 2))

        pen_track = QPen(track, 4.0)
        pen_track.setCapStyle(Qt.PenCapStyle.RoundCap)
        painter.setPen(pen_track)
        painter.setBrush(Qt.BrushStyle.NoBrush)
        painter.drawEllipse(QRectF(cx - radius, cy - radius, radius * 2, radius * 2))

        pen_arc = QPen(accent, 4.0)
        pen_arc.setCapStyle(Qt.PenCapStyle.RoundCap)
        painter.setPen(pen_arc)
        span = 100
        painter.drawArc(
            QRectF(cx - radius, cy - radius, radius * 2, radius * 2),
            int(-self._angle * 16),
            span * 16,
        )
        painter.end()


class ZModLoadingView(QWidget):
    def __init__(self, parent=None):
        super().__init__(parent)
        self.setObjectName("ZModLoadingRoot")
        outer = QVBoxLayout(self)
        outer.setContentsMargins(24, 24, 24, 24)
        outer.addStretch(1)

        card = QFrame()
        card.setObjectName("LoadingCard")
        card.setMaximumWidth(420)
        card_lay = QVBoxLayout(card)
        card_lay.setContentsMargins(28, 32, 28, 28)
        card_lay.setSpacing(14)

        self._icon = QLabel()
        self._icon.setAlignment(Qt.AlignmentFlag.AlignCenter)
        self._icon.setFixedHeight(56)
        self._load_app_icon()
        card_lay.addWidget(self._icon)

        self._spinner = _LoadingSpinner()
        self._spinner.set_motion(True, 300)
        spin_row = QVBoxLayout()
        spin_row.addWidget(self._spinner, 0, Qt.AlignmentFlag.AlignHCenter)
        card_lay.addLayout(spin_row)

        self._title = QLabel("Loading module…")
        self._title.setObjectName("LoadingTitle")
        self._title.setAlignment(Qt.AlignmentFlag.AlignCenter)
        self._title.setWordWrap(True)
        card_lay.addWidget(self._title)

        self._hint = QLabel("Hang tight — we're getting things ready.")
        self._hint.setObjectName("Muted")
        self._hint.setAlignment(Qt.AlignmentFlag.AlignCenter)
        self._hint.setWordWrap(True)
        card_lay.addWidget(self._hint)

        self._bar = QProgressBar()
        self._bar.setObjectName("LoadingBar")
        self._bar.setRange(0, 0)
        self._bar.setFixedHeight(5)
        self._bar.setTextVisible(False)
        card_lay.addWidget(self._bar)

        self._dots = QLabel("")
        self._dots.setObjectName("Muted")
        self._dots.setAlignment(Qt.AlignmentFlag.AlignCenter)
        card_lay.addWidget(self._dots)

        card_row = QVBoxLayout()
        card_row.addWidget(card, 0, Qt.AlignmentFlag.AlignHCenter)
        outer.addLayout(card_row)
        outer.addStretch(2)

        self._dot_phase = 0
        self._dot_timer = QTimer(self)
        self._dot_timer.setInterval(420)
        self._dot_timer.timeout.connect(self._animate_dots)
        self._dots_enabled = True

    def apply_motion_profile(self, appearance: dict | None):
        appearance = appearance or {}
        enabled = bool(appearance.get("animations_enabled", True))
        ms = int(appearance.get("animation_ms") or 300)
        self._dots_enabled = enabled
        self._dot_timer.setInterval(max(80, min(800, ms)))
        self._spinner.set_motion(enabled, ms)

    def _load_app_icon(self):
        try:
            pix = QPixmap(str(paths.resource_path("assets", "icon.ico")))
            if not pix.isNull():
                self._icon.setPixmap(pix.scaled(48, 48, Qt.AspectRatioMode.KeepAspectRatio, Qt.TransformationMode.SmoothTransformation))
                return
        except Exception:
            pass
        self._icon.setText("Z")
        f = QFont()
        f.setPointSize(28)
        f.setWeight(QFont.Weight.Bold)
        self._icon.setFont(f)
        self._icon.setObjectName("AccentTitle")

    def showEvent(self, event):
        super().showEvent(event)
        self._spinner.start()
        self._dot_timer.start()
        self._animate_dots()

    def hideEvent(self, event):
        self._spinner.stop()
        self._dot_timer.stop()
        super().hideEvent(event)

    def _animate_dots(self):
        if not self._dots_enabled:
            self._dots.setText("")
            return
        self._dot_phase = (self._dot_phase + 1) % 4
        self._dots.setText("·" * self._dot_phase if self._dot_phase else "")

    @staticmethod
    def _hint_for_message(message: str) -> str:
        low = (message or "").lower()
        for key, hint in _MODULE_HINTS.items():
            if key in low:
                return hint
        if "opening" in low or "loading" in low:
            return "First launch can take a few seconds while Python loads the module."
        return "Hang tight — we're getting things ready."

    @staticmethod
    def _clean_title(message: str) -> str:
        text = (message or "Loading module…").strip()
        text = re.sub(r"\s*…\s*$", "", text)
        if not text.endswith("…"):
            text = f"{text}…"
        return text

    def set_message(self, message: str, hint: str | None = None):
        self._title.setText(self._clean_title(message))
        self._hint.setText(hint if hint is not None else self._hint_for_message(message))
