import json
from pathlib import Path

root = Path(__file__).resolve().parents[1]
module = root / "Modules" / "GamingHub"
manifest = json.loads((module / "manifest.json").read_text(encoding="utf-8"))
assert manifest["id"] == "gaming-hub"
assert manifest["version"] == "2.4.1"
assert (module / "ZGamingHub.csproj").read_text(encoding="utf-8").find("<Version>2.4.1</Version>") >= 0
core = (module / "LibraryCore.cs").read_text(encoding="utf-8")
suite = (module / "GamingSuiteWindow.cs").read_text(encoding="utf-8")
window = (module / "GamingWindow.cs").read_text(encoding="utf-8")
for field in ("CompletionStatus", "CompletionPercent", "ConfigProfiles", "PerformanceHistory", "Benchmarks", "Graphics"):
    assert field in core, field
for feature in ("Smart Gaming Library", "Game Profile", "Wishlist & Watchlist", "Completion Tracker", "Game Config Manager", "Dependency Checker", "Performance History", "Benchmark Center", "Graphics Settings Advisor"):
    assert feature in suite, feature
for tab in ("Smart Library", "Game Profile", "Wishlist", "Completion", "Config Manager", "Dependencies", "Performance", "Benchmarks", "Graphics Advisor"):
    assert f'BuildTab("{tab}"' in suite, tab
assert "Backlog" in window and "Completed" in window and "In progress" in window
assert "20-second process benchmark" in (root / "GAMING_HUB_2.4.0_GAMING_INTELLIGENCE_SUITE.md").read_text(encoding="utf-8")
assert "does not claim to measure in-game FPS" in suite
assert "Save config file (create backup first)" in suite
assert "config-backups" in suite
assert "Watchlist" in suite and "Open store page" in suite
assert "Completion progress" in (module / "LibraryPresentation.cs").read_text(encoding="utf-8")
print("Gaming Hub 2.4.1 static checks passed")
