using System.IO;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
namespace ZNotes;

// Content-addressed local storage. No external URLs or arbitrary paths are resolved.
public sealed class NotesAttachments(string root) {
 public const long MaxFile=32L*1024*1024, MaxStorage=512L*1024*1024;
 public long StorageBudget {get;set;}=MaxStorage;
 public sealed record Asset(string Id,long Size);
 public sealed record Reference(string Id,string Label,bool Image);
 static readonly Regex IdPattern=new(@"\A[0-9a-f]{64}\z",RegexOptions.CultureInvariant);
 static readonly Regex LinkPattern=new(@"\A\s*(!?)\[([^\[\]\r\n]{1,240})\]\(zmt-attachment:([0-9a-f]{64})\)\s*\z",RegexOptions.CultureInvariant);
 static void RejectReparse(string path){if((File.Exists(path)||Directory.Exists(path))&&(File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("Attachment links and junctions are not supported.");}
 string DirectoryPath(bool archived=false){RejectReparse(root);var dir=Path.Combine(root,archived?"attachment-archive":"attachments");Directory.CreateDirectory(dir);RejectReparse(dir);return dir;}
 string PathFor(string id,bool archived=false){if(!IdPattern.IsMatch(id))throw new InvalidDataException("Invalid attachment ID.");var p=Path.Combine(DirectoryPath(archived),id+".blob");RejectReparse(p);return p;}
 public static Reference? Parse(string line){var m=LinkPattern.Match(line);return m.Success?new(m.Groups[3].Value,m.Groups[2].Value,m.Groups[1].Value=="!"):null;}
 public static string SafeLabel(string name){var clean=new string(name.Select(c=>char.IsControl(c)||c is '[' or ']' or '(' or ')' or '\\' or '/' or '<' or '>' or ':' or '"' or '|' or '?' or '*'?'_':c).ToArray()).Trim();return clean.Length==0?"attachment":clean[..Math.Min(200,clean.Length)];}
 public static string Markdown(string id,string label,bool image){if(!IdPattern.IsMatch(id))throw new InvalidDataException("Invalid attachment ID.");return (image?"!":"")+"["+SafeLabel(label)+"](zmt-attachment:"+id+")";}
 public Asset[] List(bool archived=false)=>Directory.EnumerateFiles(DirectoryPath(archived),"*.blob").Select(p=>Path.GetFileNameWithoutExtension(p)).Where(id=>IdPattern.IsMatch(id)).Select(id=>new Asset(id,new FileInfo(PathFor(id,archived)).Length)).ToArray();
 public string Import(Stream source){var dir=DirectoryPath();var tmp=Path.Combine(dir,Guid.NewGuid().ToString("N")+".tmp");try{using(var dst=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){byte[] buffer=new byte[65536];long total=0;int n;while((n=source.Read(buffer,0,buffer.Length))>0){total+=n;if(total>MaxFile)throw new InvalidDataException("Attachment exceeds 32 MiB.");dst.Write(buffer,0,n);}dst.Flush(true);}string id;using(var s=File.OpenRead(tmp))id=Convert.ToHexString(SHA256.HashData(s)).ToLowerInvariant();var target=PathFor(id);if(File.Exists(target)){Verify(target,id);return id;}var archived=PathFor(id,true);if(File.Exists(archived)){Verify(archived,id);File.Move(archived,target);return id;}var active=List();var history=List(true);if(active.Length+history.Length>=2000)throw new IOException("Attachment count limit reached (2,000 including archive).");if(active.Sum(a=>a.Size)+history.Sum(a=>a.Size)+new FileInfo(tmp).Length>Math.Clamp(StorageBudget,64L*1024*1024,MaxStorage))throw new IOException("Configured attachment storage limit reached (including archive).");File.Move(tmp,target);return id;}finally{if(File.Exists(tmp))File.Delete(tmp);}}
 static void Verify(string path,string id){using var stream=File.OpenRead(path);if(stream.Length>MaxFile||!Convert.ToHexString(SHA256.HashData(stream)).Equals(id,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Attachment is damaged.");}
 public Stream Open(string id){var path=PathFor(id);if(!File.Exists(path))path=PathFor(id,true);var stream=File.OpenRead(path);try{if(stream.Length>MaxFile)throw new InvalidDataException("Attachment exceeds size limit.");return stream;}catch{stream.Dispose();throw;}}
 public void Export(string id,Stream destination){using var input=Open(id);if(!Convert.ToHexString(SHA256.HashData(input)).Equals(id,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Attachment is damaged.");input.Position=0;input.CopyTo(destination);}
 // Archive is reversible and remains resolvable by old notes, history, and exports.
 public void Archive(string id){var p=PathFor(id);var target=PathFor(id,true);if(File.Exists(target))throw new IOException("Archive already contains this attachment.");File.Move(p,target);}
 public void Restore(string id){var p=PathFor(id,true);var target=PathFor(id);if(File.Exists(target))throw new IOException("Attachment already exists.");File.Move(p,target);}
}
