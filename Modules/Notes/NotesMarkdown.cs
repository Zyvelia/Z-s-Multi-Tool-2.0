using System.Text.RegularExpressions;
namespace ZNotes;
// Source offsets are UTF-16 offsets into the original editor text, including CRLF.
internal static class NotesMarkdown {
 internal record Line(string Text,int Offset);
 internal static IEnumerable<Line> Lines(string text){int start=0;while(start<text.Length){int end=text.IndexOf('\n',start);if(end<0)end=text.Length;int len=end-start;if(len>0&&text[start+len-1]=='\r')len--;yield return new(text.Substring(start,len),start);start=end+1;}}
 internal static readonly Regex Task=new(@"^(?<indent>[ \t]*)(?:[-+*]|\d+[.)])\s+\[(?<mark>[ xX])\]\s+(?<text>.*)$");
 internal static readonly Regex List=new(@"^(?<indent>[ \t]*)(?<marker>[-+*]|\d+[.)])\s+(?<text>.*)$");
 internal static readonly Regex Heading=new(@"^(#{1,6})[ \t]+(.*)$");
 internal static readonly Regex Fence=new(@"^ {0,3}(`{3,}|~{3,})\s*(.*)$");
 internal static bool IsClosingFence(string text,string fence){var s=text.Trim();return s.Length>=fence.Length&&s.All(c=>c==fence[0]);}
 internal static string[] Cells(string text){var s=text.Trim();if(s.StartsWith('|'))s=s[1..];if(s.EndsWith('|')&&!s.EndsWith(@"\|"))s=s[..^1];return Regex.Split(s,@"(?<!\\)\|").Select(x=>x.Trim().Replace(@"\|","|")).ToArray();}
 internal static bool TableHeader(string header,string rule){if(!header.Contains('|')||!rule.Contains('|'))return false;var h=Cells(header);var r=Cells(rule);return h.Length is >=2 and <=16&&h.Length==r.Length&&r.All(x=>Regex.IsMatch(x,@"^:?-{3,}:?$"));}
 internal static string? ToggleTask(string current,string rendered,int offset){if(!string.Equals(current,rendered,StringComparison.Ordinal)||offset<0||offset>=current.Length||current[offset] is not (' ' or 'x' or 'X'))return null;return current[..offset]+(current[offset]==' '?'x':' ')+current[(offset+1)..];}
}
