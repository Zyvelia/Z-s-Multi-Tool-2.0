"""QSS built from the same catalog theme tokens the CTk home used."""

from pages.catalog_theme import resolve_catalog_theme


def bundle_from_settings(settings):
    return resolve_catalog_theme(
        settings.get("catalog_theme") if settings else None,
        settings=settings,
    )


def _surface_bg(solid: str, gradient_enabled: bool, c0: str, c1: str) -> str:
    if gradient_enabled and c0 and c1:
        return (
            f"background: qlineargradient(x1:0, y1:0, x2:0, y2:1, "
            f"stop:0 {c0}, stop:1 {c1});"
        )
    return f"background-color: {solid};"


def qss_for_bundle(bundle) -> str:
    t = bundle.t
    on = bundle.on_accent
    accent_glow = getattr(t, "ACCENT_GLOW", t.ACCENT)
    app = getattr(bundle, "appearance", None) or {}
    font_size = int(app.get("font_size") or 13)
    root_bg = _surface_bg(
        t.BG,
        bool(app.get("gradient_enabled")),
        str(app.get("gradient_start") or t.BG),
        str(app.get("gradient_end") or t.PANEL),
    )
    panel_bg = _surface_bg(
        t.PANEL,
        bool(app.get("panel_gradient_enabled")),
        t.PANEL,
        str(app.get("panel_gradient_end") or t.PANEL_2),
    )
    return f"""
    QMainWindow, QWidget#Central, QWidget#CatalogRoot, QWidget#SettingsRoot,
    QWidget#NowRoot, QWidget#MarketplaceRoot, QWidget#ToolHost, QWidget#QtToolHost, QWidget#ModuleShell,
    QWidget#ZModLoadingRoot,
    QScrollArea, QScrollArea > QWidget > QWidget {{
        {root_bg}
        color: {t.TEXT};
        font-family: "{t.FONT_FAMILY}";
        font-size: {font_size}px;
    }}
    QFrame#LoadingCard {{
        {panel_bg}
        color: {t.TEXT};
        font-family: "{t.FONT_FAMILY}";
        font-size: {font_size}px;
        border: 1px solid {t.BORDER};
        border-radius: 20px;
    }}
    QLabel {{
        color: {t.TEXT};
        background: transparent;
    }}
    QLabel#Muted, QLabel#Subtitle {{
        color: {t.MUTED};
    }}
    QLabel#AccentTitle {{
        color: {t.ACCENT};
        font-size: 22px;
        font-weight: 700;
    }}
    QLabel#Success {{
        color: {t.SUCCESS};
        background: transparent;
    }}
    QLabel#Error {{
        color: {t.ERROR};
        background: transparent;
    }}
    QLabel#Warn {{
        color: #fb923c;
        background: transparent;
    }}
    QComboBox {{
        background-color: {t.PANEL_2};
        color: {t.TEXT};
        border: 1px solid {t.BORDER};
        border-radius: 8px;
        padding: 6px 10px;
        min-width: 70px;
    }}
    QComboBox::drop-down {{
        border: none;
    }}
    QComboBox QAbstractItemView {{
        background-color: {t.PANEL_2};
        color: {t.TEXT};
        selection-background-color: {t.ACCENT};
        selection-color: {on};
    }}
    QLabel#CardTitle {{
        font-size: 15px;
        font-weight: 700;
        color: {t.TEXT};
    }}
    QLabel#CardDesc {{
        color: {t.MUTED};
        font-size: 12px;
    }}
    QLabel#CardCat {{
        color: {t.ACCENT};
        font-size: 10px;
        font-weight: 700;
    }}
    QLineEdit {{
        background-color: {t.PANEL_2};
        color: {t.TEXT};
        border: 1px solid {t.BORDER};
        border-radius: 8px;
        padding: 8px 12px;
        selection-background-color: {t.ACCENT};
        selection-color: {on};
    }}
    QPushButton {{
        background-color: {t.PANEL_2};
        color: {t.TEXT};
        border: 1px solid {t.BORDER};
        border-radius: 8px;
        padding: 8px 14px;
        font-size: 13px;
    }}
    QPushButton:hover {{
        background-color: {t.PANEL_HOVER};
    }}
    QPushButton#Primary, QPushButton#OpenBtn {{
        background-color: {t.ACCENT};
        color: {on};
        border: 1px solid {t.ACCENT};
        font-weight: 700;
    }}
    QPushButton#Primary:hover, QPushButton#OpenBtn:hover {{
        background-color: {t.ACCENT_HOVER};
    }}
    QPushButton#Danger {{
        background-color: {t.DANGER_BG};
        color: {t.DANGER};
        border: 1px solid {t.DANGER};
    }}
    QPushButton#Pill {{
        border-radius: 16px;
        padding: 6px 14px;
        background-color: {t.PANEL_2};
        border: 1px solid {t.BORDER};
    }}
    QPushButton#Pill:checked {{
        background-color: {t.ACCENT};
        color: {on};
        border: 1px solid {t.ACCENT};
        font-weight: 700;
    }}
    QPushButton#HideBtn {{
        min-width: 22px;
        max-width: 22px;
        min-height: 22px;
        max-height: 22px;
        padding: 0;
        border-radius: 11px;
        font-size: 11px;
        font-weight: 700;
        color: {t.MUTED};
    }}
    QPushButton#GearBtn {{
        min-width: 36px;
        max-width: 36px;
        min-height: 36px;
        max-height: 36px;
        padding: 0;
        border-radius: 10px;
    }}
    QPushButton#GearBtn:hover {{
        background-color: {t.PANEL_HOVER};
        border: 1px solid {t.ACCENT};
    }}
    QPushButton#HideBtn:hover {{
        background-color: {t.DANGER_BG};
        color: {t.DANGER};
    }}
    QFrame#Card {{
        {panel_bg}
        border: 1px solid {t.BORDER};
        border-radius: 14px;
    }}
    QFrame#Card:hover {{
        border: 1px solid {t.ACCENT};
    }}
    QFrame#Panel {{
        {panel_bg}
        border: 1px solid {t.BORDER};
        border-radius: 14px;
    }}
    QFrame#ThemeCard {{
        background-color: {t.PANEL_2};
        border: 1px solid {t.BORDER};
        border-radius: 8px;
    }}
    QFrame#ThemeCard[selected="true"] {{
        border: 2px solid {t.ACCENT};
    }}
    QCheckBox {{
        color: {t.TEXT};
        spacing: 8px;
    }}
    QCheckBox::indicator {{
        width: 16px;
        height: 16px;
        border: 1px solid {t.BORDER};
        background: {t.PANEL_2};
        border-radius: 4px;
    }}
    QCheckBox::indicator:checked {{
        background: {t.ACCENT};
        border: 1px solid {t.ACCENT};
    }}
    QScrollBar:vertical {{
        background: {bundle.scroll_track};
        width: 10px;
        margin: 0;
        border: none;
    }}
    QScrollBar::handle:vertical {{
        background: {bundle.scroll_thumb};
        min-height: 32px;
        border-radius: 5px;
    }}
    QScrollBar::handle:vertical:hover {{
        background: {bundle.scroll_thumb_hover};
    }}
    QScrollBar::add-line:vertical, QScrollBar::sub-line:vertical {{
        height: 0;
    }}
    QScrollArea {{
        border: none;
    }}
    QTabWidget::pane {{
        border: 1px solid {t.BORDER};
        background: {t.BG};
    }}
    QTabBar::tab {{
        background: {t.PANEL_2};
        color: {t.TEXT};
        padding: 8px 14px;
        border: 1px solid {t.BORDER};
        border-bottom: none;
        margin-right: 2px;
    }}
    QTabBar::tab:selected {{
        background: {t.ACCENT};
        color: {on};
        font-weight: 700;
    }}
    QPlainTextEdit, QTextEdit {{
        background-color: {t.PANEL_2};
        color: {t.TEXT};
        border: 1px solid {t.BORDER};
        border-radius: 8px;
        padding: 8px;
        selection-background-color: {t.ACCENT};
        selection-color: {on};
    }}
    QListWidget {{
        background-color: {t.PANEL};
        color: {t.TEXT};
        border: 1px solid {t.BORDER};
        border-radius: 8px;
        outline: none;
    }}
    QListWidget::item {{
        padding: 8px 10px;
    }}
    QListWidget::item:selected {{
        background: {t.ACCENT};
        color: {on};
    }}
    QTreeWidget {{
        background-color: {t.PANEL};
        color: {t.TEXT};
        border: 1px solid {t.BORDER};
        border-radius: 8px;
        outline: none;
        alternate-background-color: {t.PANEL_2};
    }}
    QTreeWidget::item {{
        padding: 2px 4px;
    }}
    QTreeWidget::item:selected {{
        background: {t.ACCENT};
        color: {on};
    }}
    QHeaderView::section {{
        background-color: {t.PANEL_2};
        color: {t.MUTED};
        border: none;
        border-bottom: 1px solid {t.BORDER};
        padding: 4px 8px;
    }}
    QProgressBar {{
        background: {t.BORDER};
        border: none;
        border-radius: 2px;
        height: 6px;
        text-align: center;
    }}
    QProgressBar::chunk {{
        background: {t.ACCENT};
        border-radius: 2px;
    }}
    QLabel#LoadingTitle {{
        font-size: 18px;
        font-weight: 700;
        color: {t.TEXT};
    }}
    QProgressBar#LoadingBar {{
        background: {t.PANEL_2};
        border: 1px solid {t.BORDER};
        border-radius: 4px;
        max-height: 6px;
    }}
    QProgressBar#LoadingBar::chunk {{
        background: qlineargradient(x1:0, y1:0, x2:1, y2:0,
            stop:0 {t.ACCENT}, stop:0.5 {accent_glow}, stop:1 {t.ACCENT});
        border-radius: 3px;
    }}
    """
