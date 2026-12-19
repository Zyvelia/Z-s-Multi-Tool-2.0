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

assert manifest["version"] == "1.6.0"
assert "<Version>1.6.0</Version>" in project
for token in ("OpenNewTerminalTab", "forceNew: true", "CloseActiveTab", "CloseOtherTabs", "CloseAllTabs", "SplitActiveSessions(true)", "SplitActiveSessions(false)", "ClearSplit", "GridSplitter", "ApplySplitLayout"):
    assert token in window, f"terminal workspace feature missing: {token}"
assert "public required UIElement View { get; init; }" in window
assert "View=stack" in window
assert "s.Stop.Cancel()" in window
print("Z SSH Manager 1.6.0 feature checks passed")
