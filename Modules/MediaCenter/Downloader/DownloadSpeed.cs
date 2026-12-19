using System.Globalization;
using System.Text.RegularExpressions;
namespace ZMediaDownloader;
internal static class DownloadSpeed
{
    internal static string FormatRate(double? value)
    {
        if(value is not double n||!double.IsFinite(n)||n<0)return "—";
        string[] units={"B/s","KiB/s","MiB/s","GiB/s","TiB/s"};int i=0;
        while(n>=1024&&i<units.Length-1){n/=1024;i++;}
        return n.ToString("0.##",CultureInfo.InvariantCulture)+" "+units[i];
    }
    internal static string FormatEta(double? value)
    {
        if(value is not double seconds||!double.IsFinite(seconds)||seconds<0||seconds>3153600000)return "—";
        long n=(long)Math.Ceiling(seconds);long hours=n/3600;
        return hours>0?FormattableString.Invariant($"{hours}:{n/60%60:00}:{n%60:00}"):FormattableString.Invariant($"{n/60:00}:{n%60:00}");
    }
    internal static double? BytesPerSecond(string value)
    {
        var match=Regex.Match(value.Trim(),@"^(\d+(?:\.\d+)?)\s*(B|KiB|MiB|GiB|TiB|KB|MB|GB|TB)/s$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        if(!match.Success||!double.TryParse(match.Groups[1].Value,NumberStyles.Float,CultureInfo.InvariantCulture,out var n)||!double.IsFinite(n))return null;
        double factor=match.Groups[2].Value.ToUpperInvariant() switch {"B"=>1,"KIB"=>1024,"MIB"=>1048576,"GIB"=>1073741824,"TIB"=>1099511627776,"KB"=>1000,"MB"=>1000000,"GB"=>1000000000,"TB"=>1000000000000,_=>0};
        double result=n*factor;return double.IsFinite(result)?result:null;
    }
}
