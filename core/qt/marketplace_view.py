from __future__ import annotations

from PySide6.QtCore import Qt, QThread, QTimer, Signal
from PySide6.QtWidgets import (
    QCheckBox,
    QDialog,
    QDialogButtonBox,
    QFileDialog,
    QFrame,
    QHBoxLayout,
    QLabel,
    QLineEdit,
    QListWidget,
    QListWidgetItem,
    QMessageBox,
    QPlainTextEdit,
    QPushButton,
    QScrollArea,
    QVBoxLayout,
    QWidget,
)

from core.marketplace.client import MarketplaceClient
from core.marketplace.reload_app import apply_to_app


class _Job(QThread):
    finished_ok = Signal(object)
    failed = Signal(str)

    def __init__(self, fn):
        super().__init__()
        self.setObjectName("MarketplaceJob")
        self._fn = fn

    def run(self):
        try:
            self.finished_ok.emit(self._fn())
        except Exception as exc:
            self.failed.emit(str(exc))


_KEY_DELETE_ZMOD = "marketplace_uninstall_delete_zmod"
_KEY_PRUNE_DEPS = "marketplace_uninstall_prune_deps"
_KEY_REMEMBER = "marketplace_uninstall_remember"
_KEY_AUTO_DEPS = "marketplace_auto_install_deps"
_KEY_INCREMENT_BUILD = "marketplace_publish_increment_build"


def _default_uninstall_options(settings) -> tuple[bool, bool, bool]:
    remember = True
    if settings is not None:
        raw = settings.get(_KEY_REMEMBER)
        if raw is not None:
            remember = bool(raw)
    if not remember or settings is None:
        return False, False, remember
    return (
        bool(settings.get(_KEY_DELETE_ZMOD)),
        bool(settings.get(_KEY_PRUNE_DEPS)),
        remember,
    )


class _UninstallOptions(QWidget):
    def __init__(self, settings, parent=None):
        super().__init__(parent)
        delete_default, prune_default, remember_default = _default_uninstall_options(settings)
        lay = QVBoxLayout(self)
        lay.setContentsMargins(0, 0, 0, 0)
        self.delete_packages = QCheckBox("Also delete saved .zmod package files from this PC")
        self.delete_packages.setObjectName("Muted")
        self.delete_packages.setChecked(delete_default)
        lay.addWidget(self.delete_packages)
        self.prune_dependencies = QCheckBox(
            "Also remove Python dependencies used only by this module"
        )
        self.prune_dependencies.setObjectName("Muted")
        self.prune_dependencies.setChecked(prune_default)
        lay.addWidget(self.prune_dependencies)
        self.remember = QCheckBox("Remember these uninstall options")
        self.remember.setObjectName("Muted")
        self.remember.setChecked(remember_default)
        lay.addWidget(self.remember)

    def save_to(self, settings) -> None:
        if settings is None:
            return
        remember = self.remember.isChecked()
        settings.set(_KEY_REMEMBER, remember)
        if remember:
            settings.set(_KEY_DELETE_ZMOD, self.delete_packages.isChecked())
            settings.set(_KEY_PRUNE_DEPS, self.prune_dependencies.isChecked())

    def delete_zmod(self) -> bool:
        return self.delete_packages.isChecked()

    def prune_deps(self) -> bool:
        return self.prune_dependencies.isChecked()


class _UninstallDialog(QDialog):
    def __init__(self, row: dict, bundled_copy: bool, settings=None, parent=None):
        super().__init__(parent)
        self.setWindowTitle("Uninstall module")
        lay = QVBoxLayout(self)
        if bundled_copy:
            text = (
                f"Remove the marketplace copy of {row['name']}? "
                "The version included with Z's Multi Tool will stay available."
            )
        else:
            text = f"Uninstall {row['name']}? It will disappear from the catalog."
        body = QLabel(text)
        body.setWordWrap(True)
        lay.addWidget(body)
        self.options = _UninstallOptions(settings, self)
        lay.addWidget(self.options)
        buttons = QDialogButtonBox(
            QDialogButtonBox.StandardButton.Yes | QDialogButtonBox.StandardButton.No
        )
        buttons.accepted.connect(self.accept)
        buttons.rejected.connect(self.reject)
        lay.addWidget(buttons)


class _UninstallPickerDialog(QDialog):
    """Pick several marketplace overlays to remove at once."""

    def __init__(self, rows: list[dict], settings=None, parent=None):
        super().__init__(parent)
        self.setWindowTitle("Uninstall modules")
        self.setMinimumWidth(440)
        self._rows = rows
        lay = QVBoxLayout(self)
        hint = QLabel("Select marketplace modules to uninstall:")
        hint.setObjectName("Muted")
        hint.setWordWrap(True)
        lay.addWidget(hint)
        self.list = QListWidget()
        for row in rows:
            item = QListWidgetItem(f"{row.get('icon') or ''}  {row.get('name')}".strip())
            item.setData(Qt.ItemDataRole.UserRole, row)
            item.setFlags(item.flags() | Qt.ItemFlag.ItemIsUserCheckable)
            item.setCheckState(Qt.CheckState.Checked)
            self.list.addItem(item)
        lay.addWidget(self.list, 1)
        row_btns = QHBoxLayout()
        all_btn = QPushButton("Select all")
        all_btn.clicked.connect(lambda: self._set_all(True))
        none_btn = QPushButton("Select none")
        none_btn.clicked.connect(lambda: self._set_all(False))
        row_btns.addWidget(all_btn)
        row_btns.addWidget(none_btn)
        row_btns.addStretch(1)
        lay.addLayout(row_btns)
        self.options = _UninstallOptions(settings, self)
        lay.addWidget(self.options)
        buttons = QDialogButtonBox(
            QDialogButtonBox.StandardButton.Ok | QDialogButtonBox.StandardButton.Cancel
        )
        buttons.accepted.connect(self.accept)
        buttons.rejected.connect(self.reject)
        lay.addWidget(buttons)

    def _set_all(self, on: bool):
        state = Qt.CheckState.Checked if on else Qt.CheckState.Unchecked
        for i in range(self.list.count()):
            self.list.item(i).setCheckState(state)

    def selected_rows(self) -> list[dict]:
        out = []
        for i in range(self.list.count()):
            item = self.list.item(i)
            if item.checkState() == Qt.CheckState.Checked:
                out.append(item.data(Qt.ItemDataRole.UserRole))
        return out


def _format_publish_result_lines(ok: list, failed: list) -> list[str]:
    lines: list[str] = []
    for row, pub_result in ok:
        manifest = (pub_result or {}).get("manifest") or {}
        lines.append(f"✓ {row['name']} is now {manifest.get('label') or 'a new build'}.")
    if not failed:
        return lines
    by_err: dict[str, list[str]] = {}
    for row, err in failed:
        by_err.setdefault(str(err).strip(), []).append(row["name"])
    for err, names in by_err.items():
        if len(names) == 1:
            lines.append(f"✗ {names[0]}: {err}")
        else:
            lines.append(f"✗ {len(names)} modules failed:")
            lines.append(f"   {err}")
            preview = ", ".join(names[:8])
            if len(names) > 8:
                preview += f", … (+{len(names) - 8} more)"
            lines.append(f"   {preview}")
    return lines


class _PublishResultsDialog(QDialog):
    """Scrollable publish summary (avoids a full-screen QMessageBox)."""

    def __init__(
        self,
        lines: list[str],
        parent=None,
        *,
        ok_count: int = 0,
        fail_count: int = 0,
    ):
        super().__init__(parent)
        self.setWindowTitle("Publish results")
        self.setMinimumWidth(520)
        self.setMaximumHeight(520)

        lay = QVBoxLayout(self)
        summary = QLabel()
        if ok_count and fail_count:
            summary.setText(
                f"Published {ok_count} module(s). {fail_count} failed — see details below."
            )
        elif fail_count:
            summary.setText(f"No modules published ({fail_count} failed).")
        else:
            summary.setText(f"Published {ok_count} module(s).")
        summary.setWordWrap(True)
        lay.addWidget(summary)

        body = QPlainTextEdit()
        body.setReadOnly(True)
        body.setPlainText("\n".join(lines) if lines else "Nothing was published.")
        body.setMinimumHeight(200)
        body.setMaximumHeight(360)
        lay.addWidget(body, 1)

        buttons = QDialogButtonBox(QDialogButtonBox.StandardButton.Ok)
        buttons.accepted.connect(self.accept)
        lay.addWidget(buttons)


class _PublishPickerDialog(QDialog):
    """Lets the dev check off one, several, or all publishable modules."""

    def __init__(self, rows: list[dict], parent=None):
        super().__init__(parent)
        self.setWindowTitle("Publish modules")
        self.setMinimumWidth(420)
        self._rows = rows

        lay = QVBoxLayout(self)
        hint = QLabel("Pick the modules to publish the next build for:")
        hint.setObjectName("Muted")
        hint.setWordWrap(True)
        lay.addWidget(hint)

        top_row = QHBoxLayout()
        select_all = QPushButton("Select all")
        select_all.clicked.connect(lambda: self._set_all(True))
        select_none = QPushButton("Select none")
        select_none.clicked.connect(lambda: self._set_all(False))
        top_row.addWidget(select_all)
        top_row.addWidget(select_none)
        top_row.addStretch(1)
        lay.addLayout(top_row)

        self.list = QListWidget()
        for row in rows:
            label = f"{row.get('icon') or ''}  {row.get('name')}  ·  {row.get('latest_label')}".strip()
            item = QListWidgetItem(label)
            item.setFlags(item.flags() | Qt.ItemFlag.ItemIsUserCheckable)
            item.setCheckState(Qt.CheckState.Unchecked)
            item.setData(Qt.ItemDataRole.UserRole, row)
            self.list.addItem(item)
        lay.addWidget(self.list, 1)

        buttons = QDialogButtonBox()
        self.publish_btn = buttons.addButton("Publish selected", QDialogButtonBox.ButtonRole.AcceptRole)
        self.publish_btn.setObjectName("Primary")
        cancel_btn = buttons.addButton("Cancel", QDialogButtonBox.ButtonRole.RejectRole)
        buttons.accepted.connect(self.accept)
        buttons.rejected.connect(self.reject)
        lay.addWidget(buttons)

    def _set_all(self, checked: bool):
        state = Qt.CheckState.Checked if checked else Qt.CheckState.Unchecked
        for i in range(self.list.count()):
            self.list.item(i).setCheckState(state)

    def selected_rows(self) -> list[dict]:
        out = []
        for i in range(self.list.count()):
            item = self.list.item(i)
            if item.checkState() == Qt.CheckState.Checked:
                out.append(item.data(Qt.ItemDataRole.UserRole))
        return out


class MarketplaceView(QWidget):
    def __init__(self, settings, plugin_manager, page_manager, parent=None):
        super().__init__(parent)
        self.setObjectName("MarketplaceRoot")
        self.settings = settings
        self.plugin_manager = plugin_manager
        self.page_manager = page_manager
        self.client = MarketplaceClient(settings)
        self._filter = "all"
        self._query = ""
        self._rows = []
        self._job = None
        self._busy = False
        self._publish_busy = False
        self._publish_batch = None
        self._refresh_pending = False
        self._deps_queue: list[dict] = []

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
        self._build_toolbar()
        self._cards_host = QWidget()
        self._cards = QVBoxLayout(self._cards_host)
        self._cards.setContentsMargins(0, 0, 0, 0)
        self._cards.setSpacing(10)
        self._body.addWidget(self._cards_host)
        self._body.addStretch(1)

    def on_show(self):
        if not self._busy:
            self.refresh()

    def _panel(self):
        frame = QFrame()
        frame.setObjectName("Panel")
        lay = QVBoxLayout(frame)
        lay.setContentsMargins(16, 12, 16, 16)
        lay.setSpacing(8)
        return frame, lay

    def _build_header(self):
        header, lay = self._panel()
        row = QHBoxLayout()
        title = QLabel("Marketplace")
        title.setObjectName("AccentTitle")
        row.addWidget(title)
        row.addStretch(1)
        back = QPushButton("Back")
        back.clicked.connect(lambda: self.page_manager.show_page("catalog"))
        row.addWidget(back)
        lay.addLayout(row)
        hint = QLabel(
            "Install and update tools without a new Z's Multi Tool release. "
            "Some modules list optional Python packages — use Install dependencies on the card "
            "(saved under Marketplace dependencies, separate from the main app). "
            "Publish assigns the next build number automatically."
        )
        hint.setObjectName("Muted")
        hint.setWordWrap(True)
        lay.addWidget(hint)
        self._status = QLabel("")
        self._status.setObjectName("Muted")
        self._status.setWordWrap(True)
        lay.addWidget(self._status)
        self._body.addWidget(header)

    def _build_toolbar(self):
        bar, lay = self._panel()
        search_row = QHBoxLayout()
        self.search = QLineEdit()
        self.search.setPlaceholderText("Search modules…")
        self.search.textChanged.connect(self._on_search)
        search_row.addWidget(self.search, 1)
        refresh = QPushButton("Refresh")
        refresh.clicked.connect(self.refresh)
        update_all = QPushButton("Update all")
        update_all.setObjectName("Primary")
        update_all.clicked.connect(self._update_all)
        search_row.addWidget(refresh)
        search_row.addWidget(update_all)
        self._uninstall_btn = QPushButton("Uninstall…")
        self._uninstall_btn.clicked.connect(self._open_uninstall_picker)
        search_row.addWidget(self._uninstall_btn)

        from core.marketplace.dev_loader import has_developer_publisher

        self._publish_btn = QPushButton("Publish")
        self._publish_btn.setObjectName("Primary")
        self._publish_btn.clicked.connect(self._open_publish_picker)
        self._publish_btn.setVisible(has_developer_publisher())
        search_row.addWidget(self._publish_btn)
        import_btn = QPushButton("Import .zmod…")
        import_btn.clicked.connect(self._import_zmod)
        search_row.addWidget(import_btn)
        lay.addLayout(search_row)

        pills = QHBoxLayout()
        self._pills = {}
        for key, label in (
            ("all", "All"),
            ("installed", "Installed"),
            ("updates", "Updates"),
            ("new", "New"),
            ("publish", "Publish"),
            ("setup", "Needs setup"),
        ):
            btn = QPushButton(label)
            btn.setCheckable(True)
            btn.setChecked(key == "all")
            btn.clicked.connect(lambda _=False, k=key: self._set_filter(k))
            pills.addWidget(btn)
            self._pills[key] = btn
        pills.addStretch(1)
        lay.addLayout(pills)

        self._auto_deps = QCheckBox("Auto-install Python dependencies after Install / Update")
        auto_default = True
        if self.settings is not None:
            auto_default = bool(self.settings.get(_KEY_AUTO_DEPS, True))
        self._auto_deps.setChecked(auto_default)
        self._auto_deps.setObjectName("Muted")
        self._auto_deps.toggled.connect(self._save_auto_deps_pref)
        lay.addWidget(self._auto_deps)

        self._increment_build = QCheckBox("Increment build number when publishing")
        inc_default = True
        if self.settings is not None:
            inc_default = bool(self.settings.get(_KEY_INCREMENT_BUILD, True))
        self._increment_build.setChecked(inc_default)
        self._increment_build.setObjectName("Muted")
        self._increment_build.setToolTip(
            "Off: overwrite the current build (same build-N.zmod) — handy for testing. "
            "On: each publish bumps Build 1, 2, 3… for release tracking."
        )
        self._increment_build.toggled.connect(self._save_increment_build_pref)
        self._increment_build.setVisible(has_developer_publisher())
        lay.addWidget(self._increment_build)

        self._body.addWidget(bar)

    def _set_filter(self, key):
        self._filter = key
        for name, btn in self._pills.items():
            btn.setChecked(name == key)
        self._render()

    def _on_search(self, text):
        self._query = (text or "").strip().lower()
        self._render()

    def _save_auto_deps_pref(self, checked: bool):
        if self.settings is not None:
            self.settings.set(_KEY_AUTO_DEPS, bool(checked))

    def _save_increment_build_pref(self, checked: bool):
        if self.settings is not None:
            self.settings.set(_KEY_INCREMENT_BUILD, bool(checked))

    def _auto_install_deps_enabled(self) -> bool:
        if self.settings is not None:
            return bool(self.settings.get(_KEY_AUTO_DEPS, True))
        return self._auto_deps.isChecked()

    def refresh(self, *, background: bool = True):
        from core.marketplace.dev_loader import has_developer_publisher

        self._publish_btn.setVisible(has_developer_publisher())
        self._increment_build.setVisible(has_developer_publisher())
        if background:
            if self._job is not None and self._job.isRunning():
                self._refresh_pending = True
                return
            tools = self.plugin_manager.get_tools()
            self._start(
                "Refreshing catalog…",
                lambda: self.client.rows(tools),
                self._apply_catalog_rows,
                freeze_ui=False,
            )
            return
        try:
            self._rows = self.client.rows(self.plugin_manager.get_tools())
        except Exception as exc:
            self._rows = []
            self._status.setText(str(exc))
            return
        self._apply_catalog_rows(self._rows)

    def _apply_catalog_rows(self, rows):
        if isinstance(rows, Exception):
            self._rows = []
            self._status.setText(str(rows))
            return
        self._rows = rows or []
        extra = self.client.last_error
        updates = sum(1 for r in self._rows if r.get("status") == "update")
        new = sum(1 for r in self._rows if r.get("status") == "new")
        parts = [f"{len(self._rows)} modules in the catalog"]
        if updates:
            parts.append(f"{updates} update{'s' if updates != 1 else ''} available")
        if new:
            parts.append(f"{new} new")
        setup = sum(1 for r in self._rows if r.get("needs_setup"))
        if setup:
            parts.append(f"{setup} need Python dependencies")
        if extra:
            parts.append(extra)
        self._status.setText(" · ".join(parts))
        removable = sum(1 for r in self._rows if r.get("can_uninstall"))
        self._uninstall_btn.setEnabled(removable > 0)
        self._uninstall_btn.setToolTip(
            "Uninstall one or more marketplace copies"
            if removable
            else "No marketplace overlays installed"
        )
        self._render()
        self._sync_publish_controls()
        if self._refresh_pending:
            self._refresh_pending = False
            QTimer.singleShot(0, lambda: self.refresh(background=True))

    def _publishable_rows(self) -> list[dict]:
        """Rows for bulk publish — on dev builds, every discover() module is publishable."""
        from core.marketplace.dev_loader import is_developer_build
        from core.marketplace.discover import list_bundled_tools

        if not is_developer_build():
            return [r for r in self._rows if r.get("can_publish")]
        row_by_id = {r["id"]: r for r in self._rows if r.get("id")}
        out: list[dict] = []
        for tool in list_bundled_tools():
            mid = tool["id"]
            meta = tool.get("meta") or {}
            base = row_by_id.get(mid, {})
            out.append({
                "id": mid,
                "name": base.get("name") or meta.get("name") or mid,
                "icon": base.get("icon") or meta.get("icon") or "📦",
                "latest_label": base.get("latest_label") or "Included with the app",
                "can_publish": True,
            })
        return sorted(out, key=lambda r: (r.get("name") or "").lower())

    def _visible_rows(self):
        publish_ids = None
        if self._filter == "publish":
            publish_ids = {r["id"] for r in self._publishable_rows()}
        rows = []
        for row in self._rows:
            if self._filter == "installed" and row["origin"] == "none":
                continue
            if self._filter == "updates" and not row.get("can_update"):
                continue
            if self._filter == "new" and row.get("status") != "new":
                continue
            if self._filter == "publish" and row.get("id") not in publish_ids:
                continue
            if self._filter == "setup" and not row.get("needs_setup"):
                continue
            if self._query:
                blob = " ".join((
                    row.get("name") or "",
                    row.get("desc") or "",
                    row.get("category") or "",
                    row.get("id") or "",
                )).lower()
                if self._query not in blob:
                    continue
            rows.append(row)
        return rows

    def _clear_cards(self):
        while self._cards.count():
            item = self._cards.takeAt(0)
            w = item.widget()
            if w is not None:
                w.deleteLater()

    def _render(self):
        self._clear_cards()
        rows = self._visible_rows()
        if not rows:
            empty = QLabel("No modules match this filter.")
            empty.setObjectName("Muted")
            self._cards.addWidget(empty)
            return
        for row in rows:
            self._cards.addWidget(self._card(row))

    def _card(self, row: dict) -> QFrame:
        card = QFrame()
        card.setObjectName("Card")
        lay = QVBoxLayout(card)
        lay.setContentsMargins(16, 14, 16, 14)
        lay.setSpacing(8)

        top = QHBoxLayout()
        title = QLabel(f"{row.get('icon') or ''}  {row.get('name')}".strip())
        title.setObjectName("CardTitle")
        title.setWordWrap(True)
        top.addWidget(title, 1)
        badge = QLabel(self._badge(row))
        badge.setObjectName(self._badge_object(row))
        top.addWidget(badge)
        lay.addLayout(top)

        desc = QLabel(row.get("desc") or "No description")
        desc.setObjectName("CardDesc")
        desc.setWordWrap(True)
        lay.addWidget(desc)

        if row.get("has_python_deps"):
            deps_line = QLabel(self._deps_line(row))
            deps_line.setObjectName("Muted" if row.get("python_deps_ready") else "Warn")
            deps_line.setWordWrap(True)
            lay.addWidget(deps_line)
        packs = row.get("native_dep_packs") or []
        if packs:
            native = QLabel("Native bundles with .zmod install: " + ", ".join(packs))
            native.setObjectName("Muted")
            native.setWordWrap(True)
            lay.addWidget(native)

        pub_bits = [str(row.get("publisher") or "")]
        if row.get("publisher_display"):
            pub_bits.append(str(row["publisher_display"]))
        if row.get("publisher_trust_label"):
            pub_bits.append(str(row["publisher_trust_label"]))
        if row.get("publisher_id"):
            pub_bits.append(f"id:{row['publisher_id']}")
        meta = QLabel(
            f"{(row.get('category') or 'Other').upper()}  ·  "
            f"{row.get('latest_label')}  ·  "
            f"Installed: {row.get('installed_label')}  ·  "
            + "  ·  ".join(pub_bits)
        )
        meta.setObjectName("Muted")
        meta.setWordWrap(True)
        lay.addWidget(meta)

        actions = QHBoxLayout()
        if row.get("can_install"):
            actions.addWidget(self._action("Install", lambda r=row: self._run_install(r), primary=True))
        if row.get("can_update"):
            actions.addWidget(self._action("Update", lambda r=row: self._run_install(r), primary=True))
        if row.get("can_uninstall"):
            actions.addWidget(self._action("Uninstall", lambda r=row: self._run_uninstall(r), danger=True))
        if row.get("can_rollback"):
            actions.addWidget(self._action("Roll back", lambda r=row: self._run_rollback(r)))
        if row.get("can_publish"):
            actions.addWidget(self._action("Publish next build", lambda r=row: self._run_publish(r)))
        if row.get("has_python_deps") and not row.get("python_deps_ready"):
            actions.addWidget(
                self._action(
                    "Install dependencies",
                    lambda r=row: self._run_install_deps(r),
                    primary=True,
                )
            )
        if row.get("status") == "unpublished":
            note = QLabel(
                "No marketplace package yet. Publish this module from a developer build, "
                "or install a build once it appears on the catalog."
            )
            note.setObjectName("Warn")
            note.setWordWrap(True)
            actions.addWidget(note)
        elif row.get("included") and not row.get("can_update") and not row.get("can_install"):
            note = QLabel("Included with the app")
            note.setObjectName("Muted")
            actions.addWidget(note)
        actions.addStretch(1)
        lay.addLayout(actions)
        return card

    def _deps_line(self, row: dict) -> str:
        if row.get("python_deps_ready"):
            return row.get("python_deps_detail") or "Python dependencies: ready"
        return row.get("python_deps_detail") or "Python dependencies: not installed"

    def _badge(self, row):
        if row.get("needs_setup"):
            return "Needs setup"
        return {
            "update": "Update available",
            "new": "New",
            "installed": "Installed",
            "included": "Included",
            "unpublished": "Not published",
        }.get(row.get("status"), row.get("status") or "")

    def _badge_object(self, row):
        if row.get("needs_setup"):
            return "Warn"
        if row.get("status") == "update":
            return "Warn"
        if row.get("status") == "new":
            return "Success"
        return "Muted"

    def _action(self, text, cb, primary=False, danger=False):
        btn = QPushButton(text)
        if primary:
            btn.setObjectName("Primary")
        if danger:
            btn.setObjectName("Danger")
        btn.clicked.connect(lambda _checked=False, fn=cb: fn())
        return btn

    def _set_busy(self, message: str, *, freeze_ui: bool = True):
        self._busy = True
        self._status.setText(message)
        if freeze_ui:
            self.setEnabled(False)

    def _clear_busy(self):
        self._busy = False
        self._job = None
        if self._publish_batch is not None:
            self._sync_publish_controls()
            return
        if not self._publish_busy:
            self.setEnabled(True)
        self._sync_publish_controls()

    def _sync_publish_controls(self):
        """Disable publish actions while a publish job runs; leave the rest of the page usable."""
        busy = self._publish_busy or self._publish_batch is not None
        if hasattr(self, "_publish_btn"):
            self._publish_btn.setEnabled(not busy)
        host = getattr(self, "_cards_host", None)
        if host is None:
            return
        for btn in host.findChildren(QPushButton):
            if "Publish" in (btn.text() or ""):
                btn.setEnabled(not busy)

    def _start(self, message: str, fn, on_ok, *, freeze_ui: bool = True):
        if self._job is not None and self._job.isRunning():
            return
        self._set_busy(message, freeze_ui=freeze_ui)
        job = _Job(fn)
        self._job = job

        def ok(result):
            on_ok(result)
            # Chained jobs (e.g. publish → GitHub push) replace self._job in on_ok.
            if self._job is job:
                self._clear_busy()

        def fail(err):
            if self._job is job:
                self._publish_busy = False
                self._publish_batch = None
                self._clear_busy()
            QMessageBox.warning(self, "Marketplace", str(err))
            self.refresh()

        job.finished_ok.connect(ok)
        job.failed.connect(fail)
        job.start()

    def _run_install_deps(self, row: dict):
        from core.qt.module_deps_ui import run_install_dependencies

        meta = row.get("pip_meta") or {}
        if not meta:
            QMessageBox.information(self, "Marketplace", "This module has no dependency metadata.")
            return
        self._set_busy(f"Installing dependencies for {row.get('name')}…")

        def done():
            self._clear_busy()
            self.refresh()

        job = run_install_dependencies(
            meta,
            parent=self,
            module_name=row.get("name") or "Module",
            on_ok=done,
        )
        job.failed.connect(lambda _e: self._clear_busy())
        self._job = job

    def _run_install(self, row):
        self._start(
            f"Installing {row['name']}… (download + unpack; UI may stutter briefly)",
            lambda: self.client.install(row["id"]),
            lambda rec: self._done(f"{row['name']} is now on {rec.get('label')}.", rec, [row["name"]]),
            freeze_ui=False,
        )

    def _import_zmod(self):
        path, _ = QFileDialog.getOpenFileName(
            self,
            "Import module package",
            "",
            "ZMod packages (*.zmod);;All files (*)",
        )
        if not path:
            return

        self._start(
            "Installing module… (unpack may take a moment)",
            lambda: self.client.install_from_file(path),
            lambda rec: self._done(
                f"{rec.get('name') or 'Module'} installed from file.",
                rec,
                [rec.get("name") or "Module"],
            ),
            freeze_ui=False,
        )

    def _run_uninstall(self, row):
        from core.marketplace.discover import list_bundled_tools

        bundled = any(t["id"] == row["id"] for t in list_bundled_tools())
        dialog = _UninstallDialog(row, bundled, self.settings, self)
        if dialog.exec() != QDialog.DialogCode.Accepted:
            return
        dialog.options.save_to(self.settings)
        self._run_uninstall_many(
            [row],
            dialog.options.delete_zmod(),
            dialog.options.prune_deps(),
        )

    def _open_uninstall_picker(self):
        removable = [r for r in self._rows if r.get("can_uninstall")]
        if not removable:
            QMessageBox.information(self, "Marketplace", "No marketplace modules are installed.")
            return
        dialog = _UninstallPickerDialog(removable, self.settings, self)
        if dialog.exec() != QDialog.DialogCode.Accepted:
            return
        picked = dialog.selected_rows()
        if not picked:
            QMessageBox.information(self, "Marketplace", "Select at least one module.")
            return
        dialog.options.save_to(self.settings)
        self._run_uninstall_many(
            picked,
            dialog.options.delete_zmod(),
            dialog.options.prune_deps(),
        )

    def _run_uninstall_many(self, rows: list[dict], delete_zmod: bool, prune_deps: bool):
        names = [r["name"] for r in rows]
        ids = [r["id"] for r in rows]

        def do_all():
            return self.client.uninstall_many(
                ids,
                delete_packages=delete_zmod,
                prune_dependencies=prune_deps,
            )

        label = rows[0]["name"] if len(rows) == 1 else f"{len(rows)} modules"
        self._start(
            f"Uninstalling {label}…",
            do_all,
            lambda recs: self._uninstalled_many(rows, recs or []),
            freeze_ui=False,
        )

    def _uninstalled_many(self, rows: list[dict], recs: list[dict]):
        names = [r["name"] for r in rows]
        relpaths = [rec.get("relpath") for rec in recs if rec.get("relpath")]
        if len(recs) == 1:
            msg = self._uninstall_message(names[0], recs[0])
        else:
            zmods = sum(len(r.get("removed_packages") or []) for r in recs)
            deps = sum(len(r.get("pruned_dependencies") or []) for r in recs)
            msg = f"Uninstalled {len(recs)} module(s)."
            if zmods or deps:
                msg += f" ({zmods} .zmod path(s), {deps} exclusive dep(s) removed.)"
        apply_to_app(self.page_manager, changed_relpaths=relpaths, changed_names=names)
        self.refresh()
        self._status.setText(msg)

    @staticmethod
    def _uninstall_message(name: str, rec: dict) -> str:
        parts = [f"{name} removed"]
        extras = []
        if rec.get("removed_packages"):
            extras.append(f"{len(rec['removed_packages'])} .zmod path(s)")
        pruned = rec.get("pruned_dependencies") or []
        if pruned:
            extras.append(f"{len(pruned)} exclusive dep(s)")
        if extras:
            parts.append(f" ({', '.join(extras)} deleted)")
        return "".join(parts) + "."

    def _run_rollback(self, row):
        builds = [b for b in self.client.history_builds(row["id"]) if b < (row.get("installed_build") or 0)]
        if not builds:
            QMessageBox.information(self, "Marketplace", "No previous build is saved.")
            return
        pick = QMessageBox(self)
        pick.setWindowTitle("Roll back")
        pick.setText(f"Restore the last saved build of {row['name']} (Build {builds[-1]})?")
        pick.setStandardButtons(QMessageBox.StandardButton.Yes | QMessageBox.StandardButton.No)
        if pick.exec() != QMessageBox.StandardButton.Yes:
            return
        self._start(
            f"Rolling back {row['name']}…",
            lambda: self.client.rollback(row["id"], builds[-1]),
            lambda rec: self._done(f"{row['name']} restored to {rec.get('label')}.", rec, [row["name"]]),
            freeze_ui=False,
        )

    def _run_publish(self, row):
        self._publish_busy = True
        self._sync_publish_controls()
        self._start(
            f"Publishing next build of {row['name']}…",
            lambda: self.client.publish(row["id"]),
            lambda result: self._published(row, result),
            freeze_ui=False,
        )

    def _maybe_push_hosting(self, summary: str) -> str:
        from core.marketplace.hosting_sync import maybe_push_after_publish

        push = maybe_push_after_publish(self.settings, summary)
        if push is None:
            return ""
        if push.ok:
            return f"\n\n{push.message}"
        return f"\n\nGitHub upload: {push.message}"

    def _marketplace_auto_push_enabled(self) -> bool:
        return bool(self.settings and self.settings.get("marketplace_auto_push"))

    def _published(self, row, result):
        manifest = (result or {}).get("manifest") or {}
        label = manifest.get("label") or "a new build"
        summary = f"Publish: {row.get('name') or row.get('id')} {label}"
        name = row.get("name") or row.get("id")

        def finish(extra):
            self._publish_busy = False
            self._sync_publish_controls()
            tail = extra if isinstance(extra, str) else ""
            QMessageBox.information(
                self,
                "Published",
                f"{name} is now {label}.\n"
                "Users will see Update available without a new Z's Multi Tool release."
                f"{tail}",
            )
            self.refresh()

        if not self._marketplace_auto_push_enabled():
            finish("")
            return

        def push_work():
            return self._maybe_push_hosting(summary)

        self._status.setText(f"Published {name} — syncing to git folder…")

        def begin_push():
            self._start(
                "Syncing marketplace to git folder and pushing to GitHub…",
                push_work,
                finish,
                freeze_ui=False,
            )

        # Let the publish worker thread fully exit before starting git I/O.
        QTimer.singleShot(0, begin_push)

    def _open_publish_picker(self):
        self._start(
            "Preparing publish list…",
            self._publishable_rows,
            self._open_publish_picker_dialog,
            freeze_ui=False,
        )

    def _open_publish_picker_dialog(self, publishable):
        if not publishable:
            QMessageBox.information(self, "Marketplace", "No bundled modules are publishable right now.")
            return
        dialog = _PublishPickerDialog(publishable, self)
        if dialog.exec() != QDialog.DialogCode.Accepted:
            return
        picked = dialog.selected_rows()
        if not picked:
            return
        self._run_publish_many(picked)

    def _run_publish_many(self, rows: list[dict]):
        self._publish_busy = True
        self._sync_publish_controls()
        self._publish_batch = {
            "rows": list(rows),
            "index": 0,
            "ok": [],
            "failed": [],
        }
        self._publish_batch_next()

    def _publish_batch_next(self):
        batch = self._publish_batch
        if not batch:
            return
        total = len(batch["rows"])
        idx = batch["index"]
        if idx >= total:
            names = [r["name"] for r in batch["rows"]]
            result = {"ok": batch["ok"], "failed": batch["failed"]}
            self._publish_batch = None
            self._published_many(result, names)
            return

        row = batch["rows"][idx]
        step = idx + 1

        def do_one():
            try:
                return ("ok", row, self.client.publish(row["id"]))
            except Exception as exc:
                return ("fail", row, str(exc))

        def on_one(outcome):
            kind, r, payload = outcome
            if kind == "ok":
                batch["ok"].append((r, payload))
            else:
                batch["failed"].append((r, payload))
            batch["index"] += 1
            self._publish_batch_next()

        self._start(
            f"Publishing {step}/{total}: {row['name']}…",
            do_one,
            on_one,
            freeze_ui=False,
        )

    def _published_many(self, result, names):
        ok = result.get("ok") or []
        failed = result.get("failed") or []
        lines = _format_publish_result_lines(ok, failed)
        names_ok = ", ".join(r["name"] for r, _ in ok) if ok else ""

        def push_work():
            if not ok:
                return None
            return self._maybe_push_hosting(f"Publish: {names_ok}")

        def finish(push_extra):
            self._publish_busy = False
            self._sync_publish_controls()
            out_lines = list(lines)
            if isinstance(push_extra, str) and push_extra.strip():
                out_lines.append(push_extra.strip())
            _PublishResultsDialog(
                out_lines,
                self,
                ok_count=len(ok),
                fail_count=len(failed),
            ).exec()
            self.refresh()
            self._status.setText(
                f"Published {len(ok)}/{len(names)} module{'s' if len(names) != 1 else ''}."
            )

        if not self._marketplace_auto_push_enabled():
            finish(None)
            return

        self._status.setText("Publish batch done — syncing to git folder…")

        def begin_push():
            self._start(
                "Syncing marketplace to git folder and pushing to GitHub…",
                push_work,
                finish,
                freeze_ui=False,
            )

        QTimer.singleShot(0, begin_push)

    def _update_all(self):
        pending = [r for r in self._rows if r.get("can_update")]
        if not pending:
            QMessageBox.information(self, "Marketplace", "Every module is already current.")
            return
        names = [r["name"] for r in pending]
        self._start(
            f"Updating {len(pending)} module{'s' if len(pending) != 1 else ''}…",
            lambda: self.client.update_all(self.plugin_manager.get_tools()),
            lambda recs: self._done(
                f"Updated {len(recs)} module{'s' if len(recs) != 1 else ''}.",
                recs[-1] if recs else None,
                names,
            ),
            freeze_ui=False,
        )

    def _done(self, message, rec, names):
        if rec and rec.get("native_pending_restart"):
            message += (
                "\n\nRestart Z's Multi Tool to finish updating VLC/ffmpeg "
                "(those files were in use during the update)."
            )
        self._status.setText("Registering module with the app…")
        apply_to_app(
            self.page_manager,
            changed_relpaths=[rec.get("relpath")] if rec and rec.get("relpath") else [],
            changed_names=names,
        )
        self.refresh()
        self._status.setText(message)
        self._queue_auto_deps(names)

    def _queue_auto_deps(self, module_names: list[str]):
        if not self._auto_install_deps_enabled():
            return
        want = set(module_names or [])
        rows = [
            r
            for r in self._rows
            if r.get("name") in want and r.get("has_python_deps") and not r.get("python_deps_ready")
        ]
        if not rows:
            return
        self._deps_queue = list(rows)
        self._run_next_auto_dep()

    def _run_next_auto_dep(self):
        if not self._deps_queue:
            self.refresh()
            return
        if self._job is not None and self._job.isRunning():
            return
        row = self._deps_queue.pop(0)
        meta = row.get("pip_meta") or {}
        if not meta:
            self._run_next_auto_dep()
            return
        from core.qt.module_deps_ui import run_install_dependencies

        self._set_busy(f"Installing dependencies for {row.get('name')}…")

        def step_done():
            self._clear_busy()
            self._run_next_auto_dep()

        job = run_install_dependencies(
            meta,
            parent=self,
            module_name=row.get("name") or "Module",
            on_ok=step_done,
            silent_success=True,
        )
        def on_fail(_err):
            self._clear_busy()
            self._run_next_auto_dep()

        job.failed.connect(on_fail)
        self._job = job
