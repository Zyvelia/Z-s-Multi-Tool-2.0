from pathlib import Path
import json,xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];m=r/'Modules/AiChat'
manifest=json.loads((m/'manifest.json').read_text());assert manifest['id']=='ai-chat' and manifest['sdk']==1 and manifest['entry']=='ZAiChat.dll'
assert all((m/e.attrib['Include']).exists() for e in E.parse(m/'ZAiChat.csproj').iter('ProjectReference'))
loader=(r/'ZMultiTool/NativeModules.cs').read_text();assert 'ZAiChat.AiChatModule' in loader and 'App.SafeMode' in loader
core=(m/'ChatCore.cs').read_text();ui=(m/'ChatWindow.cs').read_text();assert all(s in core for s in ['AllowAutoRedirect=false','IsLoopback','ResponseHeadersRead','api/tags','api/chat','chat/completions','[DONE]','MaxContext','MaxResponse','File.Move(tmp,path,true)','Writable=false'])
assert 'ApiKey' not in core.split('public sealed class ChatStore')[0] and 'PasswordBox' in ui and 'key.Clear()' in ui
assert all(s in ui for s in ['Consent()','MessageBoxButton.YesNo','ReadExactly','RenderMarkdown','CancellationTokenSource','module-data','Export .md','TakeLast(30)'])
assert 'Process.Start' not in ui and 'Process.Start' not in core
assert 'ZAiChat' in (r/'Build_ZMods.ps1').read_text() and 'module-data' not in (r/'ZMultiTool/ModulePackages.cs').read_text()
assert (r/'tests/AiChatCoreTests/Program.cs').exists()
print('PASS: AI Chat package, provider and storage boundaries, UI wiring markers and non-destructive uninstall. Static checks only.')
