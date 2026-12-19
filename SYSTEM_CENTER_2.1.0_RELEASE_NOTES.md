# System Center 2.1.0

## Network Studio
- Promoted Network from the More tools menu to a first-class workspace tab.
- Added per-interface telemetry: adapter state/type/link speed, IPv4 addresses, gateway, DNS servers and receive/send rates.
- Added on-demand ping and DNS lookup diagnostics with bounded timeouts.
- Clarified that aggregate traffic can include VPN interfaces and that adapter totals are separate from aggregate totals.

## System Center workspace redesign
- Added direct navigation for Overview, Processes, Network, Graphics and Storage.
- Increased workspace spacing, card padding, control hit targets and heading hierarchy.
- Made the overview metric grid responsive to available width.
- Kept process management, profiles/rules, GPU probing, storage inspection, compact mode and CSV history export.

## Sampling and responsiveness
- Changed the default sampling interval from one second to two seconds; one- and five-second options remain available.
- Network adapter cards are rebuilt only when adapter identity/configuration changes; throughput labels update independently to reduce UI churn.
- Process enumeration remains limited to the Processes workspace. GPU telemetry remains opt-in and is refreshed on its slower cadence.
- Sampling still stops when the workspace is hidden/minimized or the management view is active.

## Compatibility
- Preserved module ID `system-monitor` and assembly name `ZSystemMonitor`.
- Bumped module version to 2.1.0.
