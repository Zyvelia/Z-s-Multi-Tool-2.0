from pathlib import Path
import json
import xml.etree.ElementTree as ET

root = Path(__file__).resolve().parents[1]
module = root / "Modules" / "SshManager"
manifest = json.loads((module / "manifest.json").read_text(encoding="utf-8"))
project_path = module / "ZSshManager.csproj"
project = project_path.read_text(encoding="utf-8")
ET.parse(project_path)
sftp = (module / "SftpBrowserWindow.cs").read_text(encoding="utf-8")
assert manifest["version"] == "1.6.0"
assert "<Version>1.6.0</Version>" in project
for token in ("PreviewAsync", "PreviewLimit = 1024 * 1024", "UploadFile", "DownloadFile", "ReportProgress", "RenameFile", "ChangePermissions", "GetAttributes", "RunOperationAsync", "SetBusy"):
    assert token in sftp, f"SFTP file manager feature missing: {token}"
assert "Owner ID:" in sftp and "Group ID:" in sftp
assert "The remote file grew beyond the 1 MB preview limit" in sftp
print("Z SSH Manager 1.6.0 SFTP file manager checks passed")
