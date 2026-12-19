from pathlib import Path
import xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]
m=(r/'ZMultiTool/MainWindow.xaml.cs').read_text();x=(r/'ZMultiTool/MainWindow.xaml').read_text();a=(r/'ZMultiTool/App.xaml').read_text();u=(r/'ZMultiTool/OnlineMarketplaceWindow.cs').read_text();store=(r/'ZMultiTool/OnlineMarketplaceWindow.Storefront.cs').read_text();core=(r/'ZMultiTool/OnlineMarketplace.cs').read_text();n=(r/'ZMultiTool/NativeModules.cs').read_text()
for token in ['OfficialCatalogUrl','RepairCatalogSource()','AutoRefreshCatalog()','RefreshCatalogCoreAsync','activeCatalogRefresh is {IsCompleted:false}', 'lastCatalogAttempt','lastCatalogLoad','TryCatalogUri','Uri.UriSchemeHttps','candidate.UserInfo.Length==0','ResetOfficialMarketplace','NoCache=true','UpdateMarketplaceConnection','ApplyCatalog(prepared,json,"Remote index",true)']:
    assert token in m,token
assert 'if(App.SafeMode||workspaceClosing||loading' in m
assert 'await RefreshCatalogAsync(SourceBox.Text,false)' in m
assert 'onlineWindow.SelectModule(id)' in m
for name in ['MarketplaceConnectionPanel','MarketplaceConnectionStatus','MarketplaceResetButton','MarketplaceApplyButton']:
    assert f'x:Name="{name}"' in x and name in m
assert 'ElementName=SourceBox, Mode=TwoWay' in x
assert 'ResetOfficialMarketplace' in x and 'CardSubtitle' in x and 'ToolTip="{Binding Description}"' in x
assert 'DisplayVersion=installedVersion.ToString()' in n
assert 'install.IsEnabled=job==null&&inventoryReady&&!downgrade' in u and 'Trust & install…' in u
assert 'if(!Trust())return;' in u and 'online.ResolvePin(r)?.Publisher!=r.Publisher' in u
assert u.index('if(!Trust())return;')<u.index('await online.Install(r,reporter,job.Token)')
assert 'publisher PUBLIC key' in u and 'independent trusted channel' in u
assert 'Verify(r,pin,File.ReadAllText' in core and 'ResolvePin(r)!=pin' in core
assert 'PART_Popup' in a and 'TargetType="ComboBoxItem"' in a and 'PublisherSelected' not in a
assert 'artworkChoice.Visibility=loadArt.Visibility' in store
ET.fromstring(a);ET.fromstring(x)
print('PASS: official URL repair, refresh single-flight, connection panel, version display, dark selectors, guided trust and unchanged verification markers (static only).')
