from pypresence import Presence
import time


class DiscordService:

    CLIENT_ID = "1491150039253258330"

    def __init__(self, settings=None):
        self.settings = settings
        self.rpc = None
        self.start_time = int(time.time())
        self.last_details = None
        self.last_state = None

    def connect(self):
        try:
            self.rpc = Presence(self.CLIENT_ID)
            self.rpc.connect()
            print("[Discord] Connected")
            self.apply_settings_presence(
                "Browsing Tools",
                "In Catalog",
            )
        except Exception as e:
            print("[Discord] Failed:", e)

    def _buttons(self, show: bool):
        if not show:
            return None
        return [
            {"label": "GitHub", "url": "https://github.com/Zyvelia"},
            {"label": "Discord", "url": "https://discord.gg/vSX49HJMHS"},
        ]

    def apply_settings_presence(
        self,
        page_details: str | None = None,
        page_state: str | None = None,
    ):
        from core.services.discord_presence import resolve_presence

        details, state, show_buttons = resolve_presence(
            self.settings,
            page_details=page_details,
            page_state=page_state,
        )
        if details is None:
            self.clear()
            return
        self.update(details, state or "", show_buttons=show_buttons)

    def update(self, details, state, *, show_buttons: bool = True):
        if not self.rpc:
            return
        if details == self.last_details and state == self.last_state:
            return
        try:
            kwargs = {
                "details": details,
                "state": state,
                "start": self.start_time,
                "large_image": "app_logo",
                "large_text": "Z's Multi Tool",
            }
            buttons = self._buttons(show_buttons)
            if buttons:
                kwargs["buttons"] = buttons
            self.rpc.update(**kwargs)
            self.last_details = details
            self.last_state = state
        except Exception:
            pass

    def clear(self):
        """Clears the Discord Rich Presence status."""
        if not self.rpc:
            return

        # NEW: Only clear if there was an active status to clear
        if self.last_details is None and self.last_state is None:
            return

        try:
            self.rpc.clear()
            self.last_details = None  # NEW: Reset last sent details
            self.last_state = None    # NEW: Reset last sent state
            print("[Discord] RPC cleared.")
        except Exception as e:
            print(f"[Discord] Failed to clear RPC: {e}")

    def close(self):

        try:

            if self.rpc:
                self.rpc.close()

        except Exception:
            pass