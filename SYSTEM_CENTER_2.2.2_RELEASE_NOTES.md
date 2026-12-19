# System Center 2.2.2

## Graphics hardware inventory
- Added read-only Windows display-class registry discovery for installed display adapters.
- Reports adapter name, inferred vendor (NVIDIA / AMD / Intel / other), and driver version where Windows exposes it.
- The Graphics workspace now distinguishes adapter identification from live telemetry capability.
- NVIDIA live utilization, temperature, and VRAM continue to use `nvidia-smi` when available.
- AMD / Intel adapters are identified, but their live utilization and temperature are not represented as available until a supported telemetry provider is implemented.
- No generic hardware temperature is fabricated. Windows does not expose a universal temperature API for every CPU, GPU, or motherboard sensor.

## Wi-Fi scanner process safety
- The 12-second scan timeout and caller cancellation now terminate the `netsh.exe` process tree and wait for process exit.
- Prevents a timed-out or cancelled WLAN scan from leaving a child process running in the background.

## Explicitly not included
- Per-process network byte totals / MB/s: still not implemented. The existing application table reports TCP/UDP connection counts only. A production implementation requires ETW/WFP flow accounting with lifecycle-safe trace-session ownership and aggregation.
- AMD / Intel live GPU utilization and temperature: not implemented in this release; inventory is now visible and the capability gap is explicit.
- CPU / motherboard sensor temperatures: not implemented; requires a validated sensor provider and hardware-specific fallback handling.

## Compatibility
- Module ID remains `system-monitor`.
- Assembly remains `ZSystemMonitor.dll`.
- Target remains .NET 8 Windows / WPF.
