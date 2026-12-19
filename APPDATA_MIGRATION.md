# Z Multi Tool 6.1.1 — application data migration

## Locations
- Active: `%LOCALAPPDATA%\ZMultiTool`
- Original retained backup: `%LOCALAPPDATA%\ZsMultiTool.CSharp.Preview.pre-migration-backup`
- Compatibility junction: `%LOCALAPPDATA%\ZsMultiTool.CSharp.Preview` points to the active root. It is not a second live copy. Do not delete its contents; that deletes active data.
- Publisher Studio remains `%LOCALAPPDATA%\ZPublisherStudio`.

## Upgrade
Close ZMT and any module/standalone helpers. Make an independent backup of important data. Rebuild the client (ZMT.bat option 3), run it once, and verify Settings' data path, installed modules and saved data. On first startup, the app copies regular files into a uniquely named staging directory, compares SHA-256 hashes, retains the original directory as a backup, promotes the staged copy, and creates a Windows directory junction at the old location. The original directory is never overwritten. It requires enough free space for another full copy and may take time for large libraries. The backup retains its original permissions; the new copy inherits the destination's filesystem permissions. The app refuses to follow reparse points within the old data tree. If both data directories independently exist, migration stops rather than merges. Close all processes before resolving conflicts; do not delete either directory. If a failed copy leaves a staging folder, keep it until the data is verified. If interrupted after retaining the old folder but before promoting the copy, the next run restores the original name and retries; if promotion succeeded but the junction failed, startup retries the junction. Windows PowerShell and a filesystem supporting directory junctions are required.

Rebuild Publisher Studio (option 5) to update package validation. Build/sign/install the affected module updates below. New packages require host 6.1.1. Previously installed packages remain on disk; the junction provides a compatibility route, but legacy modules with link-rejection checks (especially media handoff) may refuse old paths until updated. Saved absolute paths referring to the legacy directory continue to resolve through the junction; security-sensitive path validators may still reject them. Re-select affected internal paths if required. External media, downloads, ROMs and other user folders are not moved. The older host is not a supported downgrade after migration. To roll back, close all ZMT processes and restore from an independent backup or the retained original; do not delete a junction's contents and do not overwrite newly changed data. The retained backup is not updated after migration.

| Module | Old | New |
|---|---|---|
| ai-chat | 1.1.0 | 1.1.1 |
| application-manager | 1.2.0 | 1.2.1 |
| emulator | 2.0.1 | 2.0.2 |
| game-server-manager | 1.2.1 | 1.2.2 |
| gaming-hub | 1.4.2 | 1.4.3 |
| media-downloader | 3.1.1 | 3.1.2 |
| media-player | 2.8.3 | 2.8.4 |
| notes | 1.3.0 | 1.3.1 |
| process-commander | 1.2.0 | 1.2.1 |
| quick-send | 1.1.0 | 1.1.1 |
| secure-vault | 1.2.0 | 1.2.1 |

Build all affected packages with `powershell -NoProfile -ExecutionPolicy Bypass -File .\Build_ZMods.ps1 -Module all` (or select each affected module). The remaining modules do not need updates. Verify on a disposable Windows profile: new install, existing profile, installed packages, media handoff, vault unlock, SQLite data, saved settings, interrupted migration, insufficient space, independent folder conflict and retry. Do not use your only copy of production data for tests.

Static checks do not establish Windows runtime correctness. Windows build and actual migration need verification.

## Organized host storage (included in this 6.1.1 build)
After the root migration, the host relocates recognized loose files into `settings`, `appearance`, `cache` and `security`. Existing `.previous` and `.bak` companions are moved alongside them. Moves do not overwrite a destination; all known conflicts are checked before moving anything. If interrupted, rerunning resumes remaining moves. Unknown files and temporary artifacts are left untouched. The existing `native-modules`, `module-data`, `logs`, `live-exchange` and `data-recovery` paths remain compatible. Module-specific databases, vaults, cache files and saved absolute paths are not reorganized inside their module folders. Existing module data is not automatically deleted. The Settings page offers shortcuts to each storage category. Do not downgrade to a pre-layout host without restoring a compatible backup; it may create new loose settings at the root. The security directory is an organizational category, not an additional encryption boundary; existing DPAPI encryption is preserved.
