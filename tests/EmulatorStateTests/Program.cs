using ZEmulator;
string root=Path.Combine(Path.GetTempPath(),"zmt-state-test-"+Guid.NewGuid().ToString("N"));
string rom=new('A',64),core=new('B',64);
void Require(bool condition,string message){if(!condition)throw new Exception(message);}
void Reject(Action action){try{action();}catch(InvalidDataException){return;}throw new Exception("Expected invalid state rejection");}
try{
 var store=new SaveStateStore(root,rom,core);var first=new SaveSnapshot(new byte[]{1,2,3},new byte[]{0,0,0,255},1,1,DateTimeOffset.UtcNow);
 store.Save(1,first);Require(store.Read(1).State.SequenceEqual(first.State),"Round trip");
 store.Save(1,first with{State=new byte[]{4,5}});Require(store.Read(1,true).State.SequenceEqual(first.State),"Previous version");
 store.Save(1,first);Require(store.Read(1,true).State.SequenceEqual(new byte[]{4,5}),"Repeated replace");
 Reject(()=>new SaveStateStore(root,new string('C',64),core).Read(1));Reject(()=>new SaveStateStore(root,rom,new string('D',64)).Read(1));
 Reject(()=>store.Save(2,first with{Width=1025}));store.Save(0,first with{Preview=Array.Empty<byte>(),Width=0,Height=0});Require(store.Read(0).Preview.Length==0,"Exit snapshot");
 var bytes=File.ReadAllBytes(store.PathFor(1));bytes[^1]^=1;File.WriteAllBytes(store.PathFor(1),bytes);Reject(()=>store.Read(1));Require(store.Read(1,true).State.SequenceEqual(new byte[]{4,5}),"Corrupt primary retains previous");
 Console.WriteLine("PASS: state container round trip, previous version, incompatible identity, preview bounds, corruption detection.");
}finally{Directory.Delete(root,true);}
