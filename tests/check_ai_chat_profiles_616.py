from pathlib import Path
import json, re, xml.etree.ElementTree as E
r=Path(__file__).resolve().parents[1];m=r/'Modules/AiChat';u=(m/'ChatWindow.cs').read_text();p=(m/'ChatWindow.Profiles.cs').read_text();c=(m/'ChatProfiles.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='1.4.1'
assert E.parse(m/'ZAiChat.csproj').find('.//Version').text=='1.4.1'
assert E.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.27'
assert 'new(6,1,27)' in (r/'ZMultiTool/ModulePackages.cs').read_text()
assert all(k in p for k in ['BuildProfilesPanel','DarkList','ShowProfileDialog','EditPersona','DeletePersona','EditPrompt','DeletePrompt','RefreshPromptList','SaveDraftPrompt','InsertText','profileStore.Save(next)','profiles=next','request!=null','Default / fallback'])
assert all(k in c for k in ['ValidateEndpoint','model.Trim()','Assignments','File.Move(temp,path,true)','Writable=false','RemovePersona','MaxBytes'])
assert 'var effective=EffectivePrompt()' in u and 'ChatApi.Context(c.Messages.Append(new("user",prompt)),effective)' in u and 'key.Password,effective,c.Messages,limit' in u
assert all(k in u for k in ['Consent()','key.Clear()','ReadExactly','request?.Cancel()','StashDraft','RestoreDraft','RenderMarkdown','Provider settings & privacy','TakeLast(30)'])
for text in (p,u):
 for call in re.findall(r'new Thickness\(([-0-9., ]+)\)',text):assert len(call.split(',')) in (1,4),call
print('PASS: profile/prompt integration, model isolation wiring, storage safeguards, versions and preserved chat paths (static).')
