from pathlib import Path
import re
r=Path(__file__).resolve().parents[1]
monitor=(r/'Modules/SystemMonitor/MonitorWindow.cs').read_text()
assert 'Brush B(string h)=>new SolidColorBrush' in monitor
assert 'Brush B(string h)=new' not in monitor
for f in ['Modules/AiChat/ChatWindow.cs', 'Modules/GamingHub/Emulator/EmulatorWindow.cs', 'Modules/GamingHub/GamingWindow.cs', 'Modules/Notes/NotesWindow.cs', 'Modules/GamingHub/GameServerManager/ServerWindow.cs', 'Modules/GamingHub/GameServerManager/ServerAdvanced.cs']:
    s=(r/f).read_text()
    assert not re.search(r'\bStyle\(',s), f
    assert 'ApplyControlStyle(' in s, f
builder=(r/'Build_ZMods.ps1').read_text()
for token in ['$succeeded.Add($s.id)', '$failed.Add($s.id)', "if($Module -ne 'all'){throw}", 'Module build summary', 'if($failed.Count -gt 0){throw']:
    assert token in builder,token
assert builder.index('Move-Item -LiteralPath $tmp') < builder.index('$succeeded.Add($s.id)')
print('PASS: module syntax/warning fixes and bulk build failure summary (static only).')
