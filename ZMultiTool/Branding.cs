using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
namespace ZMultiTool;
internal static class Branding
{
    private static readonly Lazy<BitmapImage> Logo = new(()=>Load("ZMultiTool.logo.png",256));
    internal static BitmapImage Load(string name,int width=0)
    {
        var bitmap=new BitmapImage();bitmap.BeginInit();bitmap.UriSource=new Uri("pack://application:,,,/ZMultiTool;component/Assets/"+name);bitmap.CacheOption=BitmapCacheOption.OnLoad;if(width>0)bitmap.DecodePixelWidth=width;bitmap.EndInit();bitmap.Freeze();return bitmap;
    }
    internal static Image Mark(double size)=>new(){Source=Logo.Value,Width=size,Height=size,Stretch=System.Windows.Media.Stretch.Uniform,IsHitTestVisible=false,VerticalAlignment=VerticalAlignment.Center};
    internal static void Apply(Window window){if(window.Icon==null)try{window.Icon=Logo.Value;}catch(Exception ex){App.WriteDiagnostic("Brand icon unavailable",ex);}}
}
