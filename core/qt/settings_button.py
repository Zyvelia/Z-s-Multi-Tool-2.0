"""Icon-only module settings control — avoids Unicode ⚙ font fallback glitches on Windows."""

from __future__ import annotations

import math

from PySide6.QtCore import Qt, QSize
from PySide6.QtGui import QColor, QIcon, QPainter, QPainterPath, QPixmap
from PySide6.QtWidgets import QPushButton, QSizePolicy


def _qcolor(color) -> QColor:
    if isinstance(color, QColor):
        return color
    return QColor(str(color))


def settings_gear_icon(color="#d0d0d8", pixel_size: int = 20) -> QIcon:
    """Simple cog drawn with QPainter (crisp at any DPI)."""
    c = _qcolor(color)
    side = max(16, int(pixel_size))
    pm = QPixmap(side, side)
    pm.fill(Qt.GlobalColor.transparent)
    painter = QPainter(pm)
    painter.setRenderHint(QPainter.RenderHint.Antialiasing, True)

    cx = cy = side / 2.0
    outer = side * 0.42
    inner = outer * 0.72
    hole = outer * 0.30
    teeth = 8

    path = QPainterPath()
    for i in range(teeth * 2):
        angle = (math.pi * 2 * i) / (teeth * 2) - math.pi / 2
        radius = outer if i % 2 == 0 else inner
        x = cx + radius * math.cos(angle)
        y = cy + radius * math.sin(angle)
        if i == 0:
            path.moveTo(x, y)
        else:
            path.lineTo(x, y)
    path.closeSubpath()

    painter.setPen(Qt.PenStyle.NoPen)
    painter.setBrush(c)
    painter.drawPath(path)
    painter.setCompositionMode(QPainter.CompositionMode.CompositionMode_Clear)
    painter.drawEllipse(int(cx - hole), int(cy - hole), int(hole * 2), int(hole * 2))
    painter.end()

    icon = QIcon(pm)
    icon.addPixmap(pm, QIcon.Mode.Normal, QIcon.State.Off)
    return icon


def make_settings_button(
    parent=None,
    *,
    tooltip: str = "Module settings",
    icon_color: str | QColor = "#d0d0d8",
    size: int = 36,
    icon_px: int = 18,
) -> QPushButton:
    btn = QPushButton(parent)
    btn.setObjectName("GearBtn")
    btn.setToolTip(tooltip)
    btn.setCursor(Qt.CursorShape.PointingHandCursor)
    btn.setFlat(False)
    btn.setText("")
    btn.setIcon(settings_gear_icon(icon_color, icon_px))
    btn.setIconSize(QSize(icon_px, icon_px))
    btn.setFixedSize(size, size)
    btn.setSizePolicy(QSizePolicy.Policy.Fixed, QSizePolicy.Policy.Fixed)
    btn.setFocusPolicy(Qt.FocusPolicy.NoFocus)
    return btn


def update_settings_button_icon(btn: QPushButton, color: str | QColor, icon_px: int = 18) -> None:
    btn.setIcon(settings_gear_icon(color, icon_px))
    btn.setIconSize(QSize(icon_px, icon_px))
