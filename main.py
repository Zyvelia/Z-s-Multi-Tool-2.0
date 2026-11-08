import os
import sys


def _fix_qt_plugin_path() -> None:
    """Force Qt to use the platform plugins bundled with THIS build.

    This must run before PySide6 is imported anywhere (QApplication resolves
    its plugin path at import/construction time). Without this, a stray
    QT_QPA_PLATFORM_PLUGIN_PATH / QT_PLUGIN_PATH left in the environment by
    another Qt-based app, Anaconda, or a system-wide Qt install can point
    Qt at a mismatched platforms/qwindows.dll. Qt will then list the plugin
    as "available" (it can see the file) but fail to initialize it, which
    is exactly the "no Qt platform plugin could be initialized" dialog.
    """
    is_frozen = getattr(sys, "frozen", False)
    if is_frozen:
        # PyInstaller onedir: exe sits next to _internal/PySide6/plugins.
        # PyInstaller onefile: everything is unpacked under sys._MEIPASS.
        base_dir = getattr(sys, "_MEIPASS", os.path.dirname(sys.executable))
        candidates = [
            os.path.join(base_dir, "_internal", "PySide6", "Qt", "plugins"),
            os.path.join(base_dir, "_internal", "PySide6", "plugins"),
            os.path.join(base_dir, "PySide6", "Qt", "plugins"),
            os.path.join(base_dir, "PySide6", "plugins"),
        ]
    else:
        # Running from source: ask PySide6 itself where its plugins live.
        candidates = []
        try:
            import PySide6

            pyside_dir = os.path.dirname(PySide6.__file__)
            candidates = [
                os.path.join(pyside_dir, "Qt", "plugins"),
                os.path.join(pyside_dir, "plugins"),
            ]
        except Exception:
            pass

    plugins_dir = next((p for p in candidates if os.path.isdir(p)), None)
    if plugins_dir is None:
        return

    platforms_dir = os.path.join(plugins_dir, "platforms")

    # Always override: an inherited value here is the #1 cause of this bug.
    os.environ["QT_PLUGIN_PATH"] = plugins_dir
    if os.path.isdir(platforms_dir):
        os.environ["QT_QPA_PLATFORM_PLUGIN_PATH"] = platforms_dir


_fix_qt_plugin_path()

from core.win_subprocess import install as install_hidden_subprocess

install_hidden_subprocess()

from core.settings import SettingsManager
from core.qt.app import run

if __name__ == "__main__":
    run(SettingsManager())
