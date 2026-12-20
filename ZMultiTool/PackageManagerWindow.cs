using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
namespace ZMultiTool;
internal sealed class PackageManagerWindow : Window
{
    private readonly ModulePackages packages;
    private readonly Func<string,bool> requiresRestart,hasSession;
    private readonly Func<Window,string,bool> closeSession;
    private readonly Action<string,string> restart;
    private readonly StackPanel rows=new();
    private readonly TextBlock status=new(){TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,12,0,0)};
    private readonly TextBox search=new(){MinWidth=200};
    private readonly CheckBox installedOnly=new(){Content="Installed only",IsChecked=true,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(10,0,0,0)};
    private bool restartQueued;
    private static string DisplayName(string id)=>System.Globalization.CultureInfo.InvariantCulture.TextInfo.ToTitleCase(id.Replace('-',' '));
    internal string? OnlineUpdateId {get;private set;}
    private void OpenOnlineUpdate(string id){OnlineUpdateId=id;Close();}
    internal PackageManagerWindow(ModulePackages packages,Func<string,bool> requiresRestart,Func<string,bool> hasSession,Func<Window,string,bool> closeSession,Action<string,string> restart,string? initialId=null,string? initialOperation=null)
    {
        this.packages=packages;this.requiresRestart=requiresRestart;this.hasSession=hasSession;this.closeSession=closeSession;this.restart=restart;
        Title="ZMod Manager · Local packages";Width=940;Height=680;MinWidth=640;MinHeight=460;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        Background=(Brush)Application.Current.FindResource("Panel");Foreground=(Brush)Application.Current.FindResource("Text");
        var root=new DockPanel{Margin=new Thickness(22)};Content=root;
        var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
        top.Children.Add(new TextBlock{Text="Your ZMods",FontSize=26,FontWeight=FontWeights.SemiBold});
        top.Children.Add(new TextBlock{Text="Close module sessions, install, update, roll back or uninstall. Previously loaded executable files require a restart; module data is retained. Only import code you explicitly trust.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,12)});
        var bar=new WrapPanel();top.Children.Add(bar);bar.Children.Add(Button("+ Import .zmod",()=>Import()));bar.Children.Add(Button("Refresh",Refresh));
        var filter=new WrapPanel{Margin=new Thickness(0,8,0,0)};filter.Children.Add(new TextBlock{Text="Search modules",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(0,0,8,0)});filter.Children.Add(search);filter.Children.Add(installedOnly);top.Children.Add(filter);
        if(initialId!=null){search.Text=initialId;installedOnly.IsChecked=false;}
        search.TextChanged+=(_,__)=>Refresh();installedOnly.Checked+=(_,__)=>Refresh();installedOnly.Unchecked+=(_,__)=>Refresh();
        DockPanel.SetDock(status,Dock.Bottom);root.Children.Add(status);
        root.Children.Add(new ScrollViewer{Content=rows,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,CanContentScroll=false,Margin=new Thickness(0,12,0,0)});Refresh();
        // Resume only by showing the relevant confirmation/chooser, never silently mutating packages on startup.
        if(initialId!=null&&initialOperation!=null){bool resumed=false;ContentRendered+=(_,__)=>{if(resumed)return;resumed=true;if(initialOperation=="uninstall"&&packages.HasInstalled(initialId))Uninstall(initialId);else if(initialOperation=="rollback"&&packages.HasPrevious(initialId))Rollback(initialId);else if(initialOperation=="update")Import(initialId);};}
    }
    private static Button Button(string title,Action action){var b=new Button{Content=title,Margin=new Thickness(0,0,8,4),Padding=new Thickness(12,7,12,7)};b.Click+=(_,__)=>action();return b;}
    private bool Confirm(string message)=>MessageBox.Show(this,message,"Confirm local module operation",MessageBoxButton.YesNo,MessageBoxImage.Warning)==MessageBoxResult.Yes;
    private void Run(Action a){try{a();if(!restartQueued)Refresh();}catch(Exception e){App.WriteDiagnostic("Local ZMod operation",e);status.Text="Operation failed: "+e.Message;MessageBox.Show(this,e.Message,"ZMod operation failed",MessageBoxButton.OK,MessageBoxImage.Error);if(!restartQueued)Refresh();}}
    private void Refresh(){
        rows.Children.Clear();string query=search.Text.Trim();
        foreach(var id in packages.InventoryIds()){
            if(ModulePackages.CurrentId(id)!=id)continue;
            bool installed=packages.HasInstalled(id),previous=packages.HasPrevious(id),active=hasSession(id),locked=requiresRestart(id);
            if(installedOnly.IsChecked==true&&!installed&&!previous&&!active)continue;
            if(query.Length>0&&!id.Contains(query,StringComparison.OrdinalIgnoreCase)&&!DisplayName(id).Contains(query,StringComparison.OrdinalIgnoreCase))continue;
            var border=new Border{CornerRadius=new CornerRadius(10),BorderThickness=new Thickness(1),BorderBrush=(Brush)Application.Current.FindResource("BorderBrush"),Padding=new Thickness(12),Margin=new Thickness(0,0,0,8)};rows.Children.Add(border);
            var panel=new StackPanel();border.Child=panel;
            panel.Children.Add(new TextBlock{Text=DisplayName(id),FontSize=16,FontWeight=FontWeights.SemiBold});
            panel.Children.Add(new TextBlock{Text=packages.VersionOf(id)+" · "+(active?"Session active":locked?"Session closed / restart required for changes":installed?"Ready to manage":"Not installed"),FontSize=12,Foreground=(Brush)Application.Current.FindResource("Muted"),Margin=new Thickness(0,4,0,8)});
            var actions=new WrapPanel();panel.Children.Add(actions);
            if(active)actions.Children.Add(Button("Close module session",()=>Run(()=>{if(Confirm("Close "+id+" and stop its background activity?")){status.Text=closeSession(this,id)?id+" session closed. Restart is required before changing its DLLs.":"Module closure cancelled.";}})));
            if(installed){actions.Children.Add(Button(locked?"Check online update (restart if needed)":"Update from marketplace",()=>OpenOnlineUpdate(id)));actions.Children.Add(Button("Import local package / repair",()=>Import(id)));actions.Children.Add(Button(locked?"Restart to uninstall":"Uninstall",()=>Uninstall(id)));}
            if(previous)actions.Children.Add(Button(locked?"Restart to roll back":"Roll back",()=>Rollback(id)));
        }
        if(rows.Children.Count==0)rows.Children.Add(new TextBlock{Text="No matching installed modules. Import a trusted .zmod, clear your search or turn off Installed only.",Margin=new Thickness(8),Foreground=(Brush)Application.Current.FindResource("Muted")});
    }
    private bool RestartIfRequired(string id,string operation){
        if(!requiresRestart(id))return false;
        if(!Confirm($"{id} has been loaded in this ZMT session. Close its session and restart ZMT to continue {operation}?\n\nAll open module sessions will close if their shutdown checks allow it. You will review the operation again after restart. No files are changed now."))return true;
        if(!closeSession(this,id)){status.Text="Module closure cancelled.";return true;}
        restart(id,operation);restartQueued=true;Close();return true;
    }
    private void Uninstall(string id)=>Run(()=>{if(RestartIfRequired(id,"uninstall"))return;if(Confirm("Remove "+id+" executable files? Module data is retained. The rollback copy is also removed.")){packages.Uninstall(id);status.Text=id+" removed.";}});
    private void Rollback(string id)=>Run(()=>{if(RestartIfRequired(id,"rollback"))return;if(Confirm("Restore the previous executable version of "+id+"? User data will not be rolled back.")){packages.Rollback(id);status.Text=id+" rolled back.";}});
    private void Import(string? expectedId=null){
        if(expectedId!=null&&RestartIfRequired(expectedId,"update"))return;
        var picker=new OpenFileDialog{Title="Select a trusted native ZMod",Filter="Native ZMod (*.zmod)|*.zmod"};if(picker.ShowDialog(this)!=true)return;Run(()=>{
            using var p=packages.Prepare(picker.FileName);if(expectedId!=null&&p.Rule.Id!=expectedId)throw new InvalidOperationException("Select a package for "+expectedId+".");
            if(RestartIfRequired(p.Rule.Id,"update"))return;
            string old=packages.VersionOf(p.Rule.Id);string mode=packages.HasInstalled(p.Rule.Id)?"Replace / update":"Install";
            if(!Confirm($"{mode} {p.Rule.Id}?\nCurrent: {old}\nPackage version: {p.Version}\n\nArchive SHA-256: {p.Digest}\n\nThis is unsigned executable code that will run with your Windows permissions. Continue only if you trust its source."))return;
            packages.Commit(p);status.Text=$"{p.Rule.Id} {p.Version} installed. Open it from Workspace or Modules.";
        });
    }
}
