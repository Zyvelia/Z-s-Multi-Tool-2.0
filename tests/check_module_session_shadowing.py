"""Static guard against constructor parameters shadowing session UI fields."""
from pathlib import Path
import re
root = Path(__file__).resolve().parents[1]
for name, folder in [('EmulatorWindow', 'Emulator'), ('GamingWindow', 'GamingHub')]:
    code = (root / 'Modules' / folder / (name + '.cs')).read_text(encoding='utf-8')
    signature = re.search(r'public\s+' + name + r'\(([^)]*)\)\s*\{', code)
    assert signature, name
    assert re.search(r'IModuleSessionContext\?\s+sessionContext\s*=\s*null', signature.group(1)), name
    assert 'workSession=sessionContext;' in code, name
    assert 'session=T("No active session"' in code, name
    assert 'ModuleWork.RunAsync(workSession,' in code, name
    assert not re.search(r'IModuleSessionContext\?\s+session\b', signature.group(1)), name
assert 'if(gameActions is {} button)ShowMenu(button);' in (root / 'Modules/GamingHub/Emulator/EmulatorWindow.cs').read_text(encoding='utf-8')
print('PASS: Emulator and Gaming Hub constructor names no longer shadow the session TextBlock; SDK assignment and scheduled calls retained.')
