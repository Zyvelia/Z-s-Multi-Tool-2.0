using System.IO;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Text;
namespace ZMultiTool;

// Inspection uses isolated temporary staging and metadata readers, never Assembly.Load or execution.
internal static class DeveloperPackageReport
{
    internal static string Inspect(string path){
        string temp=Path.Combine(Path.GetTempPath(),"ZMT-Inspect-"+Guid.NewGuid().ToString("N"));
        try{
            using var p=new ModulePackages(temp).Prepare(path);
            var report=new StringBuilder().AppendLine("Package manifest, compatibility and declared SHA-256 hashes: PASS")
                .AppendLine("Module: "+p.Rule.Id).AppendLine("Version: "+p.Version).AppendLine("Archive SHA-256: "+p.Digest)
                .AppendLine("Entry: "+p.Rule.Dll).AppendLine("Type: "+p.Rule.Type).AppendLine("Managed assembly metadata:");
            var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach(var file in p.Rule.Files){
                using var stream=File.OpenRead(Path.Combine(p.DirectoryPath,file));using var pe=new PEReader(stream);
                if(!pe.HasMetadata)throw new InvalidDataException("Not a managed DLL: "+file);
                var md=pe.GetMetadataReader();if(!md.IsAssembly)throw new InvalidDataException("Not a managed assembly: "+file);
                var definition=md.GetAssemblyDefinition();string name=md.GetString(definition.Name);
                if(name.Equals("ZModuleSdk",StringComparison.OrdinalIgnoreCase)||name.Equals("ZMultiTool",StringComparison.OrdinalIgnoreCase)||!names.Add(name))throw new InvalidDataException("Conflicting assembly identity: "+file);
                report.AppendLine("  "+file+" — "+name+" "+definition.Version);
                if(file==p.Rule.Dll){
                    bool typeFound=md.TypeDefinitions.Select(handle=>md.GetTypeDefinition(handle)).Any(t=>md.GetString(t.Namespace)+"."+md.GetString(t.Name)==p.Rule.Type);
                    if(!typeFound)throw new InvalidDataException("Declared entry type not found in managed metadata.");
                    var sdk=md.AssemblyReferences.Select(handle=>md.GetAssemblyReference(handle)).Where(a=>md.GetString(a.Name)=="ZModuleSdk").ToArray();
                    if(sdk.Length!=1||sdk[0].Version!=new Version(1,0,0,0))throw new InvalidDataException("Entry does not reference SDK ABI 1 directly; inspect manually.");
                    report.AppendLine("  Entry type present; SDK ABI reference: 1.0.0.0");
                }
            }
            return report.AppendLine("Metadata inspection: PASS").AppendLine("Not verified: signature, actual IModule implementation, runtime dependencies or execution safety. No installation performed.").ToString();
        }finally{try{if(Directory.Exists(temp))Directory.Delete(temp,true);}catch(IOException){}catch(UnauthorizedAccessException){}}
    }
}
