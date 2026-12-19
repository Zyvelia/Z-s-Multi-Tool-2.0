using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using ZModuleSdk;
namespace ZMultiTool;
internal sealed class DeveloperToolsWindow : Window
{
    private readonly Func<string> sessions;
    private readonly TextBox report=new(){IsReadOnly=true,AcceptsReturn=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
    private readonly Button inspect,refresh,copy;
    private bool busy;
    internal DeveloperToolsWindow(Func<string> sessions){
        this.sessions=sessions;Title="ZMT · Developer tools";Width=780;Height=560;MinWidth=520;MinHeight=380;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty,ModuleTheme.Background);SetResourceReference(ForegroundProperty,ModuleTheme.Text);
        var grid=new Grid{Margin=new Thickness(18)};grid.RowDefinitions.Add(new(){Height=GridLength.Auto});grid.RowDefinitions.Add(new(){Height=GridLength.Auto});grid.RowDefinitions.Add(new(){Height=new GridLength(1,GridUnitType.Star)});
        var header=new StackPanel();header.Children.Add(ModuleDesign.Heading("SDK & module inspection"));var desc=ModuleDesign.Label("On demand only. Validation does not install or run code. Signature and runtime safety are not verified.");desc.TextWrapping=TextWrapping.Wrap;header.Children.Add(desc);grid.Children.Add(header);
        var tools=new WrapPanel{Margin=new Thickness(0,12,0,12)};
        refresh=ModuleDesign.Action("Session report",()=>report.Text=this.sessions());
        inspect=ModuleDesign.Action("Validate ZMod…",Inspect,ModuleDesign.PrimaryStyle);
        copy=ModuleDesign.Action("Copy report",()=>{try{Clipboard.SetText(report.Text);}catch(Exception){MessageBox.Show(this,"Clipboard is unavailable.");}});
        foreach(var b in new[]{refresh,inspect,copy}){b.Margin=new Thickness(0,0,8,4);tools.Children.Add(b);}Grid.SetRow(tools,1);grid.Children.Add(tools);
        Grid.SetRow(report,2);grid.Children.Add(report);Content=grid;report.Text=this.sessions();
        Closing+=(_,e)=>{if(busy)e.Cancel=true;};
    }
    private async void Inspect(){
        if(busy)return;var picker=new OpenFileDialog{Filter="Native module (*.zmod)|*.zmod",CheckFileExists=true};if(picker.ShowDialog(this)!=true)return;
        busy=true;inspect.IsEnabled=refresh.IsEnabled=copy.IsEnabled=false;report.Text="Validating manifest, hashes and managed metadata…";
        try{string path=picker.FileName;report.Text=await Task.Run(()=>DeveloperPackageReport.Inspect(path));}
        catch(Exception ex){report.Text="Validation failed or requires manual review: "+ex.Message+"\nNo installation performed.";}
        finally{busy=false;inspect.IsEnabled=refresh.IsEnabled=copy.IsEnabled=true;}
    }
}
