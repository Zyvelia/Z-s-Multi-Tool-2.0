# Z SSH Manager 1.2.0

## Added
- SFTP browser with remote directory navigation, multi-file upload, file download, folder creation and remote delete operations.
- Remote server information view for Linux and Windows OpenSSH targets.
- Local SSH port forwarding with active tunnel list and stop controls.
- Favorite host profiles and favorite-first sorting.
- Server overview keeps IP addresses, routes and adapter identifiers hidden until the user explicitly reveals private network details.
- Host profile OS hint and notes fields.
- Terminal Ctrl+C interrupt, Ctrl+L output clear and per-session close controls.
- Updated SSH.NET to 2026.0.1 and included its .NET 8 runtime dependencies in the package manifest.

## Security and behavior
- Private network identifiers are hidden by default in server diagnostics and only displayed after an explicit reveal action.
- Passwords and key passphrases are prompted at connection time and are not persisted in host profiles.
- First-use server host keys require explicit confirmation; later connections require a matching SHA-256 fingerprint.
- SFTP and port forwarding use the same verified SSH server identity model.
- Active tunnels are stopped when their parent SSH session closes.

## Known limitations
- The terminal is a basic shell stream view, not a full VT/ANSI terminal emulator. Full-screen terminal applications may not render correctly.
- SFTP currently supports individual file transfers and basic directory operations, not recursive directory synchronization, remote file editing or chmod/permission editing.
- Port forwarding currently supports local-to-remote forwarding only.
- A full .NET build must be run on Windows with the .NET 8 Windows Desktop SDK; this build environment does not contain the .NET SDK.
