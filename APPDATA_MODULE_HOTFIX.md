# v6.1.2 — AppData module compatibility hotfix
The v6.1.1 source already changed the canonical root of eleven modules and the shared media handoff code. Rebuilding the client alone does not replace installed ZMod DLLs. An older Media Player DLL can still report a legacy junction path and block persistent saves. Rescanning in that state cannot be relied upon to persist.

This host update checks the validated manifest version and entry DLL assembly version before activation of the affected built-in modules. It displays an update-required message rather than running a known old build; packages remain visible and repairable. The legacy junction and link-rejection checks are unchanged. A version check is a compatibility gate, not a guarantee about arbitrary third-party binaries or saved user-configured paths. External paths and absolute paths persisted inside module data are not silently rewritten. No module data is removed, no package is automatically installed, and no signing key is accessed.

## Installation
1. Close ZMT, keep the migration backup, and back up important current data independently.
2. Build host (ZMT.bat option 3) and Publisher Studio (option 5).
3. Run `powershell -NoProfile -ExecutionPolicy Bypass -File .\Build_AppData_Modules.ps1` from the new source. If only Music is affected, build media-player first with Build_ZMods.ps1 -Module media-player.
4. Sign and update the packages through the existing trusted workflow. Do not delete module-data or uninstall to clean up. Restart ZMT; confirm installed versions and persistent saves after restart. Avoid rolling back the affected packages below the minimum versions.

| Module ID | Minimum migrated version |
|---|---|
| ai-chat | 1.1.1 |
| application-manager | 1.2.1 |
| emulator | 2.0.2 |
| game-server-manager | 1.2.2 |
| gaming-hub | 1.4.3 |
| media-downloader | 3.1.2 |
| media-player | 2.8.4 |
| notes | 1.3.1 |
| process-commander | 1.2.1 |
| quick-send | 1.1.1 |
| secure-vault | 1.2.1 |

The other four modules have no legacy AppData root in their source and do not require an update for this issue. The shared media handoff file is compiled into both Media Player and Media Downloader. Existing migrated package versions have not been incremented again, because the module source itself is unchanged. If the same version is installed but still reports the old root, inspect the actual package provenance and reinstall a freshly built, signed package. Do not disable reparse-point security.

## Validation
Static checks inspect every module source and manifest, check the activation guard and target list, and validate source package versions. Windows build, module loading, actual database persistence and migration remain unverified here. If a saved absolute path still points through the legacy junction, reselect its canonical location; retain original data and contact support before attempting manual database changes.
