using System.IO;
using System.Text.Json;

namespace ZSshManager;

internal sealed class HostStore
{
    private readonly string path = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ZMultiTool", "ssh-manager", "hosts.json");

    public List<HostProfile> Load()
    {
        try
        {
            if (!File.Exists(path)) return [];
            return JsonSerializer.Deserialize<List<HostProfile>>(File.ReadAllText(path)) ?? [];
        }
        catch { return []; }
    }

    public void Save(IEnumerable<HostProfile> hosts)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(hosts, new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, path, true);
    }
}
