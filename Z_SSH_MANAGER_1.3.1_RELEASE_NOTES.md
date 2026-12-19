# Z SSH Manager 1.3.1 — Interactive Terminal Input and Resize

## Added
- Replaced the separate command-entry field with direct keyboard input to the existing SSH pseudo-terminal (PTY).
- Added printable Unicode text input and UTF-8 terminal writes.
- Added Enter, Backspace, Tab, Escape, arrow, Home/End, Insert/Delete and Page Up/Down terminal key sequences.
- Added Ctrl+C interrupt, Ctrl+D EOF, Ctrl+L clear-screen, and Ctrl+V clipboard paste. Ctrl+C copies selected terminal text when a selection exists.
- Added serialized SSH writes to prevent overlapping concurrent input/paste operations.
- Added terminal resize negotiation through SSH.NET `ShellStream.ChangeWindowSize`.
- Added basic carriage-return progress-line replacement, backspace handling and CSI erase-line (`K`) support to the output renderer.

## Preserved
- Existing host profile format and storage location.
- Existing password and private-key prompts.
- Existing SHA-256 host fingerprint confirmation and changed-key rejection.
- Existing SFTP, server information and port-forwarding entry points.
- Existing Z Multi Tool module ID, entry assembly, SDK and SSH.NET dependency.

## Validation
- Static source checks added in `tests/check_ssh_manager_131.py`.
- The Windows WPF build and live SSH PTY interaction test still require execution on a Windows machine with the .NET 8 SDK.

## Known limitations
- The output renderer is still not a complete VT terminal screen emulator. Cursor-addressed screen updates, alternate screen buffers, mouse reporting, terminal application compatibility and robust selection/copy behavior need a dedicated terminal control or a fuller VT screen model.
- Resize dimensions are estimated from the displayed font metrics and should be verified against real terminals.
