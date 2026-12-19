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
for token in ("ScreenState", "SetAlternateScreen", "primaryScreen", "alternateScreen", "BracketedPasteEnabled", "inStringControl"):
    assert token in renderer, f"terminal compatibility feature missing: {token}"
for token in ("1049", "1047", "1048", "2004", "inStringControl", "SetAlternateScreen"):
    assert token in renderer, f"VT mode handling missing: {token}"
assert '"\\x1b[200~"' in window and '"\\x1b[201~"' in window
assert "HostKeyReceived" in window and "OpenSftpSelected" in window and "OpenPortForwarding" in window
print("Z SSH Manager 1.6.0 static checks passed")
