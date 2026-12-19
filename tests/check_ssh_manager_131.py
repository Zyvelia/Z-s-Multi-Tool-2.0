from pathlib import Path
import json

root = Path(__file__).resolve().parents[1]
module = root / "Modules" / "SshManager"
manifest = json.loads((module / "manifest.json").read_text(encoding="utf-8"))
project = (module / "ZSshManager.csproj").read_text(encoding="utf-8")
window = (module / "SshManagerWindow.cs").read_text(encoding="utf-8")
renderer = (module / "AnsiTerminalRenderer.cs").read_text(encoding="utf-8")

assert manifest["id"] == "ssh-manager"
assert manifest["version"] == "1.6.0"
assert manifest["entry"] == "ZSshManager.dll"
assert "<Version>1.6.0</Version>" in project
assert "SSH.NET" in project and "2026.0.1" in project
# Interactive PTY input replaces the old separate line-entry box.
assert "PreviewKeyDown" in window and "PreviewTextInput" in window
assert "SendTerminalBytes" in window and "SendTerminalText" in window
assert "ChangeWindowSize" in window and "ResizeTerminal" in window
assert "WriteLock" in window and "WaitAsync" in window
assert "CommandHistory" not in window and "required TextBox Input" not in window
for key in ('Key.Up', 'Key.Down', 'Key.Left', 'Key.Right', 'Key.Back', 'Key.Enter', 'Key.Delete', 'Key.Home', 'Key.End'):
    assert key in window, f"terminal key mapping missing: {key}"
assert "Clipboard.GetText()" in window
for token in ("ExecuteCsi", "EraseDisplay", "EraseLine", "InsertCharacters", "DeleteCharacters", "ScrollUp", "ScrollDown", "savedRow", "case 'H'", "case 'A'", "case 'K'", "case 'J'"):
    assert token in renderer, f"VT terminal support missing: {token}"
# Existing security and integration behavior must remain.
for token in ("HostKeyReceived", "SHA256:", "CryptographicOperations.FixedTimeEquals", "OpenSftpSelected", "OpenPortForwarding"):
    assert token in window, f"Existing SSH behavior missing: {token}"
assert (module / "HostProfile.cs").exists()
assert (module / "HostStore.cs").exists()
print("Z SSH Manager 1.6.0 static checks passed")
