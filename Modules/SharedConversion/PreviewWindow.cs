using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using ZModuleSdk;
namespace ZConversion;
internal sealed class PreviewWindow : Window
{
 public string? Crop {get;private set;}
 static BitmapImage Load(byte[] bytes){using var stream=new MemoryStream(bytes,false);var bmp=new BitmapImage();bmp.BeginInit();bmp.CacheOption=BitmapCacheOption.OnLoad;bmp.StreamSource=stream;bmp.EndInit();bmp.Freeze();return bmp;}
 public PreviewWindow(Window owner,FramePreview frame,bool allowCrop)
 {
  Owner=owner;Title="Creative Studio · Frame preview";Width=1020;Height=525;MinWidth=620;MinHeight=400;WindowStartupLocation=WindowStartupLocation.CenterOwner;SetResourceReference(BackgroundProperty,ModuleTheme.Background);SetResourceReference(ForegroundProperty,ModuleTheme.Text);
  var root=new DockPanel{Margin=new Thickness(16)};Content=root;var heading=ModuleDesign.Heading("Before / after · frame preview");DockPanel.SetDock(heading,Dock.Top);root.Children.Add(heading);
  var footer=new StackPanel();DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);var note=ModuleDesign.Label(allowCrop?"Drag on the original to select a crop, then apply and preview again. Crop is applied before rotation.":"A single decoded frame at the selected start time. Encoding quality, GIF palette and final compression are not simulated.");note.TextWrapping=TextWrapping.Wrap;footer.Children.Add(note);var buttons=new WrapPanel();footer.Children.Add(buttons);var apply=ModuleDesign.Action("Apply selected crop",()=>{if(Crop!=null)DialogResult=true;},ModuleDesign.PrimaryStyle);apply.IsEnabled=false;if(allowCrop)buttons.Children.Add(apply);buttons.Children.Add(ModuleDesign.Action("Close",()=>Close()));
  var grid=new Grid();grid.ColumnDefinitions.Add(new());grid.ColumnDefinitions.Add(new());root.Children.Add(grid);
  var before=Load(frame.Original);var after=Load(frame.Processed);
  Grid Pane(string label,BitmapImage bmp,int column){var panel=new DockPanel{Margin=new Thickness(4)};var caption=ModuleDesign.Label(label);DockPanel.SetDock(caption,Dock.Top);panel.Children.Add(caption);var surface=new Grid{Background=Brushes.Black,ClipToBounds=true};surface.Children.Add(new Image{Source=bmp,Stretch=Stretch.Uniform});panel.Children.Add(surface);Grid.SetColumn(panel,column);grid.Children.Add(panel);return surface;}
  var source=Pane($"Original · {frame.Width} × {frame.Height}",before,0);Pane("Processed filter preview",after,1);if(!allowCrop)return;
  var overlay=new Canvas{IsHitTestVisible=false};source.Children.Add(overlay);var rect=new Rectangle{Stroke=Brushes.Violet,StrokeThickness=2,Fill=new SolidColorBrush(Color.FromArgb(45,180,100,250)),Visibility=Visibility.Collapsed};overlay.Children.Add(rect);
  Point? anchor=null;Rect Bounds(){double w=source.ActualWidth,h=source.ActualHeight;double scale=Math.Min(w/before.PixelWidth,h/before.PixelHeight);double iw=before.PixelWidth*scale,ih=before.PixelHeight*scale;return new Rect((w-iw)/2,(h-ih)/2,iw,ih);}
  Point Clamp(Point p,Rect b)=>new(Math.Clamp(p.X,b.Left,b.Right),Math.Clamp(p.Y,b.Top,b.Bottom));
  void Update(Point point){if(anchor is not Point a)return;var b=Bounds();if(b.Width<=0||b.Height<=0)return;var p=Clamp(point,b);var l=Math.Min(a.X,p.X);var t=Math.Min(a.Y,p.Y);var rr=Math.Max(a.X,p.X);var bb=Math.Max(a.Y,p.Y);Canvas.SetLeft(rect,l);Canvas.SetTop(rect,t);rect.Width=rr-l;rect.Height=bb-t;rect.Visibility=Visibility.Visible;int x=(int)Math.Floor((l-b.Left)/b.Width*frame.Width),y=(int)Math.Floor((t-b.Top)/b.Height*frame.Height);int right=Math.Min(frame.Width,(int)Math.Ceiling((rr-b.Left)/b.Width*frame.Width)),bottom=Math.Min(frame.Height,(int)Math.Ceiling((bb-b.Top)/b.Height*frame.Height));int w=right-x,h=bottom-y;Crop=w>=2&&h>=2&&w<=32768&&h<=32768&&x>=0&&y>=0&&x<=32768&&y<=32768?$"{w}:{h}:{x}:{y}":null;apply.IsEnabled=Crop!=null;note.Text=Crop==null?"Drag a larger region within the supported crop bounds.":$"Crop: {w} × {h} at {x}, {y}. Apply to use these source coordinates.";}
  source.MouseLeftButtonDown+=(_,e)=>{var b=Bounds();var p=e.GetPosition(source);if(b.Width<=0||b.Height<=0||!b.Contains(p))return;anchor=p;source.CaptureMouse();Update(p);e.Handled=true;};source.MouseMove+=(_,e)=>{if(anchor!=null&&source.IsMouseCaptured)Update(e.GetPosition(source));};source.MouseLeftButtonUp+=(_,e)=>{if(anchor==null)return;Update(e.GetPosition(source));anchor=null;source.ReleaseMouseCapture();};source.LostMouseCapture+=(_,_)=>anchor=null;source.SizeChanged+=(_,_)=>{anchor=null;source.ReleaseMouseCapture();rect.Visibility=Visibility.Collapsed;Crop=null;apply.IsEnabled=false;};
 }
}
