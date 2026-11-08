"""First-run welcome: marketplace URL vs local modules (dismiss with X or Got it)."""

from __future__ import annotations

from PySide6.QtCore import Qt
from PySide6.QtWidgets import (
    QDialog,
    QHBoxLayout,
    QLabel,
    QPushButton,
    QVBoxLayout,
)

# Raw GitHub index for friends / public installs (override in Settings anytime).
DEFAULT_MARKETPLACE_INDEX_URL = (
    "https://raw.githubusercontent.com/Zyvelia/zmt-marketplace/main/index.json"
)


class WelcomeMarketplaceDialog(QDialog):
    def __init__(self, settings, parent=None):
        super().__init__(parent)
        self.settings = settings
        self.setWindowTitle("Welcome to Z's Multi Tool")
        self.setMinimumWidth(480)
        self.setMaximumWidth(560)

        root = QVBoxLayout(self)
        root.setContentsMargins(20, 16, 20, 20)
        root.setSpacing(12)

        header = QHBoxLayout()
        title = QLabel("Quick start")
        title.setObjectName("AccentTitle")
        header.addWidget(title)
        header.addStretch(1)
        close_btn = QPushButton("✕")
        close_btn.setFixedSize(32, 32)
        close_btn.setToolTip("Close")
        close_btn.clicked.connect(self._dismiss)
        header.addWidget(close_btn)
        root.addLayout(header)

        body = QLabel(
            "Z's Multi Tool is a catalog of modules (media, games, files, and more). "
            "You open a card to run a tool; modules can update without reinstalling the app.\n\n"
            "<b>Module marketplace URL</b> (Settings → Module Marketplace):\n"
            "• <b>Leave empty</b> — use tools already on this PC (bundled with a dev build "
            "or installed from a .zmod file). Good for offline or your own builds.\n"
            "• <b>Set a URL</b> — point at a hosted <code>index.json</code> to browse, "
            "install, and update modules from the internet (for example a shared GitHub repo).\n\n"
            "You can change this anytime. API keys and vault data stay on your PC."
        )
        body.setWordWrap(True)
        body.setTextFormat(Qt.TextFormat.RichText)
        body.setObjectName("Muted")
        root.addWidget(body)

        row = QHBoxLayout()
        use_default = QPushButton("Use Zyvelia marketplace URL")
        use_default.clicked.connect(self._apply_default_url)
        row.addWidget(use_default)
        row.addStretch(1)
        settings_btn = QPushButton("Open Settings")
        settings_btn.clicked.connect(self._open_settings)
        row.addWidget(settings_btn)
        root.addLayout(row)

        done_row = QHBoxLayout()
        done_row.addStretch(1)
        got_it = QPushButton("Got it")
        got_it.setObjectName("Primary")
        got_it.clicked.connect(self._dismiss)
        done_row.addWidget(got_it)
        root.addLayout(done_row)

    def _dismiss(self):
        self.settings.set("welcome_marketplace_dismissed", True)
        self.accept()

    def _apply_default_url(self):
        self.settings.set("marketplace_url", DEFAULT_MARKETPLACE_INDEX_URL)
        self._dismiss()

    def _open_settings(self):
        self._dismiss()
        pm = getattr(self.parent(), "page_manager", None)
        if pm is not None:
            pm.show_page("settings")


def show_welcome_if_needed(settings, parent) -> None:
    if settings.get("welcome_marketplace_dismissed"):
        return
    dlg = WelcomeMarketplaceDialog(settings, parent)
    dlg.exec()

