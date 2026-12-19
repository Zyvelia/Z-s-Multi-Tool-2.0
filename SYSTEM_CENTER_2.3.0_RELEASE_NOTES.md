# System Center 2.3.0 — Per-application network traffic

## Added
- Kernel TCP/IP ETW collector using Microsoft.Diagnostics.Tracing.TraceEvent.
- Per-process receive and send byte-rate measurements, grouped by the PID reported by the ETW event.
- Cumulative captured bytes since the collector started.
- Collector starts only while Network Studio is actively sampled and stops when System Center is disposed.
- Bounded display of the 100 highest-traffic processes.
- Explicit status reporting when ETW capture is unavailable or requires Administrator privileges.

## Measurement and permission notes
- The collector measures TCP/IP kernel events, not a per-process network interface byte counter. It does not claim to account for every possible traffic path (for example, non-TCP/IP traffic or traffic whose ownership is not attributed by the provider).
- Kernel ETW session creation generally requires elevated privileges. Run ZMT as Administrator to enable collection. Without access, the table remains empty and reports the reason; it does not substitute connection counts or adapter-wide rates.
- The first sample establishes a baseline. Rates appear on the following sample.
- Build and live ETW validation must be performed on Windows with the .NET 8 SDK and the TraceEvent NuGet dependency restored. This environment cannot run that Windows build.
