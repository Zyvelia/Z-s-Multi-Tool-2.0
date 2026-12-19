# Media Center 3.8.1 — Build hotfix

- Fixed null-coalescing expressions in channel-rule form loading.
- Corrected the channel scan-history LINQ selector.
- Bumped project and manifest versions together to 3.8.1.

# System Center 2.4.1 — Build hotfix

- Added the missing `System.IO` import for the Windows WLAN scanner.
- Renamed the nested network sampling timestamp pattern variable to avoid C# scope collision.
- Renamed System Center title/header tuple variables to avoid deconstruction-variable scope collisions.
- Added the missing diagnostics result text block used by Ping and DNS actions.
- Corrected the Wi-Fi view model channel property to accept the rendered channel string.
- Bumped project and manifest versions together to 2.4.1.

These changes address the compiler errors reported in the December 14, 2026 build log. Runtime behavior has not been validated on Windows in this environment.
