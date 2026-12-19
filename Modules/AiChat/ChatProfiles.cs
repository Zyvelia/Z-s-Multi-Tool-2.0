using System.IO;
using System.Text.Json;
namespace ZAiChat;
public sealed record ChatPersona(string Id,string Name,string Instructions);
public sealed record SavedPrompt(string Id,string Name,string Category,string Text);
public sealed class ChatProfiles
{
    public List<ChatPersona> Personas {get;set;}=new();
    public List<SavedPrompt> Prompts {get;set;}=new();
    public Dictionary<string,string> Assignments {get;set;}=new(StringComparer.Ordinal);
    public static string Scope(string provider,string endpoint,string model)
    {
        if(string.IsNullOrWhiteSpace(model)||model.Trim().Length>200)throw new ArgumentException("Choose a valid model first.");
        var url=ChatApi.ValidateEndpoint(endpoint).AbsoluteUri;
        if(url.Length>2048)throw new ArgumentException("Endpoint is too long.");
        return JsonSerializer.Serialize(new[]{provider,url,model.Trim()});
    }
    public ChatPersona? Active(string scope)=>Assignments.TryGetValue(scope,out var id)?Personas.FirstOrDefault(p=>p.Id==id):null;
    public string Effective(string scope,string fallback)=>Active(scope)?.Instructions??fallback;
    public void Assign(string scope,string? id){if(id==null)Assignments.Remove(scope);else{if(!Personas.Any(p=>p.Id==id))throw new ArgumentException("Persona not found.");Assignments[scope]=id;}}
    public void RemovePersona(string id){Personas.RemoveAll(p=>p.Id==id);foreach(var k in Assignments.Where(x=>x.Value==id).Select(x=>x.Key).ToArray())Assignments.Remove(k);}
    public void Validate(){
        if(Personas==null||Prompts==null||Assignments==null||Personas.Count>100||Prompts.Count>250||Assignments.Count>500)throw new InvalidDataException("Persona or prompt library limits exceeded.");
        static bool Valid(string? s,int max,bool required=false)=>s!=null&&s.Length<=max&&(!required||!string.IsNullOrWhiteSpace(s));
        if(Personas.Any(p=>p==null||!Valid(p.Id,64,true)||!Valid(p.Name,100,true)||!Valid(p.Instructions,8000,true))||Prompts.Any(p=>p==null||!Valid(p.Id,64,true)||!Valid(p.Name,100,true)||!Valid(p.Category,80)||!Valid(p.Text,30000,true)))throw new InvalidDataException("Invalid persona or prompt.");
        if(Personas.Select(p=>p.Id).Distinct().Count()!=Personas.Count||Prompts.Select(p=>p.Id).Distinct().Count()!=Prompts.Count||Assignments.Any(x=>!Valid(x.Key,12000,true)||!Personas.Any(p=>p.Id==x.Value)))throw new InvalidDataException("Invalid persona assignments.");
    }
}
public sealed class ChatProfileStore
{
    private readonly string path;
    private const int MaxBytes=8*1024*1024;
    public bool Writable{get;private set;}=true;
    public ChatProfileStore(string path)=>this.path=path;
    public ChatProfiles Load(){try{if(!File.Exists(path))return new();if(new FileInfo(path).Length>MaxBytes)throw new InvalidDataException();var value=JsonSerializer.Deserialize<ChatProfiles>(File.ReadAllText(path))??throw new InvalidDataException();value.Validate();return value;}catch{Writable=false;return new();}}
    public void Save(ChatProfiles value){if(!Writable)throw new InvalidOperationException("Profile library could not be read. Original preserved; editing disabled.");value.Validate();var bytes=JsonSerializer.SerializeToUtf8Bytes(value);if(bytes.Length>MaxBytes)throw new InvalidDataException("Profile library storage limit reached.");Directory.CreateDirectory(Path.GetDirectoryName(path)!);var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";try{using(var f=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(bytes);f.Flush(true);}File.Move(temp,path,true);}finally{if(File.Exists(temp))File.Delete(temp);}}
}
