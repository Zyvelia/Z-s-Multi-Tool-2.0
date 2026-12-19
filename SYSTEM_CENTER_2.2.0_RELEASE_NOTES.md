# System Center 2.2.0 — Advanced Monitoring (first implementation batch)

## Network Studio
- Added an Active Connections table for IPv4 TCP connections and UDP listeners using the Windows IP Helper owner-PID tables.
- Displays protocol, owning process, PID, local/remote endpoint, and TCP state where applicable.
- Resolves process names from the owning PID with per-refresh caching.
- Local and remote endpoint addresses are hidden by default and revealed only through the existing private-details control. Ports, protocol, process name, PID and state remain available while addresses are hidden.
- Connection enumeration runs only while Network Studio is the active workspace; it is not part of the global background sample.
- Added a 10-probe connection quality test reporting packet loss, average/minimum/maximum latency and mean successive-sample jitter.

## Performance and reliability notes
- TCP/UDP enumeration runs off the UI thread.
- The connection table is bounded to 65,536 rows per protocol table and the displayed list is capped at 2,000 combined entries and native buffers are released in finally blocks.
- Quality tests use per-probe timeouts and do not block the UI thread.
- Per-application byte totals are not claimed in this release: Windows owner-PID connection tables expose endpoints and ownership, not per-process byte counters. Accurate per-app bandwidth accounting requires a separate ETW/WFP-based collection design.

## Not yet included in this first batch
- Wi-Fi nearby-network scanning and LAN discovery.
- Per-application bandwidth totals/history.
- AMD/Intel GPU telemetry, general hardware sensors, SMART drive health, alerts, performance history, diagnostic reports, and the additional System Center workspaces.

## Compatibility
- Preserved module ID `system-monitor` and assembly name `ZSystemMonitor`.
- Bumped module version to 2.2.0.
