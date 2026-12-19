using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace ZSecureVault;

public sealed record PasswordOptions(int Length=24, bool Upper=true, bool Lower=true, bool Digits=true,
    bool Symbols=true, bool AvoidAmbiguous=true, string Extra="", string Exclude="");

public static class PasswordStudio
{
    private const string Uppercase="ABCDEFGHIJKLMNOPQRSTUVWXYZ", Lowercase="abcdefghijklmnopqrstuvwxyz", Numbers="0123456789";
    private const string Punctuation="!@#$%^&*_-+=?.,:;~()[]{}<>/\\|`\"'";
    private const string Ambiguous="0O1Il|`'\"";
    public const int WordCount=8192;
    private static readonly Lazy<string[]> Words=new(LoadWords);
    private static readonly HashSet<string> Common=new(StringComparer.OrdinalIgnoreCase){
        "password","passwordpassword","passw0rd","qwerty","qwertyuiop","asdfghjkl","letmein","welcome","admin","administrator","changeme","iloveyou","monkey","dragon","football","baseball","sunshine","princess","trustnoone","master","secret","login","abc","abcd","correcthorsebatterystaple","password123","123456","123456789","1234567890","123123","111111","qazwsx","zaq12wsx","1q2w3e4r","1qaz2wsx","qwerty123","p@ssw0rd","p@ssword"};
    private static string[] LoadWords(){
        using var stream=typeof(PasswordStudio).Assembly.GetManifestResourceStream("ZSecureVault.PasswordWords")??throw new InvalidOperationException("Passphrase dictionary is missing.");
        using var reader=new StreamReader(stream);var words=reader.ReadToEnd().Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries);
        if(words.Length!=WordCount||words.Distinct(StringComparer.Ordinal).Count()!=WordCount||words.Any(w=>w.Length<4||w.Length>8||w.Any(c=>c<'a'||c>'z')))throw new InvalidDataException("Passphrase dictionary is invalid.");
        return words;
    }
    public static string Generate(PasswordOptions options){
        if(options.Length<8||options.Length>128)throw new ArgumentException("Choose 8–128 characters.");
        if(options.Extra.Length>128||options.Exclude.Length>128||options.Extra.Concat(options.Exclude).Any(c=>c<33||c>126))throw new ArgumentException("Custom characters must be printable ASCII without spaces (up to 128). ");
        var excluded=options.Exclude+(options.AvoidAmbiguous?Ambiguous:"");
        string Filter(string s)=>new(s.Where(c=>!excluded.Contains(c)).Distinct().ToArray());
        var groups=new List<string>();
        if(options.Upper)groups.Add(Filter(Uppercase));if(options.Lower)groups.Add(Filter(Lowercase));if(options.Digits)groups.Add(Filter(Numbers));if(options.Symbols)groups.Add(Filter(Punctuation));
        if(groups.Any(g=>g.Length==0))throw new ArgumentException("Exclusions remove an entire selected character group.");
        var alphabet=Filter(string.Concat(groups)+options.Extra);
        if(alphabet.Length<2)throw new ArgumentException("Select at least two distinct allowed characters.");
        // Independent uniform draws, conditioned on containing every selected class. No modulo bias.
        var result=new char[options.Length];
        try{
            for(int attempt=0;attempt<4096;attempt++){
                for(int i=0;i<result.Length;i++)result[i]=alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
                if(groups.All(g=>result.Any(c=>g.Contains(c))))return new string(result);
            }
            throw new ArgumentException("These restrictions are too narrow. Increase length or relax exclusions.");
        }finally{Array.Clear(result,0,result.Length);}
    }
    public static string Passphrase(int count=6,string separator="-",bool capitalize=false){
        if(count<6||count>12)throw new ArgumentException("Choose 6–12 independently random words.");
        if(separator!="-"&&separator!=" "&&separator!="."&&separator!="_")throw new ArgumentException("Unsupported separator.");
        var words=Words.Value;var selected=new string[count];
        for(int i=0;i<count;i++){var word=words[RandomNumberGenerator.GetInt32(words.Length)];selected[i]=capitalize?char.ToUpperInvariant(word[0])+word.Substring(1):word;}
        return string.Join(separator,selected);
    }
    private static string Normalize(string s)=>new(s.ToLowerInvariant().Select(c=>c switch{'@'=>'a','0'=>'o','1'=>'i','3'=>'e','4'=>'a','5'=>'s','7'=>'t','$'=>'s',_=>c}).Where(char.IsLetterOrDigit).ToArray());
    private static bool Repeated(string s){
        // Detect repeated units including truncated repetitions, without penalizing one incidental repeated pair.
        for(int period=1;period<=Math.Min(12,s.Length/2);period++){
            int matches=0;for(int i=period;i<s.Length;i++)if(s[i]==s[i%period])matches++;
            if(matches>=Math.Max(period,(int)Math.Ceiling((s.Length-period)*0.9)))return true;
        }return false;
    }
    private static bool Sequence(string s){
        string[] rows={"abcdefghijklmnopqrstuvwxyz","01234567890","qwertyuiop","asdfghjkl","zxcvbnm","1qaz2wsx3edc4rfv5tgb"};
        int run=1;for(int i=1;i<s.Length;i++){
            int prev=i-1;bool adjacent=rows.Any(row=>{int a=row.IndexOf(s[prev]),b=row.IndexOf(s[i]);return a>=0&&b>=0&&Math.Abs(a-b)==1;});
            run=adjacent?run+1:1;if(run>=Math.Max(6,(int)Math.Ceiling(s.Length*.5)))return true;
        }return false;
    }
    public static (int Score,string Label) Assess(string password){
        if(string.IsNullOrEmpty(password))return (0,"No password");
        if(password.Length>2048)return (1,"Password exceeds supported length");
        string raw=password.ToLowerInvariant(), normalized=Normalize(raw);
        string stem=new(raw.Where(char.IsLetter).ToArray());string normalizedStem=new(normalized.Where(char.IsLetter).ToArray());
        if(Common.Contains(raw)||Common.Contains(normalized)||Common.Contains(stem)||Common.Contains(normalizedStem)||Common.Any(w=>w.Length>=6&&normalized.StartsWith(w,StringComparison.Ordinal)&&normalized.Length<=w.Length+4))return (1,"Common password or predictable variation");
        if(Repeated(raw)||(normalized.Length>=8&&Repeated(normalized)))return (1,"Repeated password pattern");
        if(Sequence(raw)||(normalized.Length>=6&&Sequence(normalized)))return (1,"Predictable keyboard or numeric sequence");
        int distinct=password.Distinct().Count();
        if(password.Length<12||distinct<5)return (1,"Potentially weak: use a longer, less repetitive password");
        if(password.All(char.IsDigit))return (2,"Numbers only: prefer a longer random password or passphrase");
        if(password.Length<16||distinct<8)return (2,"Consider a longer password with more variety");
        if(password.Length<24)return (3,"Longer password · uniqueness still matters");
        return (4,"Long password · uniqueness still matters");
    }
}
