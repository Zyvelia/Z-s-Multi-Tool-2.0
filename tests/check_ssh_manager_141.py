from pathlib import Path
import json

root = Path(__file__).resolve().parents[1]
module = root / "Modules" / "SshManager"
manifest = json.loads((module / "manifest.json").read_text(encoding="utf-8"))
project = (module / "ZSshManager.csproj").read_text(encoding="utf-8")
window = (module / "SshManagerWindow.cs").read_text(encoding="utf-8")
profile = (module / "HostProfile.cs").read_text(encoding="utf-8")
editor = (module / "HostEditorWindow.cs").read_text(encoding="utf-8")
key_manager = (module / "SshKeyManagerWindow.cs").read_text(encoding="utf-8")

assert manifest["version"] == "1.6.0"
assert "<Version>1.6.0</Version>" in project
assert 'PackageReference Include="SshNet.Agent" Version="2026.0.0"' in project
assert "SshNet.Agent.dll" in manifest["dependencies"]
for token in ("JumpHostId", "UseAgent"):
    assert token in profile
for token in ("CONNECT THROUGH (OPTIONAL JUMP HOST)", "Use Windows OpenSSH Agent / Pageant", "JumpHostId = selectedJump?.Id", "UseAgent = useAgent.IsChecked == true"):
    assert token in editor
for token in ("CreateAgentSshClient", "new SshAgent()", "new Pageant()", "RequestIdentities()", "ForwardedPortLocal", "BoundPort", "ConfigureHostKeyVerification", "JumpForward"):
    assert token in window, f"advanced SSH connection support missing: {token}"
for token in ("RSA.Create(3072)", "ExportEncryptedPkcs8PrivateKeyPem", "Aes256Cbc", "BuildOpenSshPublicKey", "ssh-rsa"):
    assert token in key_manager, f"SSH key generation missing: {token}"
sftp = (module / "SftpBrowserWindow.cs").read_text(encoding="utf-8")
vault = (module / "CredentialVault.cs").read_text(encoding="utf-8")
assert "TryAutoReconnect" in window and "maxAttempts = 3" in window
assert "AutoReconnect=string.IsNullOrWhiteSpace(profile.JumpHostId)" in window
assert "new PrivateKeyAuthenticationMethod(profile.Username, identities)" in window
assert "new ForwardedPortLocal" in window and "SftpBrowserWindow(ownedClient, profile" in window
assert "ProtectedData.Protect" in vault and "ProtectedData.Unprotect" in vault
assert "System.Security.Cryptography.ProtectedData" in project
assert "onClosed?.Invoke()" in sftp
assert "CryptographicOperations.FixedTimeEquals" in window
print("Z SSH Manager 1.6.0 reconnect, SFTP routing and vault checks passed")
