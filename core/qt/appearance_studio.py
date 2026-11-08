"""Appearance studio widgets for Settings and per-module gear menu."""

from __future__ import annotations

import json

from PySide6.QtGui import QColor
from PySide6.QtWidgets import (
    QCheckBox,
    QColorDialog,
    QFileDialog,
    QHBoxLayout,
    QLabel,
    QLineEdit,
    QMessageBox,
    QPushButton,
    QSpinBox,
    QVBoxLayout,
    QWidget,
)

from core.module_themes import get_saved_module_theme, save_module_theme
from core.theme_studio import (
    CUSTOM_THEME_ID,
    EDITOR_KEYS,
    STYLE_DEFAULTS,
    build_custom_bundle,
    default_custom_colors,
    default_style,
    export_theme_json,
    get_custom_from_settings,
    import_theme_json,
    merge_style,
    save_custom_record,
    sync_settings_custom,
)


class AppearanceStudioPanel(QWidget):
    def __init__(
        self,
        settings,
        apply_theme_cb,
        refresh_presets_cb,
        parent=None,
        module_id: str | None = None,
    ):
        super().__init__(parent)
        self.settings = settings
        self._apply_theme_cb = apply_theme_cb
        self._refresh_presets_cb = refresh_presets_cb
        self.module_id = module_id
        self._fields: dict[str, QLineEdit] = {}
        self._style_fields: dict[str, QWidget] = {}

        lay = QVBoxLayout(self)
        lay.setContentsMargins(0, 0, 0, 0)
        lay.setSpacing(8)

        scope = f" ({module_id})" if module_id else " (app-wide)"
        sub = QLabel(f"Customize colors, fonts, gradients, and motion{scope}.")
        sub.setObjectName("Muted")
        sub.setWordWrap(True)
        lay.addWidget(sub)

        name_row = QHBoxLayout()
        name_row.addWidget(QLabel("Theme name"))
        self._name = QLineEdit()
        self._name.setPlaceholderText("My theme")
        name_row.addWidget(self._name, 1)
        lay.addLayout(name_row)

        self._build_color_rows(lay)
        self._build_style_section(lay)
        self._build_actions(lay)
        self.reload_from_settings()

    def _build_color_rows(self, lay: QVBoxLayout):
        for key, label in EDITOR_KEYS:
            row = QHBoxLayout()
            lab = QLabel(label)
            lab.setFixedWidth(120)
            row.addWidget(lab)
            edit = QLineEdit()
            edit.setPlaceholderText("#RRGGBB")
            self._fields[key] = edit
            row.addWidget(edit, 1)
            pick = QPushButton("…")
            pick.setFixedWidth(36)
            pick.setToolTip("Pick color")
            pick.clicked.connect(lambda _=False, k=key, e=edit: self._pick_color(k, e))
            row.addWidget(pick)
            swatch = QLabel()
            swatch.setFixedSize(28, 22)
            swatch.setObjectName("ColorSwatch")
            edit.textChanged.connect(lambda t, s=swatch: self._paint_swatch(s, t))
            row.addWidget(swatch)
            lay.addLayout(row)

    def _build_style_section(self, lay: QVBoxLayout):
        title = QLabel("Typography & effects")
        title.setObjectName("CardTitle")
        lay.addWidget(title)

        font_row = QHBoxLayout()
        font_row.addWidget(QLabel("UI font"))
        self._font_family = QLineEdit()
        self._font_family.setPlaceholderText("Segoe UI")
        font_row.addWidget(self._font_family, 1)
        font_row.addWidget(QLabel("Mono"))
        self._mono_family = QLineEdit()
        self._mono_family.setPlaceholderText("Consolas")
        font_row.addWidget(self._mono_family, 1)
        font_row.addWidget(QLabel("Size"))
        self._font_size = QSpinBox()
        self._font_size.setRange(10, 18)
        font_row.addWidget(self._font_size)
        lay.addLayout(font_row)

        self._gradient_bg = QCheckBox("Background gradient (top → bottom)")
        lay.addWidget(self._gradient_bg)
        grad_row = QHBoxLayout()
        grad_row.addWidget(QLabel("Gradient start"))
        self._grad_start = QLineEdit()
        grad_row.addWidget(self._grad_start, 1)
        grad_row.addWidget(QLabel("end"))
        self._grad_end = QLineEdit()
        grad_row.addWidget(self._grad_end, 1)
        lay.addLayout(grad_row)

        self._gradient_panel = QCheckBox("Panel / card gradient")
        lay.addWidget(self._gradient_panel)
        panel_row = QHBoxLayout()
        panel_row.addWidget(QLabel("Panel gradient end"))
        self._panel_grad_end = QLineEdit()
        panel_row.addWidget(self._panel_grad_end, 1)
        lay.addLayout(panel_row)

        motion_row = QHBoxLayout()
        self._animations = QCheckBox("Loading animations")
        self._animations.setChecked(True)
        motion_row.addWidget(self._animations)
        motion_row.addWidget(QLabel("Speed (ms)"))
        self._animation_ms = QSpinBox()
        self._animation_ms.setRange(80, 800)
        self._animation_ms.setSingleStep(20)
        motion_row.addWidget(self._animation_ms)
        motion_row.addStretch(1)
        lay.addLayout(motion_row)

    def _build_actions(self, lay: QVBoxLayout):
        btn_row = QHBoxLayout()
        apply_btn = QPushButton(
            "Apply custom theme" if not self.module_id else "Apply for this module"
        )
        apply_btn.setObjectName("Primary")
        apply_btn.clicked.connect(self._apply_custom)
        btn_row.addWidget(apply_btn)
        preset_btn = QPushButton("Load from current preset")
        preset_btn.clicked.connect(self._load_from_preset)
        btn_row.addWidget(preset_btn)
        btn_row.addStretch(1)
        lay.addLayout(btn_row)

        io_row = QHBoxLayout()
        export_btn = QPushButton("Export JSON…")
        export_btn.clicked.connect(self._export)
        import_btn = QPushButton("Import JSON…")
        import_btn.clicked.connect(self._import)
        io_row.addWidget(export_btn)
        io_row.addWidget(import_btn)
        io_row.addStretch(1)
        lay.addLayout(io_row)

    def reload_from_settings(self):
        record = get_custom_from_settings(self.settings, module_id=self.module_id) or {}
        colors = record.get("colors") if isinstance(record.get("colors"), dict) else {}
        defaults = default_custom_colors()
        merged = {**defaults, **{str(k): str(v) for k, v in colors.items()}}
        for key, edit in self._fields.items():
            edit.setText(merged.get(key, ""))
        self._name.setText(str(record.get("name") or ""))
        style = merge_style(record.get("style"), merged)
        self._font_family.setText(str(style.get("font_family") or ""))
        self._mono_family.setText(str(style.get("mono_family") or ""))
        self._font_size.setValue(int(style.get("font_size") or 13))
        self._gradient_bg.setChecked(bool(style.get("gradient_enabled")))
        self._grad_start.setText(str(style.get("gradient_start") or ""))
        self._grad_end.setText(str(style.get("gradient_end") or ""))
        self._gradient_panel.setChecked(bool(style.get("panel_gradient_enabled")))
        self._panel_grad_end.setText(str(style.get("panel_gradient_end") or ""))
        self._animations.setChecked(bool(style.get("animations_enabled", True)))
        self._animation_ms.setValue(int(style.get("animation_ms") or 300))

    def _paint_swatch(self, widget: QLabel, text: str):
        c = (text or "").strip()
        if c and not c.startswith("#"):
            c = "#" + c
        if len(c) not in (4, 7):
            c = "#333333"
        widget.setStyleSheet(f"background:{c}; border:1px solid #555; border-radius:4px;")

    def _pick_color(self, key: str, edit: QLineEdit):
        initial = QColor(edit.text().strip() or "#000000")
        color = QColorDialog.getColor(initial, self, f"Pick {key}")
        if color.isValid():
            edit.setText(color.name())

    def _collect_style(self, colors: dict) -> dict:
        base = default_style(colors)
        base["font_family"] = self._font_family.text().strip() or base["font_family"]
        base["mono_family"] = self._mono_family.text().strip() or base["mono_family"]
        base["font_size"] = self._font_size.value()
        base["gradient_enabled"] = self._gradient_bg.isChecked()
        base["gradient_start"] = self._grad_start.text().strip() or base["gradient_start"]
        base["gradient_end"] = self._grad_end.text().strip() or base["gradient_end"]
        base["panel_gradient_enabled"] = self._gradient_panel.isChecked()
        base["panel_gradient_end"] = self._panel_grad_end.text().strip() or base["panel_gradient_end"]
        base["animations_enabled"] = self._animations.isChecked()
        base["animation_ms"] = self._animation_ms.value()
        return merge_style(base, colors)

    def _collect_record(self) -> dict:
        colors = {}
        for key, edit in self._fields.items():
            v = edit.text().strip()
            if v:
                colors[key] = v if v.startswith("#") else f"#{v}"
        style = self._collect_style(colors)
        desc = "Custom appearance"
        if self.module_id:
            desc = f"Custom look for {self.module_id}"
        return {
            "name": self._name.text().strip() or ("Module custom" if self.module_id else "Custom"),
            "description": desc,
            "colors": colors,
            "style": style,
        }

    def _apply_custom(self):
        record = self._collect_record()
        if not record["colors"].get("ACCENT") or not record["colors"].get("BG"):
            QMessageBox.warning(self, "Appearance", "Set at least Background and Accent colors.")
            return
        try:
            build_custom_bundle(record)
        except Exception as exc:
            QMessageBox.warning(self, "Appearance", str(exc))
            return
        save_custom_record(record, module_id=self.module_id)
        sync_settings_custom(self.settings, record, module_id=self.module_id)
        if self.module_id:
            save_module_theme(self.settings, self.module_id, CUSTOM_THEME_ID)
        else:
            self.settings.set("catalog_theme", CUSTOM_THEME_ID)
        if self._apply_theme_cb:
            self._apply_theme_cb(CUSTOM_THEME_ID)
        if self._refresh_presets_cb:
            self._refresh_presets_cb()
        QMessageBox.information(
            self,
            "Appearance",
            "Custom theme applied."
            if not self.module_id
            else f"Custom theme applied to {self.module_id}.",
        )

    def _load_from_preset(self):
        from pages.catalog_theme import resolve_catalog_theme

        if self.module_id:
            tid = get_saved_module_theme(self.settings, self.module_id)
        else:
            tid = self.settings.get("catalog_theme") or "neon"
        if tid == CUSTOM_THEME_ID:
            tid = "neon"
        t = resolve_catalog_theme(tid, settings=self.settings, module_id=self.module_id).t
        for key, edit in self._fields.items():
            edit.setText(str(getattr(t, key, "")))
        colors = {k: edit.text() for k, edit in self._fields.items()}
        style = default_style(colors)
        self._font_family.setText(style["font_family"])
        self._mono_family.setText(style["mono_family"])
        self._font_size.setValue(style["font_size"])
        self._grad_start.setText(style["gradient_start"])
        self._grad_end.setText(style["gradient_end"])
        self._panel_grad_end.setText(style["panel_gradient_end"])

    def _export(self):
        record = self._collect_record()
        path, _ = QFileDialog.getSaveFileName(
            self,
            "Export theme",
            "",
            "JSON (*.json)",
        )
        if not path:
            return
        try:
            export_theme_json(record, __import__("pathlib").Path(path))
        except OSError as exc:
            QMessageBox.warning(self, "Export", str(exc))
            return
        QMessageBox.information(self, "Export", "Theme saved.")

    def _import(self):
        path, _ = QFileDialog.getOpenFileName(self, "Import theme", "", "JSON (*.json)")
        if not path:
            return
        try:
            record = import_theme_json(__import__("pathlib").Path(path))
        except (OSError, json.JSONDecodeError, ValueError) as exc:
            QMessageBox.warning(self, "Import", str(exc))
            return
        self._name.setText(record.get("name", ""))
        for key, edit in self._fields.items():
            edit.setText(str(record.get("colors", {}).get(key, "")))
        style = record.get("style") or {}
        self._font_family.setText(str(style.get("font_family") or STYLE_DEFAULTS["font_family"]))
        self._mono_family.setText(str(style.get("mono_family") or STYLE_DEFAULTS["mono_family"]))
        self._font_size.setValue(int(style.get("font_size") or 13))
        self._gradient_bg.setChecked(bool(style.get("gradient_enabled")))
        self._grad_start.setText(str(style.get("gradient_start") or ""))
        self._grad_end.setText(str(style.get("gradient_end") or ""))
        self._gradient_panel.setChecked(bool(style.get("panel_gradient_enabled")))
        self._panel_grad_end.setText(str(style.get("panel_gradient_end") or ""))
        self._animations.setChecked(bool(style.get("animations_enabled", True)))
        self._animation_ms.setValue(int(style.get("animation_ms") or 300))
        QMessageBox.information(
            self,
            "Import",
            "Loaded into the editor. Click Apply to use it.",
        )
