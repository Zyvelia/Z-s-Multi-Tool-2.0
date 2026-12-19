using System.IO;
using ZMediaDownloader;
// Offline fixtures exercise the production parser; no live requests or WPF UI.
static void Require(bool ok,string message){if(!ok)throw new Exception(message);}
var legacy="""
<script>var ytInitialData = {"metadata":{"channelMetadataRenderer":{"title":"Artist","vanityChannelUrl":"https://www.youtube.com/@artist","avatar":{"thumbnails":[{"url":"https://yt3.ggpht.com/avatar"}]}}},"header":{"c4TabbedHeaderRenderer":{"banner":{"thumbnails":[{"url":"https://yt3.googleusercontent.com/banner"}]},"subscriberCountText":{"simpleText":"12K subscribers"}}}};</script>
""";
var a=ChannelArtwork.ParsePage(legacy,"");Require(a.Title=="Artist"&&a.Handle=="@artist"&&a.Avatar.EndsWith("/avatar")&&a.Banner.EndsWith("/banner")&&a.Subscribers=="12K subscribers","legacy header");
var modern="""
<script>var ytInitialData = {"metadata":{"channelMetadataRenderer":{"title":"New channel"}},"header":{"pageHeaderRenderer":{"content":{"pageHeaderViewModel":{"image":{"avatarViewModel":{"image":{"sources":[{"url":"https://yt3.googleusercontent.com/avatar"}]}}},"banner":{"imageBannerViewModel":{"image":{"sources":[{"url":"https://yt3.googleusercontent.com/banner"}]}}},"metadata":{"metadataRows":[{"metadataParts":[{"text":{"content":"@new"}},{"text":{"content":"123 subscribers"}},{"text":{"content":"42 videos"}}]}]}}}}},"contents":{"videoRenderer":{"publishedTimeText":{"simpleText":"2 days ago"}}}};</script>
""";
var b=ChannelArtwork.ParsePage(modern,"");Require(b.Avatar.EndsWith("/avatar")&&b.Banner.EndsWith("/banner")&&b.Handle=="@new"&&b.Videos=="42 videos"&&b.LatestUpload=="2 days ago","modern header");
Require(!ChannelArtwork.AllowedImage("https://yt3.ggpht.com.evil.test/a")&&!ChannelArtwork.AllowedImage("http://yt3.ggpht.com/a")&&!ChannelArtwork.AllowedImage("https://yt3.ggpht.com:444/a")&&!ChannelArtwork.AllowedImage("https://x@yt3.ggpht.com/a"),"URL allowlist");
try{ChannelArtwork.ParsePage("<html>Consent required</html>","");throw new Exception("Missing metadata accepted");}catch(InvalidDataException){}
Console.WriteLine("PASS: offline production channel artwork parser fixtures.");
// Network and filesystem helpers are deliberately not exercised in these parser fixtures.
namespace ZMediaDownloader { internal static class MusicWatcherPolicy { internal static string ChannelUrl(string url)=>throw new NotSupportedException(); } internal static class LibraryCatalog { internal static bool SafePath(string path)=>throw new NotSupportedException(); } }
