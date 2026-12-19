using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using VectorPath = System.Windows.Shapes.Path;

namespace ZModuleSdk;

// Opt-in presentation helpers; no I/O, timers, module permissions or data ownership.
// Requires the v5.2.3 host for the shared style keys. Existing SDK 1 ABI is unchanged.
public static class ModuleDesign
{
    public const string ButtonStyle="Z.Module.Button", PrimaryStyle="Z.Module.Primary", QuietStyle="Z.Module.Quiet", DangerStyle="Z.Module.Danger", PanelStyle="Z.Module.Panel", HeadingStyle="Z.Module.Heading", LabelStyle="Z.Module.Label", InputStyle="Z.Module.Input", ListStyle="Z.Module.List", ProgressStyle="Z.Module.Progress";
    public static T Use<T>(T element,string key) where T:FrameworkElement
    { element.SetResourceReference(FrameworkElement.StyleProperty,key); return element; }
    public static TextBlock Heading(string text)=>Use(new TextBlock{Text=text},HeadingStyle);
    public static TextBlock Label(string text)=>Use(new TextBlock{Text=text},LabelStyle);
    public static Border Card(UIElement content)=>Use(new Border{Child=content},PanelStyle);
    public static Button Action(string label,Action action,string style=ButtonStyle)
    { var b=Use(new Button{Content=label},style);b.Click+=(_,_)=>action();return b; }
    public static TextBox Input(string text="")=>Use(new TextBox{Text=text},InputStyle);
    public static ProgressBar Progress(bool busy=false,double value=0)=>Use(new ProgressBar{Minimum=0,Maximum=100,Value=Math.Clamp(value,0,100),IsIndeterminate=busy},ProgressStyle);
    public static FrameworkElement Icon(string name,double size=20)
    {
        string geometry=name switch {
            "search"=>"M 10,3 A 7,7 0 1 0 10,17 A 7,7 0 1 0 10,3 M 15,15 L 22,22",
            "folder"=>"M 3,6 L 10,6 13,9 21,9 21,20 3,20 Z M 3,9 L 13,9",
            "check"=>"M 4,12 L 9,17 20,6",
            "plus"=>"M 12,4 L 12,20 M 4,12 L 20,12",
            "play"=>"M 7,4 L 20,12 7,20 Z",
            "lock"=>"M 5,11 L 19,11 19,21 5,21 Z M 8,11 L 8,7 A 4,4 0 0 1 16,7 L 16,11 M 12,15 L 12,18",
            _=>"M 4,4 L 20,4 20,20 4,20 Z"
        };
        var icon=new VectorPath{Data=Geometry.Parse(geometry),StrokeThickness=1.7,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round,Stretch=Stretch.Uniform,Width=size,Height=size,IsHitTestVisible=false};
        icon.SetResourceReference(VectorPath.StrokeProperty,ModuleTheme.Accent);return icon;
    }
    // Native owner-bound dialogs retain OS keyboard/accessibility behavior.
    public static bool Confirm(Window owner,string title,string message)=>MessageBox.Show(owner,message,title,MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)==MessageBoxResult.Yes;
    public static void Inform(Window owner,string title,string message)=>MessageBox.Show(owner,message,title,MessageBoxButton.OK,MessageBoxImage.Information);
}
