from pathlib import Path
import json

root = Path(__file__).resolve().parents[1]
module = root / "Modules" / "SshManager"
manifest = json.loads((module / "manifest.json").read_text(encoding="utf-8"))
project = (module / "ZSshManager.csproj").read_text(encoding="utf-8")
window = (module / "SshManagerWindow.cs").read_text(encoding="utf-8")
profile = (module / "HostProfile.cs").read_text(encoding="utf-8")
store = (module / "HostStore.cs").read_text(encoding="utf-8")
editor = (module / "HostEditorWindow.cs").read_text(encoding="utf-8")

assert manifest["id"] == "ssh-manager"
assert manifest["version"] == "1.6.0"
assert "<Version>1.6.0</Version>" in project
for token in ("groupFilter", "RefreshGroupFilter", "All groups", "ReconnectSelected", "ConnectProfile", "DuplicateHost"):
    assert token in window, f"connection manager feature missing: {token}"
for token in ("HostFingerprint", "KeyFile", "Group", "LastConnectedUtc"):
    assert token in profile, f"saved host profile field missing: {token}"
for token in ("JsonSerializer.Deserialize", "JsonSerializer.Serialize", "File.Move(temp, path, true)"):
    assert token in store, f"profile persistence behavior missing: {token}"
assert "Browse for key" in editor and "Save connection" in editor
assert "HostKeyReceived" in window and "CryptographicOperations.FixedTimeEquals" in window
assert "Delete saved connection" in window
print("Z SSH Manager 1.6.0 connection manager checks passed")
