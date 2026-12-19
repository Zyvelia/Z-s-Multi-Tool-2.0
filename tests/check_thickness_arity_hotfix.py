from pathlib import Path
import re
root=Path(__file__).resolve().parents[1]
for path in (root/'Modules/MediaCenter').rglob('*.cs'):
    text=path.read_text(encoding='utf-8-sig')
    for match in re.finditer(r'\bnew\s+(?:System\.Windows\.)?Thickness\s*\(([^()\n]*)\)', text):
        assert match[1].count(',') in (0,3), (path,match[0])
assert 'new Thickness(9,5,9,5)' in (root/'Modules/MediaCenter/ArtworkManager.cs').read_text()
print('PASS: simple explicit WPF Thickness constructor arity and artwork padding regression (static only).')
