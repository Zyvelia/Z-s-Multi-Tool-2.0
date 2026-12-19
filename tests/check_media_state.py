from pathlib import Path
import re
r=Path(__file__).resolve().parents[1]
s=(r/'Modules/MediaCenter/PlayerWindow.xaml.cs').read_text()
assert 'public ZModuleSdk.MediaState State=>' in s
assert not re.search(r'\bpublic\s+MediaState\s+State\b',s)
assert 'public sealed record MediaState(' in (r/'ZModuleSdk/Contracts.cs').read_text()
print('PASS: explicit SDK playback state type (static).')
