# Z SSH Manager 1.6.0

## SFTP file manager improvements
- Expanded the existing remote browser toolbar with Preview, Rename, Permissions, and Properties actions.
- Added bounded UTF-8 text previews for remote files up to 1 MB. Binary files and larger files are directed to Download instead of being rendered as text.
- Added upload and download progress reporting. Multi-file uploads show aggregate progress across the selected files.
- Added remote rename and octal permission changes, with validation before applying permissions.
- Added remote properties including path, type, size, modified time, permissions, owner ID, and group ID.
- Kept double-click directory navigation, path entry, upload, download, create folder, delete confirmation, and jump-host / SSH-agent connection setup.
- Serialized file-manager operations through a busy state so users cannot accidentally start overlapping SFTP operations on the same client.

## Validation and limitations
- Static feature checks, Python syntax compilation, project XML, manifest JSON, and ZIP integrity are checked in this environment.
- A Windows .NET 8 WPF build and live SFTP testing are still required; the .NET SDK/compiler is not available in this environment.
- Preview is text-only and limited to 1 MB. Image/document-specific previews, recursive directory transfers, transfer queueing/cancellation, and drag-and-drop are not part of this release.
