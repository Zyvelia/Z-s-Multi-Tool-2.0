using ZEmulator;
static void Check(bool ok,string message){if(!ok)throw new Exception(message);}
static SaveSnapshot State(int n,int id){var data=new byte[n];data[0]=(byte)id;return new(data,Array.Empty<byte>(),0,0,DateTimeOffset.UtcNow);}
var h=new RewindHistory();h.SetBudget(16);
for(int i=0;i<5;i++)Check(h.Push(State(4*1024*1024,i)),"push");
Check(h.Count==4&&h.Bytes==16L*1024*1024,"budget eviction");
for(int i=4;i>=1;i--)Check(h.Pop()!.State[0]==i,"reverse chronology");
Check(h.Pop()==null&&h.Bytes==0,"empty history");
for(int i=0;i<300;i++)h.Push(State(1,i));Check(h.Count==240,"count cap");h.Clear();Check(h.Count==0&&h.Bytes==0,"clear");
Check(!h.Push(State(17*1024*1024,1))&&h.Count==0,"oversized state");
h.SetBudget(128);h.Push(State(20*1024*1024,1));h.SetBudget(16);Check(h.Count==0,"shrink budget");
Console.WriteLine("PASS: rewind payload cap, count cap, reverse ordering, clear, oversized snapshot and resize");
