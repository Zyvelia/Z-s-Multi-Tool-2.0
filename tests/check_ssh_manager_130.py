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
assert "AnsiTerminalRenderer" in window
assert "RichTextBox" in window
assert "PreviewKeyDown" in window and "PreviewTextInput" in window
assert "Key.Up" in window and "Key.Down" in window and "SendTerminalBytes" in window
assert "GetDecoder()" in window or "Decoder Utf8Decoder" in window
for sgr in ("ApplySgr", "XtermColor", "Color.FromRgb", "ExecuteCsi", "EraseDisplay", "InsertCharacters"):
    assert sgr in renderer, f"ANSI renderer missing {sgr}"
# Existing security and integration behavior must remain in the upgraded module.
for token in ("HostKeyReceived", "SHA256:", "CryptographicOperations.FixedTimeEquals", "OpenSftpSelected", "OpenPortForwarding"):
    assert token in window, f"Existing SSH behavior missing {token}"
assert (module / "HostProfile.cs").exists()
assert (module / "HostStore.cs").exists()
print("Z SSH Manager 1.6.0 compatibility checks passed")
