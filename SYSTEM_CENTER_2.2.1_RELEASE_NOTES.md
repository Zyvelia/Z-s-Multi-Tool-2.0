# System Center 2.2.1 — Network Studio expansion

## Application network activity
- Added a per-application live activity table grouped by owning process and PID.
- Shows observed TCP, UDP and total endpoint counts from the same Windows IP Helper tables used by Active Connections.
- Explicitly labels these as connection counts, not per-process byte totals. No bandwidth estimates are fabricated.
- Accurate per-application byte accounting remains a separate ETW/WFP collector project.

## Wi-Fi Analyzer
- Added an on-demand nearby Wi-Fi scan using the Windows inbox `netsh wlan show networks mode=bssid` command.
- Displays SSID, BSSID, signal percentage, channel, radio type, authentication and encryption when Windows returns those fields.
- SSID and BSSID remain hidden until the existing private network details control is enabled.
- Scan is user-triggered, bounded by a 12-second timeout, limited to 100 access-point entries and does not run during normal background sampling.
- Reports a clear limitation when WLAN services are disabled or localized Windows output cannot be parsed.

## Performance and compatibility
- No new NuGet dependencies or background polling loops.
- Preserves module ID `system-monitor`, assembly name `ZSystemMonitor`, and .NET 8 WPF target.
- Updated module version to 2.2.1.
