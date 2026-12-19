from pathlib import Path
r=Path(__file__).resolve().parents[1]/"ZMultiTool"
m=(r/"MainWindow.xaml.cs").read_text(); x=(r/"MainWindow.xaml").read_text(); w=(r/"MainWindow.WorkspaceLayouts.cs").read_text(); f=(r/"MainWindow.Release.cs").read_text()
for old in ("ShowDemo", "DemoCheck", "Preview tool", "sample cards", "Concat(samples)", "ClonePreviewEntry", "RestorePreview"):
    assert old not in m+x+w+f, old
assert "var workspace=actual.ToList(); workspaceInventory=workspace;" in m
assert "favorites?actual.Where" in m and 'installed=page is "Installed" or "Catalog"' in m
assert 'native.Installed());' in w
assert 'OnlineMarketplace.Parse(json)' in m and 'Where(m=>releaseIds.Contains(m.Id))' in m
assert 'else ClearCatalog();' in m and 'Cached catalog ignored' in m
assert 'catalog.preview.json' not in (r/"ZMultiTool.csproj").read_text()
for name,handler in (("EmptyMarketplace","Navigate"),("EmptyManage","ManageZMods"),("EmptyRefresh","LoadRemote")):
    assert f'x:Name="{name}"' in x and f'Click="{handler}"' in x and name in m
assert 'x:Name="MarketplaceRefreshButton"' in x and 'OnlineButton.Visibility=MarketplaceRefreshButton.Visibility' in m
assert 'No modules installed yet' in m and 'Safe mode is active' in m
assert 'AppearancePreview.ItemsSource=new[]{themeExample}' in m and 'IsHitTestVisible="False"' in x
print("PASS: installed-only workspace, tools and favorites; native index filtering; empty state actions; isolated theme preview (static).")
