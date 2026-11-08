# core/settings.py

import json
import os

from core import paths

SETTINGS_FILE = paths.migrate_legacy_file(
    paths.data_path("settings.json"),
    "settings.json"
)

DEFAULT = {
    "theme": "dark",
    "auto_update_check": True,
    "hidden_tools": [],
    "tool_order": [],
    "catalog_theme": "neon",
    "module_themes": {},
    "watchdog_enabled": True,
    "watchdog_retries": 2,
    "agent_confirm_writes": True,
    "marketplace_url": "",
    "marketplace_git_dir": "",
    "marketplace_auto_push": False,
    "marketplace_publish_increment_build": True,
    "marketplace_auto_install_deps": True,
    "debug_bundle_redact": True,
    "discord_rpc_enabled": True,
    "discord_rpc_mode": "auto",
    "discord_rpc_details": "Z's Multi Tool",
    "discord_rpc_state": "In catalog",
    "discord_rpc_show_buttons": True,
    "welcome_marketplace_dismissed": False,
    "lazy_load_plugins": True,
    "now_board_widgets": ["servers", "hub", "media", "notices", "watchdog"],
    "custom_theme": None,
    "module_custom_themes": {},
}


class SettingsManager:

    def __init__(self):
        self.data = DEFAULT.copy()
        self.load()

    def load(self):
        if os.path.exists(SETTINGS_FILE):
            try:
                with open(SETTINGS_FILE, "r") as f:
                    self.data.update(json.load(f))
                if "welcome_marketplace_dismissed" not in self.data:
                    self.data["welcome_marketplace_dismissed"] = True
            except:
                self.data = DEFAULT.copy()

    def save(self):
        with open(SETTINGS_FILE, "w") as f:
            json.dump(self.data, f, indent=4)

    def get(self, key, default=None):
        return self.data.get(key, default)

    def set(self, key, value):
        self.data[key] = value
        self.save()

    def reset(self):
        self.data = DEFAULT.copy()
        self.save()
