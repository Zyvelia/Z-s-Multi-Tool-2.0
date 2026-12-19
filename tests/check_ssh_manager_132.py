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
assert "<Version>1.6.0</Version>" in project
assert "SSH.NET" in project and "2026.0.1" in project
for token in ("ExecuteCsi", "EraseDisplay", "EraseLine", "InsertCharacters", "DeleteCharacters", "ScrollUp", "ScrollDown", "ApplySgr", "XtermColor", "MaxScrollbackRows", "public void Resize"):
    assert token in renderer, f"VT renderer feature missing: {token}"
for token in ("PreviewKeyDown", "PreviewTextInput", "SendTerminalBytes", "ChangeWindowSize", "Renderer.Resize", "HostKeyReceived", "OpenSftpSelected", "OpenPortForwarding"):
    assert token in window, f"SSH integration missing: {token}"
print("Z SSH Manager 1.6.0 static checks passed")
