from pathlib import Path
import xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1]; c=r/'ZMultiTool'
d=(c/'LiveDevices.cs').read_text(); ui=(c/'MainWindow.Live.cs').read_text(); native=(c/'NativeModules.cs').read_text(); route=(c/'LiveServer.cs').read_text(); x=ET.parse(c/'MainWindow.xaml')
standard=d.split('private static LiveDevice StandardAccess',1)[1].split(';',1)[0]
for scope in ['Media','Stream','Control','Hardware','Games','Roms','Servers','StandardAccessConfigured']:
    assert scope+'=true' in standard,scope
for scope in ['Notes','NoteEdit','Send','Receive','Ai','GameLaunch','ServerActions']:
    assert scope+'=' not in standard,scope
assert 'd.StandardAccessConfigured?d:StandardAccess(d)' in d
assert 'StandardAccessConfigured:true' in d and 'if(inviteMedia)d=StandardAccess(d)' in d
start=ui.split('ApplyStandardDefaultsOnce();',1)[1].split('string? magicName',1)[0]
for scope in ['Media','Stream','Control','Hardware','Games','Roms','Servers']:
    assert 'LiveShare'+scope+'.IsChecked=true' in start,scope
for scope in ['Notes','Outbox','Inbox','Ai','Launch','ServerActions']:
    assert 'LiveShare'+scope+'.IsChecked=false' in start,scope
assert 'LiveEditNotes.IsChecked=false' in start and 'LiveProbeGpu.IsChecked=false' in start
assert 'native.Open(this,"media-player",background:true)' in ui and 'workspace.CreateView(owner);return;' in native
assert 'ReferenceEquals(liveServer,server)' in ui and 'liveDevices?.List().Any(d=>d.Stream)!=true' in ui
assert 'devices.Authenticate(token)' in route and 'PeerAllowed(bindAddresses' in route
assert 'MusicAllowed(token,true)' in route and 'MusicAllowed(token,false)' in route
assert 'liveDevices.ToggleMusic' in ui and 'liveDevices.Revoke' in ui
controls={e.get('{http://schemas.microsoft.com/winfx/2006/xaml}Name'):e for e in x.iter() if e.get('{http://schemas.microsoft.com/winfx/2006/xaml}Name')}
assert controls['LiveDeviceMedia'].get('IsChecked')=='True'
assert controls['MobileMusicEnable'].get('Click')=='EnableMobileMusic'
print('PASS: standard device defaults, one-time migration, restricted pairing, sensitive scopes, background provider, private authentication and UI (static)')
