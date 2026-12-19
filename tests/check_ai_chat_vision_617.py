from pathlib import Path
import json,xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1]; m=r/'Modules/AiChat'; c=(m/'ChatCore.cs').read_text();u=(m/'ChatWindow.cs').read_text(); t=(r/'tests/AiChatCoreTests/Program.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='1.4.1'
assert E.parse(m/'ZAiChat.csproj').find('.//Version').text=='1.4.1'
assert E.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.27'
assert 'CompatibilityHostVersion=new(6,1,27)' in (r/'ZMultiTool/ModulePackages.cs').read_text()
assert 'record ChatMessage(string Role,string Content)' in c and 'ChatImage' not in c.split('public sealed class ChatImage')[0]
for k in ['MaxFileBytes=2*1024*1024','MaxRequestBytes=4*1024*1024','MaxImages=4','MaxDraftBytes=16*1024*1024','ValidateBatch','12_000_000','image/png','image/jpeg','BuildMessages','images=images.Select','type="image_url"','url="data:"','context[^1].Role!="user"','AllowAutoRedirect=false']:
 assert k in c,k
for k in ['AttachImages','imageAttachments.Clear()','draft.Images','drafts.Values.Sum','ReadExactly','BitmapCacheOption.OnLoad','Remove last image','MessageBoxButton.YesNo','Image attachments:','cts.Token,images','EffectivePrompt()','removeImage.IsEnabled=idle','not saved or automatically resent','metadata']:
 assert k in u,k
for k in ['Ollama raw base64','cloud vision part','persona preserved','images not automatically resent','previous text stays text-only']:
 assert k in t,k
print('PASS: vision attachment source wiring, request formats, bounded images, draft isolation, explicit consent and version consistency (static).')
