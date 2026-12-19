from pathlib import Path
import json
import xml.etree.ElementTree as ET

root = Path(__file__).resolve().parents[1]
module = root / "Modules" / "SshManager"
manifest = json.loads((module / "manifest.json").read_text(encoding="utf-8"))
project_path = module / "ZSshManager.csproj"
project = project_path.read_text(encoding="utf-8")
ET.parse(project_path)
window = (module / "SshManagerWindow.cs").read_text(encoding="utf-8")
sftp = (module / "SftpBrowserWindow.cs").read_text(encoding="utf-8")
vault = (module / "CredentialVault.cs").read_text(encoding="utf-8")

assert manifest["version"] == "1.6.0"
assert "<Version>1.6.0</Version>" in project
assert "System.Security.Cryptography.ProtectedData.dll" in manifest["dependencies"]
assert 'PackageReference Include="System.Security.Cryptography.ProtectedData" Version="8.0.0"' in project
for token in ("TryAutoReconnect", "maxAttempts = 3", "TimeSpan.FromSeconds(attempt * 2)", "AutoReconnect=string.IsNullOrWhiteSpace(profile.JumpHostId)"):
    assert token in window, f"automatic reconnect feature missing: {token}"
for token in ("ForwardedPortLocal", "PrivateKeyAuthenticationMethod(profile.Username, identities)", "ConfigureHostKeyVerification(client, profile)", "SftpBrowserWindow(ownedClient, profile"):
    assert token in window, f"SFTP advanced connection support missing: {token}"
assert "onClosed?.Invoke()" in sftp
for token in ("ProtectedData.Protect", "ProtectedData.Unprotect", "DataProtectionScope.CurrentUser"):
    assert token in vault, f"DPAPI vault support missing: {token}"
print("Z SSH Manager 1.6.0 feature checks passed")
