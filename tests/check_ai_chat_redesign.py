from pathlib import Path
import json,re
r=Path(__file__).resolve().parents[1];m=r/'Modules/AiChat';ui=(m/'ChatWindow.cs').read_text();core=(m/'ChatCore.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='1.1.0'
assert '<Version>1.1.0</Version>' in (m/'ZAiChat.csproj').read_text()
assert all(x in ui for x in ['Provider settings & privacy','IsExpanded=false','MaxHeight=155','GridSplitter','ConversationMenu','Search conversation titles','StashDraft','RestoreDraft','drafts.Remove(c.Id)','Height=96','Model list received','Request active','PreviewMouseRightButtonDown','TextTrimming.CharacterEllipsis','Control.BackgroundProperty','HttpRequestException','RenderMarkdown','new LineBreak()'])
assert all(x in ui for x in ['Consent()','key.Clear()','ReadExactly','request?.Cancel()','TakeLast(30)'])
assert 'Distinct(StringComparer.Ordinal)' in core and 'Writable=false' in core
# WPF Thickness has only one- and four-argument constructors; check numeric calls.
for call in re.findall(r'new Thickness\(([-0-9., ]+)\)',ui): assert len(call.split(',')) in (1,4),call
print('PASS: AI Chat redesign, draft isolation wiring, permission boundaries and constructor arity (static only).')
