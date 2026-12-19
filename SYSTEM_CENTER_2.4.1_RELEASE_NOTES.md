# System Center 2.4.0 — Hardware Sensors

## Added
- New Sensors workspace with read-only live hardware telemetry.
- Optional LibreHardwareMonitor provider for temperature, load, fan speed, power, clock and voltage readings.
- Recursive hardware/subhardware discovery for CPU, GPU, motherboard, memory and storage sensors.
- Sensor refresh is throttled to approximately four seconds; manual refresh is available.
- Sensor collection runs only while the Sensors workspace is active.
- Clear status when firmware, drivers, permissions or hardware do not expose readings. No missing values are estimated.
- Sensor provider is closed when monitoring is suspended, paused or the workspace is disposed.

## Compatibility
- Preserves module ID `system-monitor`, assembly name `ZSystemMonitor`, and existing navigation/workspaces.
- Adds `LibreHardwareMonitorLib` 0.9.4 as an optional hardware telemetry dependency.
- No fan curves, clocks, voltages or power settings are modified; the provider is read-only.

## Validation
- Static project/manifest/UI integration checks and ZIP integrity checks are run during packaging.
- A Windows .NET build and hardware sensor validation are still required. Sensor coverage varies by motherboard, firmware and vendor driver.

## 2.4.1 build hotfix
- Added the missing `System.IO` import for the Windows WLAN scanner.
- Renamed the nested network sampling timestamp variable to avoid C# scope collision.
- Renamed title/header and DataGrid column-header variables to avoid C# deconstruction scope collisions.
- Added the diagnostics result text block used by Ping and DNS actions.
- Corrected the Wi-Fi view model channel property to accept the rendered channel string.
