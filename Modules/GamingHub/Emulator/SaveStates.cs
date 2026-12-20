using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace ZEmulator;
// A bounded, self-identifying container. Never load raw states from an unrelated core.
internal sealed record SaveSnapshot(byte[] State, byte[] Preview, int Width, int Height, DateTimeOffset Created);
internal sealed class SaveStateStore
{
    internal const int MaxState=32*1024*1024;
    internal const int MaxPreview=1024*1024*4;
    private static readonly byte[] Magic=Encoding.ASCII.GetBytes("ZMTSTATE1");
    private readonly string folder; private readonly byte[] romHash,coreHash;
    public SaveStateStore(string root,string romIdentity,string coreIdentity){folder=Path.Combine(root,"states");romHash=Convert.FromHexString(romIdentity);coreHash=Convert.FromHexString(coreIdentity);if(romHash.Length!=32||coreHash.Length!=32)throw new InvalidDataException("Invalid state identity.");}
    public string PathFor(int slot){if(slot<0||slot>5)throw new ArgumentOutOfRangeException(nameof(slot));return Path.Combine(folder,slot==0?"auto.zstate":$"slot-{slot}.zstate");}
    internal static void ValidatePreview(byte[] bytes,int w,int h){if(bytes.Length==0&&w==0&&h==0)return;if(w<1||h<1||w>1024||h>1024||bytes.Length!=w*h*4)throw new InvalidDataException("Invalid state preview.");}
    public void Save(int slot,SaveSnapshot s){ValidatePreview(s.Preview,s.Width,s.Height);if(s.State.Length<1||s.State.Length>MaxState)throw new InvalidDataException("Unsupported state size.");string path=PathFor(slot);Directory.CreateDirectory(folder);string tmp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){using var w=new BinaryWriter(f,Encoding.UTF8,true);w.Write(Magic);w.Write(romHash);w.Write(coreHash);w.Write(s.Created.ToUnixTimeSeconds());w.Write(s.Width);w.Write(s.Height);w.Write(s.State.Length);w.Write(s.Preview.Length);w.Write(SHA256.HashData(s.State));w.Write(SHA256.HashData(s.Preview));w.Write(s.State);w.Write(s.Preview);w.Flush();f.Flush(true);}if(File.Exists(path))File.Replace(tmp,path,path+".previous");else File.Move(tmp,path);}
        finally{if(File.Exists(tmp))File.Delete(tmp);}}
    public SaveSnapshot Read(int slot,bool previous=false){string path=PathFor(slot)+(previous?".previous":"");using var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);using var r=new BinaryReader(f);if(f.Length>MaxState+MaxPreview+256||!r.ReadBytes(Magic.Length).AsSpan().SequenceEqual(Magic))throw new InvalidDataException("Unsupported state file.");if(!r.ReadBytes(32).AsSpan().SequenceEqual(romHash))throw new InvalidDataException("State belongs to a different ROM.");if(!r.ReadBytes(32).AsSpan().SequenceEqual(coreHash))throw new InvalidDataException("State requires the exact original emulator core build.");var created=DateTimeOffset.FromUnixTimeSeconds(r.ReadInt64());int width=r.ReadInt32(),height=r.ReadInt32(),size=r.ReadInt32(),previewSize=r.ReadInt32();if(size<1||size>MaxState||previewSize<0||previewSize>MaxPreview||f.Length-f.Position!=64L+size+previewSize)throw new InvalidDataException("Invalid state length.");var hash=r.ReadBytes(32);var previewHash=r.ReadBytes(32);var state=r.ReadBytes(size);var preview=r.ReadBytes(previewSize);if(!SHA256.HashData(state).AsSpan().SequenceEqual(hash)||!SHA256.HashData(preview).AsSpan().SequenceEqual(previewHash))throw new InvalidDataException("State checksum failed.");ValidatePreview(preview,width,height);return new(state,preview,width,height,created);}
}
