from pathlib import Path
import json, xml.etree.ElementTree as ET
from math import ceil
r=Path(__file__).resolve().parents[1];m=r/'Modules/SecureVault'
w=(m/'VaultWindow.cs').read_text();ring=(m/'TotpCountdownRing.cs').read_text();clock=(m/'TotpCountdown.cs').read_text();settings=(m/'VaultWindow.Settings.cs').read_text()
assert json.loads((m/'manifest.json').read_text())['version']=='2.1.3'
assert ET.parse(m/'ZSecureVault.csproj').find('.//Version').text=='2.1.3'
assert ET.parse(r/'ZMultiTool/ZMultiTool.csproj').find('.//Version').text=='6.1.71'
assert 'TotpCountdown.At(DateTimeOffset.UtcNow)' in w and 'VaultTools.Totp(selected.Totp,frame.UnixSeconds)' in w
assert 'displayedTotpPeriod!=frame.Period||displayedTotpEntry!=selected.Id' in w
assert 'countdownTimer.Tick+=(_,_)=>UpdateCode()' in w
assert 'private void Reset(){ClearCountdown();' in w and 'private void ClearDetail(){ClearCountdown();' in w
assert 'privacyHidden||!IsLoaded||!IsVisible||attachedWindow?.WindowState==WindowState.Minimized' in w
assert 'SuspendCountdown();\n        if(preferences.LockOnNavigation)' in settings
assert 'countdownTimer.Stop();displayedTotpPeriod=null' in w and 'if(code!=null)code.Text=PrivacyMask' in w
assert 'preferences.Quality!=VaultAnimationQuality.Off&&SystemParameters.ClientAreaAnimation' in w
assert 'countdownRing?.Update(animate?frame:frame with {Remaining=frame.Seconds})' in w
assert 'countdownTimer.Stop();timer.Stop();DetachWindow()' in w
assert 'ArcTo(end' in ring and 'IsHitTestVisible=false' in ring and 'DispatcherTimer' not in ring
assert 'Remaining <= 5 ? 2 : Remaining <= 10 ? 1 : 0' in clock
assert 'milliseconds%30000' in clock and 'utc.ToUnixTimeSeconds()' in clock
assert 'VaultTools.Totp(entry.Totp,DateTimeOffset.UtcNow.ToUnixTimeSeconds())' in w
print('PASS: version, shared clock, cached code, lifecycle, privacy, reduced motion, and copy guards (static)')
# Model the integer millisecond timing formula, rather than claiming C# execution.
for ms in range(1700000000000,1700000120000):
    remaining=(30000-ms%30000)/1000
    assert (ms-ms%30000)//30000 == (ms//1000)//30
    assert 0 < remaining <= 30 and 1 <= ceil(remaining) <= 30
print('PASS: 120,000 modeled millisecond samples across four 30-second periods')
