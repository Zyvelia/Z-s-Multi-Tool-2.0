using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace ZSshManager;

/// <summary>
/// Per-Windows-user encrypted secret storage. Values are protected with DPAPI and
/// are never written to the host-profile JSON file in plaintext.
/// </summary>
internal sealed class CredentialVault
{
    private static readonly byte[] Entropy = "ZMultiTool.ZSshManager.CredentialVault.v1"u8.ToArray();
    private readonly string path;
    private readonly object gate = new();

    public CredentialVault(string? filePath = null)
    {
        path = filePath ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "ZMultiTool", "ZSshManager", "credential-vault.dat");
    }

    public void Set(string reference, string secret)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(reference);
        ArgumentNullException.ThrowIfNull(secret);
        lock (gate)
        {
            var values = Load();
            values[reference] = secret;
            Save(values);
        }
    }

    public bool TryGet(string reference, out string secret)
    {
        lock (gate)
        {
            secret = Load().GetValueOrDefault(reference) ?? string.Empty;
            return secret.Length > 0;
        }
    }

    public void Delete(string reference)
    {
        lock (gate)
        {
            var values = Load();
            if (values.Remove(reference)) Save(values);
        }
    }

    private Dictionary<string, string> Load()
    {
        if (!File.Exists(path)) return new(StringComparer.Ordinal);
        var encrypted = File.ReadAllBytes(path);
        var json = ProtectedData.Unprotect(encrypted, Entropy, DataProtectionScope.CurrentUser);
        return JsonSerializer.Deserialize<Dictionary<string, string>>(json) ?? new(StringComparer.Ordinal);
    }

    private void Save(Dictionary<string, string> values)
    {
        var directory = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(directory);
        var json = JsonSerializer.SerializeToUtf8Bytes(values);
        var encrypted = ProtectedData.Protect(json, Entropy, DataProtectionScope.CurrentUser);
        var temporary = path + ".tmp";
        File.WriteAllBytes(temporary, encrypted);
        if (File.Exists(path)) File.Replace(temporary, path, null);
        else File.Move(temporary, path);
    }
}
