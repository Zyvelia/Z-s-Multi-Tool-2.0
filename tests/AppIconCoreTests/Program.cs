using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ZApplicationManager;

internal static class Program
{
    static void Check(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine("PASS: "+label);}
    [STAThread]
    static void Main()
    {
        var parsed=LocalAppIcons.ParseReference("@\"C:\\Program Files\\Example\\example.dll\",-123");
        Check(parsed is { } value&&value.Path==@"C:\Program Files\Example\example.dll"&&value.Index==-123,"quoted indirect resource and negative index");
        Check(LocalAppIcons.ParseReference("C:\\Example.exe,2")?.Index==2,"positive index");
        Check(LocalAppIcons.ParseReference("C:\\Example.exe,999999999999999999999")==null,"overflowing resource index");
        Check(LocalAppIcons.ParseReference(" ")==null,"empty reference");
        Check(LocalAppIcons.ParseReference(@"%SystemRoot%\System32\shell32.dll,0")?.Path.StartsWith(Environment.GetEnvironmentVariable("SystemRoot")!,StringComparison.OrdinalIgnoreCase)==true,"environment expansion");
        var root=Path.Combine(Path.GetTempPath(),"ZmtIconTests-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
        try
        {
            var file=Path.Combine(root,"fixture.png");var cache=Path.Combine(root,"cache");
            void Write(byte color){var bitmap=BitmapSource.Create(24,24,96,96,PixelFormats.Bgra32,null,Enumerable.Range(0,24*24*4).Select(i=>i%4==3?(byte)255:color).ToArray(),96);var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));using var stream=File.Create(file);encoder.Save(stream);}
            Write(10);var fixture=new InstalledApp("Zmt test fixture","1","Test","Test","",file);
            var first=new LocalAppIcons(false,CancellationToken.None,cache).Resolve(fixture);
            Check(first is {IsFrozen:true,PixelWidth:24},"valid frozen image");
            Check(Directory.GetFiles(cache,"*.png").Length==1,"persistent cache entry");
            var second=new LocalAppIcons(false,CancellationToken.None,cache).Resolve(fixture);Check(second?.PixelWidth==24,"cache reuse");
            Write(230);File.SetLastWriteTimeUtc(file,DateTime.UtcNow.AddSeconds(10));
            var third=new LocalAppIcons(false,CancellationToken.None,cache).Resolve(fixture);
            Check(third!=null&&Directory.GetFiles(cache,"*.png").Length==2,"source timestamp invalidation");
            var invalid=new InstalledApp("Zmt nonexistent fixture","1","Test","Test","",@"\\invalid-host\share\icon.png");
            Check(new LocalAppIcons(false,CancellationToken.None,cache).Resolve(invalid)==null,"UNC reference rejected");
            using var cts=new CancellationTokenSource();cts.Cancel();try{new LocalAppIcons(false,cts.Token,cache).Resolve(fixture);throw new Exception("Cancellation ignored");}catch(OperationCanceledException){Console.WriteLine("PASS: cancellation");}
        }
        finally {Directory.Delete(root,true);}
    }
}
