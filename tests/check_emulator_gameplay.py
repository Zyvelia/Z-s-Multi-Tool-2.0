from pathlib import Path
r=Path(__file__).resolve().parents[1];m=r/'Modules/Emulator'
g=(m/'GameplayWindow.cs').read_text();c=(m/'LibretroCore.cs').read_text();h=(m/'RewindHistory.cs').read_text()
for marker in ['new double[]{.5,1,2,3,4,8}','core.Fps*EffectiveSpeed','deadline=now+.010','1,24','EffectiveSpeed==1','Key.F6','Key.F7','core.SaveBattery();core.BackupBattery();rewindBackedUp=true','core.RewindState(snapshot.State)','history.Clear();rewindBackedUp=false','StepFrame','VisualTreeHelper.GetDpi','display.json','BitmapScalingMode.Linear','ResetTiming()','if(rewindHeld&&IsActive)']:
    assert marker in g,marker
for marker in ['items.Count>240','Bytes>BudgetMiB*1024L*1024','items.RemoveFirst()','items.RemoveLast()','Math.Clamp(mib,16,128)']:
    assert marker in h,marker
rewind=c.split('public void RewindState',1)[1].split('public void BackupBattery',1)[0]
assert 'ApplyState(rollback)' in rewind and 'unsafeState=true' in rewind and 'SaveBattery()' not in rewind
assert (r/'tests/EmulatorRewindTests/Program.cs').exists()
print('PASS: speed scheduling, audio gating, bounded rewind, rollback, display settings and frame stepping source contracts (static only).')
