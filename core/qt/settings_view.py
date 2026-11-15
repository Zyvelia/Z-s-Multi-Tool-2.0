from __future__ import annotations

import webbrowser

from PySide6.QtCore import Qt
from PySide6.QtGui import QPixmap
from PySide6.QtGui import QGuiApplication
from PySide6.QtWidgets import (
    QCheckBox,
    QComboBox,
    QFrame,
    QHBoxLayout,
    QLabel,
    QLineEdit,
    QMessageBox,
    QPushButton,
    QScrollArea,
    QVBoxLayout,
    QWidget,
)

from core import paths
from core import updater
from pages.catalog_theme import list_catalog_themes

DISCORD_URL = "https://discord.gg/vSX49HJMHS"
GITHUB_URL = "https://github.com/Zyvelia/Z-s-Multi-Tool-2.0/tree/main"


class SettingsView(QWidget):
    def __init__(self, settings, plugin_manager, page_manager, apply_theme_cb, parent=None):
        super().__init__(parent)
        self.setObjectName("SettingsRoot")
        self.settings = settings
        self.plugin_manager = plugin_manager
        self.page_manager = page_manager
        self._apply_theme_cb = apply_theme_cb
        self._tool_boxes = {}
        self._theme_cards = {}

        outer = QVBoxLayout(self)
        outer.setContentsMargins(0, 0, 0, 0)

        scroll = QScrollArea()
        scroll.setWidgetResizable(True)
        scroll.setHorizontalScrollBarPolicy(Qt.ScrollBarPolicy.ScrollBarAlwaysOff)
        body = QWidget()
        self._body = QVBoxLayout(body)
        self._body.setContentsMargins(20, 16, 20, 20)
        self._body.setSpacing(12)
        scroll.setWidget(body)
        outer.addWidget(scroll)

        self._build_header()
        self._build_system()
        self._build_catalog_themes()
        self._build_appearance_studio()
        self._build_updates()
        self._build_discord_presence()
        self._build_marketplace()
        self._build_tools()
        self._build_about()
        self._body.addStretch(1)

    def on_show(self):
        self._refresh_tools_list()
        self._rebuild_theme_cards()
        self._refresh_theme_selection(self.settings.get("catalog_theme") or "neon")

    def _panel(self):
        frame = QFrame()
        frame.setObjectName("Panel")
        lay = QVBoxLayout(frame)
        lay.setContentsMargins(16, 12, 16, 16)
        lay.setSpacing(8)
        return frame, lay

    def _title(self, layout, text):
        lab = QLabel(text)
        lab.setObjectName("CardTitle")
        layout.addWidget(lab)

    def _build_header(self):
        header, lay = self._panel()
        row = QHBoxLayout()
        title = QLabel("Settings")
        title.setObjectName("AccentTitle")
        row.addWidget(title)
        row.addStretch(1)
        back = QPushButton("Back")
        back.clicked.connect(lambda: self.page_manager.show_page("catalog"))
        row.addWidget(back)
        lay.addLayout(row)
        self._body.addWidget(header)

    def _build_system(self):
        frame, lay = self._panel()
        self._title(lay, "System")
        row = QHBoxLayout()
        save = QPushButton("Save Settings")
        save.setObjectName("Primary")
        save.clicked.connect(self.settings.save)
        reset = QPushButton("Reset Settings")
        reset.setObjectName("Danger")
        reset.clicked.connect(self._reset)
        copy_debug = QPushButton("Copy bug report bundle")
        copy_debug.clicked.connect(self._copy_debug_bundle)
        row.addWidget(save)
        row.addWidget(reset)
        row.addWidget(copy_debug)
        row.addStretch(1)
        lay.addLayout(row)
        self._debug_redact = QCheckBox("Redact paths, Steam/Epic IDs, and emails in the bundle")
        self._debug_redact.setChecked(bool(self.settings.get("debug_bundle_redact", True)))
        self._debug_redact.toggled.connect(
            lambda on: self.settings.set("debug_bundle_redact", bool(on))
        )
        lay.addWidget(self._debug_redact)
        dbg_hint = QLabel(
            "Copies app version, installed modules, recent activity, and the last crash "
            "to the clipboard. Vault passwords are never included."
        )
        dbg_hint.setObjectName("Muted")
        dbg_hint.setWordWrap(True)
        lay.addWidget(dbg_hint)
        self._body.addWidget(frame)

    def _copy_debug_bundle(self):
        from core.services.debug_bundle import build_text

        redact = bool(self.settings.get("debug_bundle_redact", True))
        text = build_text(redact=redact)
        QGuiApplication.clipboard().setText(text)
        note = "Redacted paths and account IDs." if redact else "Full paths included (turn on redaction for public posts)."
        QMessageBox.information(
            self,
            "Bug report bundle",
            f"Copied to clipboard. {note}",
        )

    def _build_catalog_themes(self):
        self._catalog_theme_frame, lay = self._panel()
        self._title(lay, "Home / Catalog")
        hint = QLabel("Choose a color theme for the tool grid. Changes apply immediately.")
        hint.setObjectName("Muted")
        hint.setWordWrap(True)
        lay.addWidget(hint)
        self._theme_row = QHBoxLayout()
        lay.addLayout(self._theme_row)
        self._body.addWidget(self._catalog_theme_frame)
        self._rebuild_theme_cards()

    def _rebuild_theme_cards(self):
        while self._theme_row.count():
            item = self._theme_row.takeAt(0)
            w = item.widget()
            if w is not None:
                w.deleteLater()
        self._theme_cards.clear()
        current = self.settings.get("catalog_theme") or "neon"
        for bundle in list_catalog_themes(self.settings):
            card = self._theme_card(bundle, bundle.id == current)
            self._theme_cards[bundle.id] = card
            self._theme_row.addWidget(card)
        self._theme_row.addStretch(1)

    def _build_appearance_studio(self):
        frame, lay = self._panel()
        self._title(lay, "Appearance studio")
        hint = QLabel(
            "Build app-wide colors, fonts, background gradients, and loading animation speed. "
            "Per-module looks are in each module’s gear menu → Appearance studio. "
            "Export JSON to share themes."
        )
        hint.setObjectName("Muted")
        hint.setWordWrap(True)
        lay.addWidget(hint)
        from core.qt.appearance_studio import AppearanceStudioPanel

        self._appearance_studio = AppearanceStudioPanel(
            self.settings,
            self._apply_theme_cb,
            self._rebuild_theme_cards,
            self,
        )
        lay.addWidget(self._appearance_studio)
        self._body.addWidget(frame)

    def _theme_card(self, bundle, selected):
        card = QFrame()
        card.setObjectName("ThemeCard")
        card.setProperty("selected", "true" if selected else "false")
        card.setFixedSize(210, 108)
        card.setCursor(Qt.CursorShape.PointingHandCursor)
        lay = QVBoxLayout(card)
        swatch = QHBoxLayout()
        for color in (bundle.t.BG, bundle.t.ACCENT, bundle.t.TEXT):
            box = QFrame()
            box.setFixedSize(30, 14)
            box.setStyleSheet(f"background:{color}; border-radius:4px;")
            swatch.addWidget(box)
        swatch.addStretch(1)
        lay.addLayout(swatch)
        name = QLabel(bundle.name)
        name.setObjectName("CardTitle")
        lay.addWidget(name)
        desc = QLabel(bundle.description)
        desc.setObjectName("Muted")
        desc.setWordWrap(True)
        lay.addWidget(desc)
        lay.addStretch(1)

        def on_click(_e=None, theme_id=bundle.id):
            self._select_theme(theme_id)

        card.mousePressEvent = lambda e, fn=on_click: fn()
        return card

    def _select_theme(self, theme_id):
        self.settings.set("catalog_theme", theme_id)
        self._refresh_theme_selection(theme_id)
        if self._apply_theme_cb:
            self._apply_theme_cb(theme_id)

    def _refresh_theme_selection(self, selected_id):
        for theme_id, card in self._theme_cards.items():
            card.setProperty("selected", "true" if theme_id == selected_id else "false")
            card.style().unpolish(card)
            card.style().polish(card)

    def _build_updates(self):
        frame, lay = self._panel()
        self._title(lay, "Updates")
        row = QHBoxLayout()
        self.auto_update = QCheckBox("Check for updates on launch")
        self.auto_update.setChecked(bool(self.settings.get("auto_update_check")))
        self.auto_update.toggled.connect(
            lambda on: self.settings.set("auto_update_check", bool(on))
        )
        check = QPushButton("Check for Updates Now")
        check.clicked.connect(self._check_updates)
        row.addWidget(self.auto_update)
        row.addWidget(check)
        row.addStretch(1)
        lay.addLayout(row)
        self._body.addWidget(frame)

    def _check_updates(self):
        update = updater.check_for_update()
        if update is None:
            if not updater.is_configured():
                QMessageBox.information(
                    self,
                    "Updates Not Configured",
                    "GITHUB_OWNER/GITHUB_REPO haven't been set in core/updater.py yet.",
                )
            else:
                QMessageBox.information(
                    self, "Up to Date", "You're already on the latest version.",
                )
            return
        box = QMessageBox(self)
        box.setWindowTitle("Update Available")
        box.setText(
            f"Version {update['version']} is available "
            f"(you have {updater.APP_VERSION}).\n\n"
            "Update now? The app will restart automatically."
        )
        box.setStandardButtons(
            QMessageBox.StandardButton.Yes | QMessageBox.StandardButton.No
        )
        if box.exec() == QMessageBox.StandardButton.Yes:
            updater.apply_update(update["url"])

    def _build_discord_presence(self):
        frame, lay = self._panel()
        self._title(lay, "Discord Rich Presence")
        hint = QLabel(
            "Control what friends see in Discord while Z's Multi Tool is running. "
            "Custom mode keeps your text until you change it; Auto follows the open tool/page."
        )
        hint.setObjectName("Muted")
        hint.setWordWrap(True)
        lay.addWidget(hint)

        self._discord_enabled = QCheckBox("Show Rich Presence in Discord")
        self._discord_enabled.setChecked(bool(self.settings.get("discord_rpc_enabled", True)))
        self._discord_enabled.toggled.connect(self._on_discord_enabled)
        lay.addWidget(self._discord_enabled)

        self._discord_mode = QComboBox()
        self._discord_mode.addItem("Auto (follow current page / media)", "auto")
        self._discord_mode.addItem("Custom (fixed text below)", "custom")
        self._discord_mode.addItem("Hidden (do not show)", "hidden")
        mode = str(self.settings.get("discord_rpc_mode") or "auto")
        idx = self._discord_mode.findData(mode)
        self._discord_mode.setCurrentIndex(idx if idx >= 0 else 0)
        self._discord_mode.currentIndexChanged.connect(self._on_discord_mode_changed)
        lay.addWidget(self._discord_mode)

        self._discord_details = QLineEdit()
        self._discord_details.setPlaceholderText("Details line (main title)")
        self._discord_details.setText(str(self.settings.get("discord_rpc_details") or "Z's Multi Tool"))
        self._discord_details.editingFinished.connect(self._save_discord_fields)
        lay.addWidget(self._discord_details)

        self._discord_state = QLineEdit()
        self._discord_state.setPlaceholderText("State line (subtitle)")
        self._discord_state.setText(str(self.settings.get("discord_rpc_state") or "In catalog"))
        self._discord_state.editingFinished.connect(self._save_discord_fields)
        lay.addWidget(self._discord_state)

        self._discord_buttons = QCheckBox("Show GitHub / Discord buttons on profile")
        self._discord_buttons.setChecked(bool(self.settings.get("discord_rpc_show_buttons", True)))
        self._discord_buttons.toggled.connect(self._on_discord_buttons)
        lay.addWidget(self._discord_buttons)

        apply_row = QHBoxLayout()
        apply_now = QPushButton("Apply to Discord now")
        apply_now.setObjectName("Primary")
        apply_now.clicked.connect(self._apply_discord_presence)
        apply_row.addWidget(apply_now)
        apply_row.addStretch(1)
        lay.addLayout(apply_row)
        self._sync_discord_field_enabled()
        self._body.addWidget(frame)

    def _sync_discord_field_enabled(self):
        custom = self._discord_mode.currentData() == "custom"
        on = self._discord_enabled.isChecked() and self._discord_mode.currentData() != "hidden"
        self._discord_details.setEnabled(custom and on)
        self._discord_state.setEnabled(custom and on)
        self._discord_buttons.setEnabled(on)

    def _on_discord_enabled(self, on: bool):
        self.settings.set("discord_rpc_enabled", bool(on))
        self._sync_discord_field_enabled()
        self._apply_discord_presence()

    def _on_discord_mode_changed(self):
        self.settings.set("discord_rpc_mode", self._discord_mode.currentData())
        self._sync_discord_field_enabled()
        self._apply_discord_presence()

    def _on_discord_buttons(self, on: bool):
        self.settings.set("discord_rpc_show_buttons", bool(on))
        self._apply_discord_presence()

    def _save_discord_fields(self):
        self.settings.set("discord_rpc_details", self._discord_details.text().strip())
        self.settings.set("discord_rpc_state", self._discord_state.text().strip())

    def _apply_discord_presence(self):
        self._save_discord_fields()
        discord = getattr(getattr(self.page_manager, "container", None), "discord_service", None)
        if discord is None:
            return
        discord.apply_settings_presence(None, None)

    def _build_marketplace(self):
        frame, lay = self._panel()
        self._title(lay, "Module Marketplace")
        hint = QLabel(
            "Leave the URL empty to use the local publisher store on this PC. "
            "Point it at an index.json later to pull community or hosted modules "
            "without updating Z's Multi Tool itself."
        )
        hint.setObjectName("Muted")
        hint.setWordWrap(True)
        lay.addWidget(hint)
        self.marketplace_url = QLineEdit()
        self.marketplace_url.setPlaceholderText("https://example.com/marketplace/index.json")
        self.marketplace_url.setText(str(self.settings.get("marketplace_url") or ""))
        self.marketplace_url.editingFinished.connect(self._save_marketplace_url)
        lay.addWidget(self.marketplace_url)

        host_hint = QLabel(
            "Publishing (developer): point at a local clone of zmt-marketplace. "
            "The catalog push writes index.json only; .zmod packages are uploaded as "
            "GitHub Release assets (never committed to git). Enable auto-push after "
            "Publish, or run scripts\\push_marketplace.bat. If a clone is stuck with "
            "oversized package commits, run scripts\\recover_marketplace_catalog.bat."
        )
        host_hint.setObjectName("Muted")
        host_hint.setWordWrap(True)
        lay.addWidget(host_hint)
        self.marketplace_git_dir = QLineEdit()
        self.marketplace_git_dir.setPlaceholderText(r"E:\path\to\zmt-marketplace")
        self.marketplace_git_dir.setText(str(self.settings.get("marketplace_git_dir") or ""))
        self.marketplace_git_dir.editingFinished.connect(self._save_marketplace_git_dir)
        lay.addWidget(self.marketplace_git_dir)
        self._marketplace_auto_push = QCheckBox(
            "Auto-push to GitHub after publishing a module build"
        )
        self._marketplace_auto_push.setChecked(bool(self.settings.get("marketplace_auto_push")))
        self._marketplace_auto_push.toggled.connect(
            lambda v: self.settings.set("marketplace_auto_push", bool(v))
        )
        lay.addWidget(self._marketplace_auto_push)
        self._lazy_load_plugins = QCheckBox(
            "Fast startup: load module code only when you open a tool (restart app)"
        )
        self._lazy_load_plugins.setChecked(bool(self.settings.get("lazy_load_plugins", True)))
        self._lazy_load_plugins.toggled.connect(
            lambda v: self.settings.set("lazy_load_plugins", bool(v))
        )
        lay.addWidget(self._lazy_load_plugins)
        welcome_again = QPushButton("Show welcome message again")
        welcome_again.clicked.connect(self._show_welcome_again)
        lay.addWidget(welcome_again, alignment=Qt.AlignmentFlag.AlignLeft)
        push_now = QPushButton("Push marketplace to GitHub now")
        push_now.clicked.connect(self._push_marketplace_now)
        lay.addWidget(push_now, alignment=Qt.AlignmentFlag.AlignLeft)

        open_market = QPushButton("Open Marketplace")
        open_market.setObjectName("Primary")
        open_market.clicked.connect(lambda: self.page_manager.show_page("marketplace"))
        lay.addWidget(open_market, alignment=Qt.AlignmentFlag.AlignLeft)
        self._body.addWidget(frame)

    def _show_welcome_again(self):
        from core.qt.onboarding_dialog import WelcomeMarketplaceDialog

        WelcomeMarketplaceDialog(self.settings, self).exec()

    def _save_marketplace_url(self):
        self.settings.set("marketplace_url", self.marketplace_url.text().strip())

    def _save_marketplace_git_dir(self):
        self.settings.set("marketplace_git_dir", self.marketplace_git_dir.text().strip())

    def _push_marketplace_now(self):
        from core.marketplace.hosting_sync import push_from_settings

        self._save_marketplace_git_dir()
        result = push_from_settings(self.settings)
        QMessageBox.information(
            self,
            "Marketplace upload",
            result.message,
        )

    def _build_tools(self):
        frame, lay = self._panel()
        self._title(lay, "Manage Tools")
        hint = QLabel(
            "Uncheck a tool to hide it from the home screen. "
            "Use x on a card to hide it quickly. Drag a card onto another to reorder."
        )
        hint.setObjectName("Muted")
        hint.setWordWrap(True)
        lay.addWidget(hint)
        reset = QPushButton("Reset Tool Order")
        reset.clicked.connect(self._reset_order)
        lay.addWidget(reset, alignment=Qt.AlignmentFlag.AlignLeft)
        self._tools_host = QWidget()
        self._tools_layout = QVBoxLayout(self._tools_host)
        self._tools_layout.setContentsMargins(8, 4, 8, 4)
        lay.addWidget(self._tools_host)
        self._refresh_tools_list()
        self._body.addWidget(frame)

    def _refresh_tools_list(self):
        while self._tools_layout.count():
            item = self._tools_layout.takeAt(0)
            w = item.widget()
            if w is not None:
                w.deleteLater()
        self._tool_boxes.clear()
        hidden = set(self.settings.get("hidden_tools") or [])
        tools = sorted(self.plugin_manager.get_tools(), key=lambda t: t.get("name", ""))
        if not tools:
            self._tools_layout.addWidget(QLabel("No tools loaded yet."))
            return
        for tool in tools:
            name = tool.get("name", "")
            box = QCheckBox(name)
            box.setChecked(name not in hidden)
            box.toggled.connect(lambda on, n=name: self._toggle_tool(n, on))
            self._tools_layout.addWidget(box)
            self._tool_boxes[name] = box

    def _toggle_tool(self, name, visible):
        hidden = set(self.settings.get("hidden_tools") or [])
        if visible:
            hidden.discard(name)
        else:
            hidden.add(name)
        self.settings.set("hidden_tools", list(hidden))
        catalog = self.page_manager.pages.get("catalog")
        if catalog is not None:
            catalog._build_pills()
            catalog.render()

    def _reset_order(self):
        self.settings.set("tool_order", [])
        catalog = self.page_manager.pages.get("catalog")
        if catalog is not None:
            catalog.render()

    def _reset(self):
        self.settings.reset()
        self.auto_update.setChecked(bool(self.settings.get("auto_update_check")))
        self.marketplace_url.setText(str(self.settings.get("marketplace_url") or ""))
        self.marketplace_git_dir.setText(str(self.settings.get("marketplace_git_dir") or ""))
        self._marketplace_auto_push.setChecked(bool(self.settings.get("marketplace_auto_push")))
        self._refresh_tools_list()
        self._refresh_theme_selection(self.settings.get("catalog_theme") or "neon")
        if self._apply_theme_cb:
            self._apply_theme_cb(self.settings.get("catalog_theme"))
        catalog = self.page_manager.pages.get("catalog")
        if catalog is not None:
            catalog._build_pills()
            catalog.render()

    def _build_about(self):
        frame, lay = self._panel()
        self._title(lay, "About")
        row = QHBoxLayout()
        icon = QLabel()
        try:
            pix = QPixmap(paths.resource_path("assets", "icon.ico"))
            if not pix.isNull():
                icon.setPixmap(pix.scaled(48, 48, Qt.AspectRatioMode.KeepAspectRatio,
                                          Qt.TransformationMode.SmoothTransformation))
                row.addWidget(icon)
        except Exception:
            pass
        col = QVBoxLayout()
        name = QLabel("Z's Multi Tool")
        name.setObjectName("CardTitle")
        col.addWidget(name)
        ver = QLabel(f"v{updater.APP_VERSION}  •  Built by Z")
        ver.setObjectName("Muted")
        col.addWidget(ver)
        row.addLayout(col)
        row.addStretch(1)
        lay.addLayout(row)
        links = QHBoxLayout()
        discord = QPushButton("Discord")
        discord.clicked.connect(lambda: webbrowser.open(DISCORD_URL))
        github = QPushButton("GitHub")
        github.clicked.connect(lambda: webbrowser.open(GITHUB_URL) if GITHUB_URL else None)
        if not GITHUB_URL:
            github.setEnabled(False)
        links.addWidget(discord)
        links.addWidget(github)
        links.addStretch(1)
        lay.addLayout(links)
        self._body.addWidget(frame)
