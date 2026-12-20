# Z Multi Tool — ZyVelia v6.1.84

[Download Windows x64 with all 11 modules](https://github.com/Zyvelia/Z-s-Multi-Tool-2.0/archive/refs/heads/zyvelia-win-x64.zip)

Extract the entire download to a fresh folder. Run `Extract.bat` once to combine the files, verify the SHA-256 checksum and extract the Windows client. Open `ZMT-Windows/ZMultiTool.exe`. Requires .NET 8 Desktop Runtime x64 and WebView2.

Choose **Manage modules** and **+ Import .zmod** to install individual packages from `Packages`. For an existing module choose **Import local package / repair**. Custom builds are unsigned and keep their original version numbers.

Gaming Center includes emulation and dedicated servers. System Center includes process management. Conversion Studio includes image editing. Media Center includes downloads. Previous standalone installations are ignored and existing data paths are retained.

For source builds, run `ZMT.bat` and choose 10 to publish and launch or 2 then Enter to build all modules.

## Earlier release notes

Gaming Center 2.2.0 adds named ordered mod profiles, profile switching and vanilla (ZMT-managed overlays only), conflict inspection and explicit ZIP layouts for game-root, Skyrim Data-relative and Minecraft top-level JAR payloads. Select the actual game/instance root; layouts do not detect games or install loaders. The existing protected-folder guard excludes default AppData Minecraft installations; use a registered custom local instance outside protected folders. Profile switches preflight hashes, backups and target paths and hold the existing store lock; a failed multi-mod switch can leave a partial state and requires reviewing/recovering the affected mod before retrying. Reordering is installation order for new overlays, not plugin load order or conflict precedence. ZIP only, no external mod loader, RAR/7Z, or automatic launching. Rebuild host and gaming-hub-2.2.0.zmod.

Gaming Center 2.1.0 introduced Mod Manager (Mods button): select a registered PC game folder, import a ZIP with paths relative to that folder, inspect targets, enable and disable/recover. ZIP only; no scripts or installers are executed. Existing originals are hashed and backed up before deployment, journaled recovery refuses unknown external changes, and overlapping active overlays are blocked. Close games and launchers first; process detection is best effort. Archive cap 10,000 entries / 8 GiB expanded. Empty directories and backups remain after disabling; file contents, not original ACLs/timestamps, are restored. Historical foundation; see 2.2.0 above for current capabilities.

Application Manager 2.6.0 adds opt-in background checks while ZMT runs, including minimized and with its tab closed, plus normal-startup activation when enabled. Daily local-time maintenance windows (including midnight crossing), idle gating and fullscreen/protected-process checks are evaluated before scheduled checks and before each automatic upgrade. Existing per-ID policies and session-only explicit automatic approval remain. No tray host, Windows service, automatic reboot request or forced installer termination. Rebuild the host and application-manager-2.6.0.zmod.

Application Manager 2.5.0 adds Collection review: choose a saved profile, check recognizable WinGet/Store inventory, filter detected/not-detected/policy-blocked entries, and queue selected unconfirmed installs for manual approval. Exact ID/source matching only; a missing match is not proof of absence. Five-minute snapshot expiration and invalidation on new operations, current policy recheck, pending queue deduplication, and existing no-upgrade installation paths protect deployment. Copy or merge WinGet entries into other profiles; existing entries retained. Existing JSON and mixed .zrestore exports are accessible here. Custom installers remain in Mixed profiles; no automatic custom detection or copying. Rebuild application-manager-2.5.0.zmod.

Application Manager 2.4.0 adds Leftover recovery. Select an installed app, open Leftover recovery, and Track selected app before uninstalling normally. Scan after uninstall; optional exact-name discovery is read-only. Tracked exact-name user AppData folders may be manually quarantined if no fresh inventory match remains. ProgramData/Program Files matches are report-only. Reparse points, conflicting registered apps, changed size/count, and cross-drive moves are refused. The journal is written before a same-volume folder move; restore never overwrites. No automatic or permanent deletion, registry edits, service cleanup, or space reclamation is provided. Quarantine retains bytes on the same drive. Inventory/name matches are heuristic and may miss portable or unregistered apps; review data and close related processes. Rebuild application-manager-2.4.0.zmod.

Application Manager 2.3.0 adds persistent local freeze, date-based hold and exact-version policies, explicit exact updates, and independent native WinGet pin list/add/remove commands. Open Update Center → Version policies. Expired holds become manual; native pins never expire automatically or get overridden by ZMT. Native commands require a compatible WinGet version. Cached installers are conservatively blocked for local pins. Custom installers, dependencies and external/self-updaters are outside local policy scope. Rebuild application-manager-2.3.0.zmod.

Secure Vault 2.1.2 adds a UTC-aligned animated TOTP expiry ring with violet, amber and red states; respects animation quality and Windows reduced motion. It clears on privacy, lock, hidden/minimized workspace and entry changes. Existing TOTP generation, clipboard guards and encrypted vault format are unchanged. Install secure-vault-2.1.2.zmod.

Media Center 3.6.8: click Shuffle to choose Off, Classic, Smart (default preference), Full rotation, Artist balanced, Discovery or Favorites mix. Modes use the active playback queue; Full rotation and adaptive modes avoid repeating queue entries until exhausted. Classic can revisit entries with repeat all or manual Next. Smart uses saved last-played dates, Discovery uses play counts, Favorites mix weights favorites, and Artist balanced prefers a different known artist. Play Next and actual Previous/forward history remain supported. Mode and playback history use existing library/session persistence. Crossfade uses the same policy. Metadata is updated after successful playback; no mobile update is required.


Media Center 3.6.7 replaces visible track pagination with automatic bounded scrolling (200-track batches, up to 600 rows), restores recent per-view scroll anchors during the session, and includes retry/jump actions in View / columns. Group card galleries retain their existing paging. Multi-select remains scoped to the loaded window.

Windows C# / WPF desktop application. Mobile music browsing update: server-side sorting, artist/album/folder groups, and pagination without the former 20,000 offset ceiling. Media Center 3.6.3 fixes watcher right-click menu theme chrome. Media Center 3.6.4 improves playback bar spacing and preserves requested leveling/crossfade on supported audio through WASAPI by default. Explicit bypass remains optional. RC3 video leveling is still unsupported. Media Center 3.6.5 introduces the Neon Glide seek slider with a theme-aware gradient and hover feedback, and removes only the bottom cover thumbnail. Media Center 3.6.6 adds a subtle animated highlight confined to the filled seek track, active only during visible playback, with reduced-motion and drag safeguards. Rebuild and install media-player-3.6.8.zmod. The seek fill shows actual playback position; no estimated buffering layer is displayed.

## v6.1.82 — Notes Global Search (Notes 2.7.0)

- Added a dedicated **Search all** workspace in Notes; existing Library search operators and local Find/Replace remain available.
- Searches current notes (title, body, folder and tags), Kanban tasks (including descriptions, subtasks, tags, priority and completion state), calendar event titles/descriptions/categories, code snippets (including source code), and active or archived attachments.
- Added optional content-type, date-range, task-priority, snippet-language and snippet-favorite filters.
- Added relevance ordering plus newest-first and oldest-first sorting; results are capped at 500 for responsive display.
- Added a separate History & drafts scope for recoverable drafts and recent note revisions (up to the latest 50 notes, with the journal's per-note history cap).
- Search results can open the source note, board, calendar date, snippet search, attachment export, or recovery/history workspace.
- Search is local-only. It does not execute snippet code, open attachments automatically, or modify source records.

## Z SSH Manager 1.2.0

A native optional module for saved SSH host profiles and remote administration. Profiles include a display label, hostname/IP, port, username, group, OS hint, notes, favorite state, optional private-key path, accepted SSH server fingerprint and last-connected time. Passwords and key passphrases are requested at connection time and are not persisted. First-use host fingerprints require explicit confirmation; subsequent connections require an exact fingerprint match.

Version 1.0.0 introduced saved profiles and concurrent terminal sessions. Version 1.1.0 added an SFTP browser for directory navigation, multi-file upload, file download, folder creation and remote file/folder deletion, plus remote host/OS/uptime/memory/storage diagnostics. Version 1.2.0 adds local SSH port forwarding with active tunnel tracking and stop controls, plus favorite host sorting. Server overview hides IP addresses, routes and adapter identifiers until the user explicitly reveals private network details. Terminal sessions support command entry, streamed output, Ctrl+C interrupt, Ctrl+L output clear and independent tabs. The terminal is a basic SSH shell view, not a full VT/ANSI terminal emulator; interactive full-screen programs may not render correctly.

Host profiles are stored in `%LOCALAPPDATA%\ZMultiTool\ssh-manager\hosts.json`. Secrets are not stored in that file. Private-key files remain at their selected paths and should be protected with Windows account permissions. SFTP operations currently cover common file transfers and basic directory operations; recursive folder transfer, remote file editing and permission management are future work. Port forwarding currently supports local-to-remote tunnels through an active SSH session.

Build with `ZMT.bat` → option 2 (all modules) or build the `ssh-manager` module explicitly. Install `ssh-manager-1.2.0.zmod` through Manage ZMods / Publisher Studio. The module is auto-discovered by `Build_ZMods.ps1` from its manifest. It uses SSH.NET 2026.0.1 for current .NET 8 compatibility and security maintenance.

## Build and launch

Extract the complete ZIP to a short local Windows path (for example `C:\ZMT`). Install a compatible .NET SDK with the .NET 8 Windows target packs. For framework-dependent execution, install the .NET 8 Windows Desktop Runtime (x64). Run `ZMT.bat` and select:

| Option | Action |
| --- | --- |
| 1 (or Enter) | Build and open ZMT |
| 2 | Build native `.zmod` packages |
| 3 | Publish self-contained client EXE |
| 4 | Build public installer (Inno Setup 6 required) |
| 5 | Open Publisher Studio |
| 6 | Publish Publisher Studio EXE |
| 7 | Verify Windows builds and core tests |
| 8 | Launch in safe mode |
| 9 | Open crash logs |

Build new module packages when required and install them via Manage ZMods or the normal publishing workflow. For Connected Music, the latest Media Center (`media-player`) package should be installed; rebuild the host too. Older standalone components included for compatibility are not instructions to publish them separately.

For `NETSDK1047` or stale generated restore files, see [runtime restore troubleshooting](docs/RUNTIME_RESTORE_6158.md). Keep application data and signing keys intact when replacing a source folder.

## Mobile Link and music

1. Install the current mobile app (v2.8.8 or newer for music without an app-imposed download quota) from the [mobile repository builds](https://github.com/Zyvelia/MultiTool_Going_Moblie/actions).
2. Connect both devices to the same permitted Tailscale network. Open **Integrations > Mobile Link** on the desktop. Select the Tailscale adapter and start the connection (default TCP 8790). Use the validated MagicDNS hostname or IP fallback.
3. Create a native pairing QR. In the mobile app, open Mobile Link, choose Scan pairing QR and confirm pairing. Do not share the QR or expose the port publicly. Browser invitations are a separate optional Remote Hub feature (default 8785).
4. Standard music sharing is automatic for trusted phones unless explicitly disabled. Ensure Media Center is installed and Mobile Link is online. Open Music on mobile v2.8.10 or newer.
5. Download tracks for offline playback. Original audio and tags are retained; the server supplies embedded artwork as a display-sized JPEG. Mobile v2.8.8 removes the earlier total and per-track download quotas; actual free device storage still applies. Music sharing on the desktop is session-only; saved offline copies remain on the phone.

If Windows denies listener access, consult the scoped URL-reservation guidance in [Live Server](docs/LIVE_SERVER.md). This guide predates the Mobile Link name and is retained for protocol and HTTP.sys reference. Do not use a wildcard reservation or public port forwarding.

## Current reference guides

- [Mobile Link](docs/MOBILE_LINK_6159.md), [MagicDNS](docs/MAGICDNS_6156.md), [native pairing](docs/NATIVE_PAIRING_6157.md), [optional browser Remote Hub](docs/REMOTE_HUB_SETUP_6155.md). Historical versions in these guides are not the current release.
- [Live Server protocol](docs/LIVE_SERVER.md), [connection reliability](docs/LIVE_RELIABILITY.md), [AI access](docs/LIVE_AI.md).
- [Publisher Studio guide](PublisherStudio/PublishingGuide.md), [merged-module publisher fix](PUBLISHER_MERGED_MODULE_HOTFIX.md).
- [AppData migration](APPDATA_MIGRATION.md), [module migration hotfix](APPDATA_MODULE_HOTFIX.md), [Media Center recovery](MEDIA_CENTER_RECOVERY_6150.md).
- [Discord setup](DISCORD_SETUP_614.md), [Discord release verification](docs/DISCORD_STABLE_610.md).
- [Windows smoke test](tests/WINDOWS_SMOKE_TEST.md). Other documentation referenced by existing scripts and checks stays at its original path.

## Release history and documentation archive

The original Markdown files, including the previous README and release notes, are preserved byte-for-byte in the separate `ZMT_6.1.60_Documentation_Archive.zip`. Extract that archive separately to browse the original documentation tree or restore historical guides if needed. It is not needed to build the application.

## Validation and limitations

Documentation-only cleanup: ZIP integrity, original document recovery and byte-for-byte preservation of all non-Markdown entries were checked. Windows compilation and physical iPhone playback are not newly certified by this cleanup.

## 6.1.61 Mobile music permission diagnostics
Music connection shows separate server, provider, phone and session permissions. Enable music explicitly for a selected phone; the result is displayed next to the button. A single paired phone is automatically selected. No permission is granted automatically. Session sharing still resets on stop. Windows compilation and phone playback are unverified.

## 6.1.63 Automatic Mobile Link standard access
Trusted paired devices automatically get music status, streaming/downloads, PC music control, aggregate hardware readings, and read-only game/ROM/server catalogs. Existing devices are migrated once on server start; later device overrides persist. Uncheck Standard access before creating a QR to pair a restricted device. Standard session switches return on at each start; private Notes, Quick Send, AI and game/server execution requests remain explicit and their session switches start off. Secure Vault is not exposed. Media Center initializes in the background once if needed and installed; other module providers need to be loaded. No mobile rebuild is needed (2.8.8 recommended). Windows build and device connectivity require verification.

## v6.1.78 — Notes Kanban boards (2.3.0)
Open Notes → Boards (or use the workspace tool). Create boards and custom columns, drag cards or move with arrows, mark completed columns, edit priorities, deadlines, subtasks, tags, note links and local file references. Boards are saved separately in notes/kanban.json with atomic replacement and a previous-copy backup. File references do not copy or upload files. Calendar and mobile integration are deferred. Limits: 50 boards, 16 columns and 500 cards per board, 16 MiB total serialized storage.

## v6.1.79 — Notes Code Snippet Library (2.4.0)
Open Notes → Snippets or the workspace command. Create, edit, search, favorite, categorize, import UTF-8 source, export code, fill literal {{variable}} placeholders, compare previous code side by side and restore it as a new revision. Basic syntax coloring in preview, plain monospace editor. Code is never executed. Local snippets.json with atomic saves and .bak backup; no mobile sharing. Limits: 1,000 snippets, 100,000 characters per snippet, 20 code revisions each, 32 MiB serialized database.


## v6.1.80 — Notes Advanced Markdown Editor (2.5.0)

Notes adds a heading navigator, editable visual table grid with row/column controls, inline math styling for `\(…\)` and `$…$`, Mermaid flowchart preview for simple `A[Start] --> B[Finish]` connections, collapsible preview sections using `:::details Summary` … `:::`, HTML export, and print-to-PDF support through the Windows print dialog (choose Microsoft Print to PDF). Existing Markdown source remains the canonical editable content; diagrams and math are rendered in preview and do not execute code. Mermaid support is intentionally a lightweight flowchart subset, not the full Mermaid language. HTML export is a safe basic Markdown conversion and does not guarantee pixel-identical preview output. Rebuild host and notes-2.5.0.zmod.


## v6.1.81 — Notes Calendar Integration (Notes 2.6.0)

- Added a local calendar workspace with month, week and day views.
- Added event creation, editing and deletion with date/time, category and description.
- Added daily, weekly and monthly recurring events.
- Added links from calendar events to existing Notes documents.
- Displayed existing Kanban task deadlines on calendar dates without duplicating or migrating task data.
- Calendar data is stored separately in `calendar.json` with input validation, size limits and atomic replacement/backup behavior.
- Existing Notes documents, Kanban boards and task records remain in their existing storage formats.


## v6.1.83 — Notes Workspace Customization (Notes 2.8.0)

- Added workspace layout controls for library panel width and editor/preview split balance.
- Added configurable Notes accent color using validated HEX values.
- Added Writer, Research and Planner layout presets.
- Added locally saved custom workspace profiles (up to 12), including layout dimensions and accent color.
- Workspace profile and layout settings persist in the existing local Notes preferences file; note content, history and attachments are unchanged.
- Existing Notes search, calendar, Kanban, snippets and recovery features remain available.

Validation: static source/regression checks and ZIP integrity checks; .NET compilation requires a Windows .NET 8 SDK and is not asserted by this package.


## v6.1.84 — Notes Workspace Layout Editor (Notes 2.9.0)

- Added a workspace layout editor with side-by-side or stacked editor/preview arrangements.
- Added visibility controls for note properties and backlinks panels.
- Added toolbar customization: hide actions and reorder them with Move up / Move down controls.
- Toolbar order, visibility, panel preferences and editor arrangement persist in local Notes preferences.
- Preserved existing saved workspace profiles, search, calendar, Kanban, snippets, history and attachments.
