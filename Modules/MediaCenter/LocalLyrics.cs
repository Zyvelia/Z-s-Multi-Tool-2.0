using System.IO;
using System.Globalization;
using System.Text.RegularExpressions;

namespace ZMediaCenter;

internal sealed record LyricLine(double? Seconds,string Text);
internal sealed class LocalLyrics
{
    internal const int MaxChars=262144, MaxLines=10000;
    private static readonly Regex Stamp=new(@"\[(\d{1,5}):(\d{2})(?:[.:](\d{1,3}))?\]",RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100));
    private static readonly Regex Offset=new(@"^\[offset:([+-]?\d{1,9})\]\s*$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100));
    private static readonly Regex Tag=new(@"^\[[a-z]+:.*\]\s*$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(100));
    internal IReadOnlyList<LyricLine> Lines {get;}
    internal bool Timed {get;}
    private LocalLyrics(IReadOnlyList<LyricLine> lines,bool timed){Lines=lines;Timed=timed;}
    internal static LocalLyrics Parse(string text){
        if(text.Length>MaxChars)throw new InvalidDataException("Lyrics exceed the text limit.");
        var lines=new List<LyricLine>();var plain=new List<LyricLine>();double offset=0;
        foreach(var raw in text.Replace("\r\n","\n").Replace('\r','\n').Split('\n').Take(MaxLines)){
            var line=raw.Trim();var match=Offset.Match(line);
            if(match.Success){if(int.TryParse(match.Groups[1].Value,NumberStyles.Integer,CultureInfo.InvariantCulture,out var ms))offset=Math.Clamp(ms,-3600000,3600000)/1000d;continue;}
            if(Tag.IsMatch(line))continue;
            var stamps=Stamp.Matches(line);if(stamps.Count==0){if(line.Length>0)plain.Add(new(null,line));continue;}
            var lyric=Stamp.Replace(line,"").Trim();
            foreach(Match stamp in stamps){if(lines.Count>=MaxLines)break;var min=int.Parse(stamp.Groups[1].Value,CultureInfo.InvariantCulture);var sec=int.Parse(stamp.Groups[2].Value,CultureInfo.InvariantCulture);if(sec>=60)continue;var fraction=stamp.Groups[3].Value;double sub=fraction.Length==0?0:int.Parse(fraction,CultureInfo.InvariantCulture)/Math.Pow(10,fraction.Length);lines.Add(new(min*60d+sec+sub,lyric));}
        }
        if(lines.Count==0)return new(plain,false);
        return new(lines.Select(l=>new LyricLine(Math.Max(0,l.Seconds!.Value+offset),l.Text)).OrderBy(l=>l.Seconds).ToArray(),true);
    }
    internal int ActiveIndex(double position){if(!Timed||!double.IsFinite(position))return -1;int lo=0,hi=Lines.Count;while(lo<hi){int mid=lo+(hi-lo)/2;if(Lines[mid].Seconds!.Value<=position)lo=mid+1;else hi=mid;}return lo-1;}
}
