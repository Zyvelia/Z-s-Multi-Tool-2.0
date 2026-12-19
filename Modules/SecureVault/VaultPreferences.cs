using System;
using System.IO;
using System.Text.Json;

namespace ZSecureVault;

public enum VaultAnimationQuality { Off, Low, Balanced, High }

// Only non-secret preferences. Never serialize credentials, paths to backups or custom character text.
public sealed record VaultPreferences
{
    public VaultAnimationQuality Quality {get;init;}=VaultAnimationQuality.Balanced;
    public int IdleMinutes {get;init;}=2;
    public int ClipboardSeconds {get;init;}=30;
    public bool LockOnMinimize {get;init;}=true;
    public bool LockOnNavigation {get;init;}=true;
    public bool PrivacyByDefault {get;init;}
    public int GeneratorMode {get;init;}
    public int GeneratorLength {get;init;}=24;
    public bool Upper {get;init;}=true;
    public bool Lower {get;init;}=true;
    public bool Digits {get;init;}=true;
    public bool Symbols {get;init;}=true;
    public bool AvoidAmbiguous {get;init;}=true;
    public int Words {get;init;}=6;
    public int Separator {get;init;}
    public bool Capitalize {get;init;}
    public static readonly int[] IdleChoices={1,2,5,10,15,30,60};
    public static readonly int[] ClipboardChoices={10,15,30,60,120};
    public VaultPreferences Normalize()=>this with {
        Quality=Enum.IsDefined(Quality)?Quality:VaultAnimationQuality.Balanced,
        IdleMinutes=Array.IndexOf(IdleChoices,IdleMinutes)>=0?IdleMinutes:2,
        ClipboardSeconds=Array.IndexOf(ClipboardChoices,ClipboardSeconds)>=0?ClipboardSeconds:30,
        GeneratorMode=Math.Clamp(GeneratorMode,0,1),GeneratorLength=Math.Clamp(GeneratorLength,8,128),
        Words=Math.Clamp(Words,6,12),Separator=Math.Clamp(Separator,0,3)
    };
    public static VaultPreferences Load(string path){
        try{if(!File.Exists(path))return new();using var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read);if(input.Length>16384)return new();return (JsonSerializer.Deserialize<VaultPreferences>(input)??new()).Normalize();}catch{return new();}
    }
    public void Save(string path){
        string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try{using(var output=new FileStream(temp,FileMode.CreateNew,FileAccess.Write,FileShare.None)){JsonSerializer.Serialize(output,Normalize(),new JsonSerializerOptions{WriteIndented=true});output.Flush(true);}File.Move(temp,path,true);}
        finally{if(File.Exists(temp))File.Delete(temp);}
    }
    public bool ShouldLock(bool hidden,bool minimized,TimeSpan idle)=>
        (hidden&&LockOnNavigation)||(minimized&&LockOnMinimize)||idle>=TimeSpan.FromMinutes(IdleMinutes);
}
