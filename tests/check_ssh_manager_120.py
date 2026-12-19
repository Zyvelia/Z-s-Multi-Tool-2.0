from pathlib import Path
import json

root = Path(__file__).resolve().parents[1]
module = root / "Modules" / "SshManager"
manifest = json.loads((module / "manifest.json").read_text(encoding="utf-8"))
assert manifest["id"] == "ssh-manager"
assert manifest["version"] == "1.6.0"
assert manifest["entry"] == "ZSshManager.dll"
assert "Renci.SshNet.dll" in manifest["dependencies"]
assert "BouncyCastle.Cryptography.dll" in manifest["dependencies"]
assert "Microsoft.Extensions.Logging.Abstractions.dll" in manifest["dependencies"]

required = {
    "SftpBrowserWindow.cs": ["UploadFile", "DownloadFile", "ListDirectory", "DeleteFile", "CreateDirectory"],
    "ServerInfoWindow.cs": ["REMOTE SERVER OVERVIEW", "Reveal private network details", "PRIVATE NETWORK DETAILS"],
    "PortForwardWindow.cs": ["ForwardedPortLocal", "Start tunnel", "Stop selected"],
    "SshManagerWindow.cs": ["OpenSftpSelected", "ShowServerInfo", "OpenPortForwarding", "ToggleFavorite", "HostKeyReceived", "SHA256:", "ip -brief link", "ip -brief address"],
    "HostProfile.cs": ["OperatingSystem", "Notes", "Favorite"],
}
for filename, tokens in required.items():
    text = (module / filename).read_text(encoding="utf-8")
    for token in tokens:
        assert token in text, f"{filename}: missing {token}"

builder = (root / "Build_ZMods.ps1").read_text(encoding="utf-8")
assert "foreach($folder in Get-ChildItem" in builder, "Build_ZMods must auto-discover optional module manifests"
assert "Version=\"2026.0.1\"" in (module / "ZSshManager.csproj").read_text(encoding="utf-8")
print("Z SSH Manager 1.6.0 baseline compatibility checks passed")
