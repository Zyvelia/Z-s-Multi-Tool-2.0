using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
namespace ZSecureVault;
public sealed record VaultEntry(Guid Id,string Title,string User,string Password,string Url,string Category,string Notes,string Totp,bool Favorite)
{
    public string FolderPath {get;init;}="";
    public string Tags {get;init;}="";
}
public sealed class VaultStore : IDisposable
{
    // Fixed v1 format: magic(8), salt(16), nonce(12), tag(16), ciphertext.
    // All header bytes through nonce are authenticated. KDF parameters are fixed by version.
    private static readonly byte[] Magic=Encoding.ASCII.GetBytes("ZVAULT01");
    public const int Iterations=600_000,MaxBytes=16*1024*1024;
    private readonly string path; private byte[]? key; private byte[]? salt;
    public IReadOnlyList<VaultEntry> Entries {get;private set;}=Array.Empty<VaultEntry>();
    public bool Exists=>File.Exists(path); public bool Unlocked=>key!=null;
    public VaultStore(string path)=>this.path=path;
    private static byte[] Derive(string password,byte[] salt)=>Rfc2898DeriveBytes.Pbkdf2(password,salt,Iterations,HashAlgorithmName.SHA256,32);
    public void Create(string password){if(Exists)throw new IOException("A vault already exists.");if(password.Length<12)throw new ArgumentException("Use at least 12 characters for your master password.");Lock();salt=RandomNumberGenerator.GetBytes(16);key=Derive(password,salt);try{Save(Array.Empty<VaultEntry>(),true);}catch{Lock();throw;}}
    public void Unlock(string password){Lock();byte[] blob=ReadBounded(path);if(blob.Length<52||!blob.AsSpan(0,8).SequenceEqual(Magic))throw new InvalidDataException("Unsupported vault format.");var s=blob[8..24];var k=Derive(password,s);byte[] plain=new byte[blob.Length-52];try{using var aes=new AesGcm(k,16);aes.Decrypt(blob.AsSpan(24,12),blob.AsSpan(52),blob.AsSpan(36,16),plain,blob.AsSpan(0,36));var items=JsonSerializer.Deserialize<List<VaultEntry>>(plain)??throw new InvalidDataException("Invalid vault contents.");if(items.Any(x=>x==null||x.Title==null||x.User==null||x.Password==null||x.Url==null||x.Category==null||x.Notes==null||x.Totp==null)||items.Select(x=>x.Id).Distinct().Count()!=items.Count)throw new InvalidDataException("Invalid entry data.");try{items=items.Select(x=>x with{FolderPath=VaultOrganization.Folder(x.FolderPath),Tags=VaultOrganization.Tags(x.Tags)}).ToList();}catch(ArgumentException ex){throw new InvalidDataException("Invalid organization metadata.",ex);}Entries=items.AsReadOnly();salt=s;key=k;k=Array.Empty<byte>();}finally{CryptographicOperations.ZeroMemory(k);CryptographicOperations.ZeroMemory(plain);}}
    private static byte[] ReadBounded(string p){using var f=new FileStream(p,FileMode.Open,FileAccess.Read,FileShare.Read);if(f.Length>MaxBytes||f.Length<0)throw new InvalidDataException("Vault exceeds size limit.");var bytes=new byte[(int)f.Length];f.ReadExactly(bytes);return bytes;}
    public void Save(IEnumerable<VaultEntry> entries,bool creating=false){if(key==null||salt==null)throw new InvalidOperationException("Vault is locked.");var list=entries.Select(x=>x with{FolderPath=VaultOrganization.Folder(x.FolderPath),Tags=VaultOrganization.Tags(x.Tags)}).ToList();var plain=JsonSerializer.SerializeToUtf8Bytes(list);try{if(plain.Length>MaxBytes-52)throw new InvalidDataException("Vault exceeds size limit.");var blob=new byte[52+plain.Length];Magic.CopyTo(blob,0);salt.CopyTo(blob,8);RandomNumberGenerator.Fill(blob.AsSpan(24,12));using(var aes=new AesGcm(key,16))aes.Encrypt(blob.AsSpan(24,12),plain,blob.AsSpan(52),blob.AsSpan(36,16),blob.AsSpan(0,36));AtomicWrite(path,blob,creating);Entries=list.AsReadOnly();}finally{CryptographicOperations.ZeroMemory(plain);}}
    private static void AtomicWrite(string dest,byte[] bytes,bool creating){var full=Path.GetFullPath(dest);Directory.CreateDirectory(Path.GetDirectoryName(full)!);var tmp=full+"."+Guid.NewGuid().ToString("N")+".tmp";try{using(var f=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){f.Write(bytes);f.Flush(true);}if(creating)File.Move(tmp,full,false);else File.Replace(tmp,full,null);}finally{if(File.Exists(tmp))File.Delete(tmp);}}
    public void ChangePassword(string current,string replacement){
        if(key==null||salt==null)throw new InvalidOperationException("Vault is locked.");
        if(replacement.Length<12||replacement.Length>2048)throw new ArgumentException("Use a new password of 12–2048 characters.");
        var check=Derive(current,salt);try{if(!CryptographicOperations.FixedTimeEquals(check,key))throw new CryptographicException("Current password is incorrect.");}finally{CryptographicOperations.ZeroMemory(check);}
        if(string.Equals(current,replacement,StringComparison.Ordinal))throw new ArgumentException("Choose a different password.");
        var oldKey=key;var oldSalt=salt;var newSalt=RandomNumberGenerator.GetBytes(16);var newKey=Derive(replacement,newSalt);
        key=newKey;salt=newSalt;
        try{Save(Entries);}catch{key=oldKey;salt=oldSalt;CryptographicOperations.ZeroMemory(newKey);throw;}
        CryptographicOperations.ZeroMemory(oldKey);
    }
    public void Export(string dest){if(!Unlocked)throw new InvalidOperationException("Unlock first.");if(string.Equals(Path.GetFullPath(dest),Path.GetFullPath(path),StringComparison.OrdinalIgnoreCase))throw new IOException("Choose another path.");AtomicWrite(dest,ReadBounded(path),true);}
    public void Lock(){if(key!=null)CryptographicOperations.ZeroMemory(key);key=null;salt=null;Entries=Array.Empty<VaultEntry>();}
    public void Dispose()=>Lock();
}
public sealed record VaultAuditItem(Guid Id,string Title,IReadOnlyList<string> Flags);
public static class VaultTools
{
    // Local advisory heuristic, never an entropy estimate or breach check.
    public static (int Score,string Label) AssessPassword(string password)=>PasswordStudio.Assess(password);
    public static IReadOnlyList<VaultAuditItem> Audit(IEnumerable<VaultEntry> entries){
        var list=entries.ToList();var reused=list.Where(e=>e.Password.Length>0).GroupBy(e=>e.Password,StringComparer.Ordinal).Where(g=>g.Count()>1).SelectMany(g=>g.Select(e=>e.Id)).ToHashSet();var results=new List<VaultAuditItem>();
        foreach(var e in list){var flags=new List<string>();if(e.Password.Length==0)flags.Add("Missing password");else{if(AssessPassword(e.Password).Score==1)flags.Add("Potentially weak password");if(reused.Contains(e.Id))flags.Add("Reused password");}if(e.Totp.Length==0)flags.Add("No authenticator stored");else{try{var bytes=DecodeBase32(e.Totp);CryptographicOperations.ZeroMemory(bytes);}catch(FormatException){flags.Add("Invalid authenticator secret");}}if(flags.Count>0)results.Add(new(e.Id,e.Title,flags.AsReadOnly()));}return results.AsReadOnly();
    }
    public static string Password(int length=24){if(length<12||length>128)throw new ArgumentOutOfRangeException(nameof(length));return PasswordStudio.Generate(new PasswordOptions(Length:length));}
    public static byte[] DecodeBase32(string secret){var s=secret.Replace(" ","").Replace("-","").Trim().ToUpperInvariant().TrimEnd('=');if(s.Length<16||s.Length>256||s.Length%8 is 1 or 3 or 6)throw new FormatException("Enter a valid Base32 secret (at least 16 characters).");var bytes=new List<byte>();int bits=0,value=0;foreach(char c in s){int n="ABCDEFGHIJKLMNOPQRSTUVWXYZ234567".IndexOf(c);if(n<0)throw new FormatException("Invalid Base32 secret.");value=(value<<5)|n;bits+=5;if(bits>=8){bits-=8;bytes.Add((byte)(value>>bits));value&=(1<<bits)-1;}}if(value!=0)throw new FormatException("Invalid Base32 padding bits.");return bytes.ToArray();}
    public static string Totp(string secret,long unixSeconds,int digits=6){if(digits!=6&&digits!=8)throw new ArgumentOutOfRangeException(nameof(digits));var key=DecodeBase32(secret);try{Span<byte> counter=stackalloc byte[8];System.Buffers.Binary.BinaryPrimitives.WriteInt64BigEndian(counter,unixSeconds/30);var hash=HMACSHA1.HashData(key,counter);int offset=hash[^1]&15;int number=System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(hash.AsSpan(offset,4))&int.MaxValue;return (number%(digits==6?1_000_000:100_000_000)).ToString(digits==6?"D6":"D8",System.Globalization.CultureInfo.InvariantCulture);}finally{CryptographicOperations.ZeroMemory(key);}}
}
