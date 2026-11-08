"""Pick which NOW board panels are shown (installed modules only appear when available)."""

from __future__ import annotations

from PySide6.QtCore import Qt
from PySide6.QtWidgets import (
    QCheckBox,
    QDialog,
    QDialogButtonBox,
    QLabel,
    QVBoxLayout,
    QWidget,
)

from core.qt.now_view import NOW_PANELS, default_now_widgets


class NowBoardCustomizeDialog(QDialog):
    def __init__(self, settings, plugin_manager, parent=None):
        super().__init__(parent)
        self.settings = settings
        self.plugin_manager = plugin_manager
        self.setWindowTitle("Customize NOW board")
        self.setMinimumWidth(400)

        lay = QVBoxLayout(self)
        hint = QLabel(
            "Turn panels on or off. Panels for tools you have not installed stay hidden "
            "until that module is in your catalog."
        )
        hint.setWordWrap(True)
        hint.setObjectName("Muted")
        lay.addWidget(hint)

        enabled = set(settings.get("now_board_widgets") or default_now_widgets())
        self._boxes: dict[str, QCheckBox] = {}
        tool_names = {t.get("name") for t in plugin_manager.get_tools()}

        for panel_id, meta in NOW_PANELS.items():
            row = QWidget()
            row_lay = QVBoxLayout(row)
            row_lay.setContentsMargins(0, 4, 0, 4)
            box = QCheckBox(meta["label"])
            box.setChecked(panel_id in enabled)
            tool = meta.get("tool")
            if tool and tool not in tool_names:
                box.setEnabled(False)
                box.setToolTip(f"Install “{tool}” from the Marketplace to use this panel.")
            self._boxes[panel_id] = box
            row_lay.addWidget(box)
            lay.addWidget(row)

        buttons = QDialogButtonBox(
            QDialogButtonBox.StandardButton.Ok | QDialogButtonBox.StandardButton.Cancel
        )
        buttons.accepted.connect(self._save)
        buttons.rejected.connect(self.reject)
        lay.addWidget(buttons)

    def _save(self):
        picked = [pid for pid, box in self._boxes.items() if box.isChecked()]
        if not picked:
            picked = ["notices"]
        self.settings.set("now_board_widgets", picked)
        self.accept()

