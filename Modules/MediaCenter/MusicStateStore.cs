using System.IO;
using System.Text.Json;
namespace ZMediaCenter;

// Only used for module-owned JSON. The previous good snapshot is retained; source media is never touched.
internal static class MusicStateStore
{
    internal static T? Load<T>(string path,int limit,string requiredArray,out string? recovered) where T:class
    {
        recovered=null;
        string backup=path+".bak";
        if(!File.Exists(path)&&!File.Exists(backup))return null;
        try{return Read<T>(path,limit,requiredArray);}
        catch(Exception primary) when(primary is FileNotFoundException or DirectoryNotFoundException or JsonException or InvalidDataException)
        {
            if(!File.Exists(backup))throw;
            using var backupInput=OpenRead(backup,limit);
            var good=Read<T>(backupInput,requiredArray);
            // Validate and copy the same open backup; retain the original in a unique archive.
            string archive=path+".corrupt-"+Guid.NewGuid().ToString("N");
            backupInput.Position=0;
            CommitStream(path,File.Exists(path)?archive:null,output=>backupInput.CopyTo(output));
            recovered=File.Exists(archive)?archive:backup;
            return good;
        }
    }
    private static FileStream OpenRead(string path,int limit)
    {
        var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);
        if(input.Length<=limit)return input;
        input.Dispose();throw new InvalidDataException("State file exceeds size limit.");
    }
    private static T Read<T>(string path,int limit,string requiredArray) where T:class
    {
        using var input=OpenRead(path,limit);return Read<T>(input,requiredArray);
    }
    private static T Read<T>(Stream input,string requiredArray) where T:class
    {
        // Require the persisted array (rather than accepting a missing member's default initializer).
        // The serializer validates the array's JSON type while streaming, without retaining a DOM.
        System.Text.Json.Serialization.Metadata.JsonPropertyInfo? collection=null;
        var resolver=new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(info=>{if(info.Type!=typeof(T))return;collection=info.Properties.SingleOrDefault(p=>p.Name==requiredArray);if(collection==null)throw new InvalidDataException("Missing state collection contract: "+requiredArray);collection.IsRequired=true;});
        var options=new JsonSerializerOptions{TypeInfoResolver=resolver};
        var result=JsonSerializer.Deserialize<T>(input,options)??throw new InvalidDataException("Empty state.");
        if(collection?.Get?.Invoke(result) is not System.Collections.IList)throw new InvalidDataException("Missing state collection: "+requiredArray);
        return result;
    }
    internal static void Save<T>(string path,T state,int limit)
    {
        CommitStream(path,path+".bak",output=>{JsonSerializer.Serialize(output,state);if(output.Length>limit)throw new InvalidDataException("State exceeds size limit; previous data retained.");});
    }
    private static void CommitStream(string path,string? backup,Action<FileStream> write)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp=path+".tmp-"+Guid.NewGuid().ToString("N");
        try{
            using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){write(output);output.Flush(true);}
            if(File.Exists(path))File.Replace(temp,path,backup,false);else File.Move(temp,path);
        }finally{try{if(File.Exists(temp))File.Delete(temp);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
}
