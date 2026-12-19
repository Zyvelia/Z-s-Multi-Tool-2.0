# Media Center 3.8.0 — source consolidation

- Consolidated the former `Modules/MediaCenter` and `Modules/MediaCenter/Downloader` source trees under `Modules/MediaCenter`.
- Kept the single native module identity `media-player`, display name `Media Center`, and assembly entry `ZMediaCenter.dll`.
- Renamed the project, assembly, and C# namespace from `ZMediaPlayer` to `ZMediaCenter`; updated the host loader, package registry, manifests, build script, resource names, and regression fixtures.
- Moved downloader implementation files into `Modules/MediaCenter/Downloader`.
- Removed the obsolete standalone downloader project and its duplicate module manifest.
- Updated the Media Center project to compile the downloader source as part of the same assembly and preserve its embedded remote dashboard resources.
- Updated build and test project source paths to the consolidated tree.
- Raised the Media Center module version to `3.8.0`.
- Kept existing downloader and player data roots separate (`module-data/media-downloader` and `module-data/media-player`) to avoid breaking existing user data during this source/package merge.
- Retained the internal downloader component/session bridge so downloads remain accessible inside Media Center.

## Validation

- All project XML and module manifest JSON files parse successfully.
- All explicit project include paths resolve.
- No references to the deleted source folder paths remain.
- A .NET build and test run could not be performed in this environment because the .NET SDK is not installed. Run `Build_ZMods.ps1 -Module media-player` on the Windows development machine to compile and package the unified module.
