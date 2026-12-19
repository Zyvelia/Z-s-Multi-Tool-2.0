# Z SSH Manager 1.3.0 — Terminal Improvements

## Added
- Replaced the plain terminal output TextBox with a read-only RichTextBox renderer.
- Added incremental ANSI SGR color parsing for standard, bright, 256-color and 24-bit RGB foreground/background colors.
- Added bold/reset ANSI text styling.
- Added command history navigation with Up and Down arrows.
- Added terminal font-size controls and a visible clear-output action.
- Added incremental UTF-8 decoding so multi-byte characters split across SSH read buffers are preserved.
- Added bounded terminal output retention to prevent unbounded document growth.

## Preserved
- Existing saved host profile format and LocalAppData storage location.
- Existing password/key prompt behavior.
- Existing SHA-256 SSH host fingerprint confirmation and matching behavior.
- Existing SFTP, server information and local port-forwarding entry points.
- Existing module ID, entry assembly, SDK and SSH.NET dependency.

## Known limitations
- This is an ANSI-colored shell-output renderer, not a complete VT/ANSI terminal emulator. Cursor addressing, alternate screen buffers, terminal resize negotiation, full-screen applications, and in-place carriage-return progress updates are not implemented yet.
- A Windows .NET 8 WPF build and live SSH integration test are still required.
