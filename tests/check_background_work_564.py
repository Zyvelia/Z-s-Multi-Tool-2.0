"""Static source wiring only; executable scheduler tests require .NET 8."""
from pathlib import Path
import xml.etree.ElementTree as ET
r=Path(__file__).resolve().parents[1];h=r/'ZMultiTool';q=(h/'BackgroundWorkQueue.cs').read_text();c=(h/'TaskCenter.cs').read_text();v=(h/'TaskCenterView.cs').read_text();m=(h/'MainWindow.xaml.cs').read_text();art=(h/'OnlineMarketplaceWindow.Storefront.cs').read_text();sdk=(r/'ZModuleSdk/ActivityContracts.cs').read_text()
for token in ['QueueLimit=64, ResourceBudget=4','running<limit','used+job.Units>ResourceBudget','waiting.Remove(job)','token.Register','RunContinuationsAsynchronously','Environment.TickCount64-first.Enqueued>=15000','running--;used-=job.Units;Pump();','finish();','if(stopped)']:
    assert token in q,token
assert 'Task.Run(()=>Execute(job))' in q and 'Timer' not in q and 'Task.Delay' not in q
assert 'IModuleActivityHost,IModuleWorkHost' in c and 'queued:true' in c and 'CreateLinkedTokenSource(tracked.Token,cancellationToken)' in c
assert '"Queued" or "Running" or "Cancelling"' in c and 'Worker.TryStop()' in c and 'if(!taskCenter.TryStop())' in m
assert 'center.Worker.SetLimit(count)' in v and 'this session only' in v
assert 'interactive?WorkPriority.High:WorkPriority.Low' in m and 'taskCenter.Worker.RunAsync' in m
assert 'DecodeArtwork(data,token)' in art and 'image.Freeze();return image' in art and 'ReferenceEquals(artJob,cts)&&!cts.IsCancellationRequested' in art
assert 'interface IModuleWorkHost' in sdk and 'interface IModuleActivityHost' in sdk
assert 'AssemblyVersion>1.0.0.0' in (r/'ZModuleSdk/ZModuleSdk.csproj').read_text()
for name in ('BackgroundWorkCoreTests','StabilityCoreTests','TaskCenterCoreTests'):
    p=r/'tests'/name/(name+'.csproj');ET.parse(p);assert 'BackgroundWorkQueue.cs' in p.read_text()
print('PASS: bounded demand-driven queue, weighted admission, optional SDK, cancellation, UI and shutdown wiring (static only).')
