using System.Windows;
using System.Windows.Controls;
using ZModuleSdk;
namespace ZConversion;
internal sealed class TrimWindow : Window
{
 public double Start {get;private set;} public double Duration {get;private set;}
 public TrimWindow(Window owner,double total,double start,double duration){Owner=owner;Title="Trim range";Width=580;Height=300;MinWidth=420;WindowStartupLocation=WindowStartupLocation.CenterOwner;SetResourceReference(BackgroundProperty,ModuleTheme.Background);SetResourceReference(ForegroundProperty,ModuleTheme.Text);var panel=new StackPanel{Margin=new Thickness(18)};Content=panel;panel.Children.Add(ModuleDesign.Heading("Select start and end"));panel.Children.Add(ModuleDesign.Label($"Source length: {total:0.###} seconds"));var a=new Slider{Minimum=0,Maximum=total,Value=Math.Clamp(double.IsFinite(start)?start:0,0,total)};var b=new Slider{Minimum=0,Maximum=total,Value=total};if(double.IsFinite(duration)&&duration>0)b.Value=Math.Min(total,a.Value+duration);var text=ModuleDesign.Label("");panel.Children.Add(ModuleDesign.Label("Start"));panel.Children.Add(a);panel.Children.Add(ModuleDesign.Label("End"));panel.Children.Add(b);panel.Children.Add(text);var apply=ModuleDesign.Action("Apply trim",()=>{Start=a.Value;Duration=b.Value-a.Value;DialogResult=true;},ModuleDesign.PrimaryStyle);panel.Children.Add(apply);void Update(){text.Text=$"{a.Value:0.###}s → {b.Value:0.###}s · {Math.Max(0,b.Value-a.Value):0.###}s selected";apply.IsEnabled=b.Value-a.Value>=0.001;}a.ValueChanged+=(_,_)=>Update();b.ValueChanged+=(_,_)=>Update();Update();}
}
