# Publisher Studio — merged module inventory and scan fix

Base: Z Multi Tool 6.1.84. This update improves Publisher Studio source/package discovery, reports the exact legacy-to-current mappings, and fixes the Media Center source manifest type. It does not change signing keys, installed module data, or marketplace releases.

## Build
Extract the complete source ZIP to a new folder, launch `ZMT.bat`, use option 6 to publish a replacement Publisher Studio EXE (or option 5 to run it from source). Start the Publisher Studio build from this same source folder. Select this source root and click Scan modules. The dropdown lists the ten active modules plus the All active modules option. The scan log now names each of the four retained legacy manifests and the replacement that contains its functionality. Bulk publish > Scan Packages also identifies excluded legacy packages instead of only reporting a hidden count. Select one current version per active module.

| Retired ID | Current replacement | Minimum merged version |
| --- | --- | --- |
| emulator | gaming-hub | 2.0.0 |
| game-server-manager | gaming-hub | 2.0.0 |
| image-studio | media-converter-studio | 2.0.0 |
| process-commander | system-monitor | 2.0.0 |
| media-downloader | media-player | 3.0.0 |

Normal build-all excludes retired standalone IDs. The Emulator and Game Server Manager source folders remain because Gaming Center links their implementation files; Process Commander source remains because System Center links its process-management files. Image Studio had no independent engine beyond the shared conversion engine, and its image workflows are available in Conversion Studio. Media Downloader source is now nested under `Modules/MediaCenter/Downloader` and compiled into the Media Center assembly; it no longer has its own manifest. Explicit command-line legacy builds remain available for rollback where their project files are retained, but Publisher Studio cannot publish or add retired/pre-merge packages to the native catalog. The local cleanup and remote release inventory intentionally retain legacy entries for manual backup and recovery.

## Clean existing online marketplace listings
1. Publish and catalog the stable merged replacements using the same publisher ID as the old listings. Do not republish already-published identical versions unnecessarily.
2. Open Publisher Studio > Repository > Unlist merged standalone modules. Review the listed IDs and repository; enter the exact confirmation phrase shown.
3. Only eligible retired IDs owned by the selected publisher with a stable merged replacement in the catalog are removed. The original index is saved in RepositoryBackups and the update uses the existing remote SHA conflict guard. No GitHub releases or tags are deleted. The action requires GitHub access and does not verify every replacement asset again; the stable catalog entry is the eligibility criterion.
4. Refresh the marketplace on the client. Old locally installed packages must be uninstalled separately after verifying replacement operation. Back up module data first and do not delete legacy module-data directories: merged modules reuse them.

## Validation
Twelve focused Python scripts passed (source-level checks and the existing Python SQLite fixture). The PublisherCoreTests C# suite includes retirement ID, pre-merge version, stable replacement and publisher-ownership cases, but could not be executed because no .NET SDK is installed in the environment. No live repository was accessed or changed. Windows UI and publisher compilation require local verification.
