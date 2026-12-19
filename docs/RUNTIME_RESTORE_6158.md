# ZMT 6.1.58 — Windows runtime restore hotfix

Fix NETSDK1047 for net8.0-windows/win-x64. The host project declares win-x64 early, before NuGet restore; framework-dependent debug and verification builds restore and build with identical explicit RID and SelfContained=false. Self-contained publish restores before clean, then publishes with SelfContained=true. The launcher uses the RID-specific executable path. Installer version synchronized. The mobile protocol, QR pairing, module versions, installed data and signing workflow are unchanged.

Run ZMT.bat, option 1 (or Enter). Option 8 uses the same corrected build path. .NET 8 Windows Desktop Runtime is needed for framework-dependent execution; publishing remains self-contained. SDK 10 can target .NET 8 if the needed reference/runtime packs are available.

If a restore fails, read the first NuGet error. If generated intermediates remain stale, close ZMT and remove only ZMultiTool/obj and ZModuleSdk/obj, then retry. No application data deletion is necessary.

Validation in delivery environment: static checks and archive integrity only; Windows SDK and PowerShell were unavailable. Run option 7 and test native QR pairing on Windows/iPhone.
