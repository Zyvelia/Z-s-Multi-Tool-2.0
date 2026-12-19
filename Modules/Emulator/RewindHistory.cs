namespace ZEmulator;
// Session-only history; count and retained payload are bounded. One extra snapshot
// and a rollback buffer can be allocated transiently by the caller/core.
internal sealed class RewindHistory
{
    private readonly LinkedList<SaveSnapshot> items=new();
    public long Bytes {get;private set;}
    public int Count=>items.Count;
    public int BudgetMiB {get;private set;}=32;
    private static long Size(SaveSnapshot s)=>(long)s.State.Length+s.Preview.Length;
    public void SetBudget(int mib){BudgetMiB=Math.Clamp(mib,16,128);Trim();}
    public bool Push(SaveSnapshot s){if(Size(s)>BudgetMiB*1024L*1024){Clear();return false;}items.AddLast(s);Bytes+=Size(s);Trim();return true;}
    private void Trim(){while(items.Count>240||Bytes>BudgetMiB*1024L*1024){Bytes-=Size(items.First!.Value);items.RemoveFirst();}}
    public SaveSnapshot? Pop(){if(items.Last is not {} node)return null;items.RemoveLast();Bytes-=Size(node.Value);return node.Value;}
    public void Clear(){items.Clear();Bytes=0;}
}
