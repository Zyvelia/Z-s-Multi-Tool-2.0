using System.Windows;
using System.Windows.Controls;

namespace ZMultiTool;
public partial class MainWindow
{
    private bool paletteOpen;
    private void OpenCommandPalette(object sender,RoutedEventArgs e)
    {
        if(!ready||workspaceClosing||paletteOpen||PackageSessionOpen)return;
        paletteOpen=true;
        try
        {
            var commands=new List<PaletteCommand>();
            void Add(string id,string title,string detail,string keywords,Action run)=>commands.Add(new(id,title,detail,keywords,run));
            foreach(var (target,label) in new[]{("Home","Workspace"),("Catalog","Tools"),("Marketplace","Marketplace"),("Installed","Installed modules"),("Favorites","Favorites"),("Activity","Task center"),("Appearance","Theme Studio"),("Settings","Settings"),("Live Server","Mobile Link (native integration)")})
                Add("page:"+target,"Go to "+label,"Navigation · "+label,target,()=>ShowPage(target));
            if(!App.SafeMode)
            {
                Add("toggle-pinned",Layout.PinnedOnly?"Show all home modules":"Show only pinned home modules","Workspace · current profile","dashboard minimal favorites shortcuts",TogglePinnedDashboard);
                Add("edit","Personalize workspace","Edit profiles, sections and card layout","customize presets",()=>EditWorkspace(this,new RoutedEventArgs()));
                for(int i=0;i<layouts.Profiles.Count;i++){int index=i;var name=layouts.Profiles[i].Name;Add("profile:"+i,"Switch profile · "+name,"Workspace profile","layout preset",()=>ApplyPaletteProfile(index));}
                // Cached inventory only: no file hashing, network or module activation during search.
                var installed=workspaceInventory.GroupBy(m=>m.Id,StringComparer.Ordinal).Select(g=>g.First()).ToArray();
                Add("content-search","Search local content","Optional · Select sources before searching","songs artists albums notes games software ROM servers",()=>OpenContentSearch(installed));
                var ids=installed.Select(m=>m.Id).ToHashSet(StringComparer.Ordinal);
                foreach(var m in installed)
                    foreach(var tool in WorkspaceTools.For(m.Id,m.DisplayVersion))
                        Add("tool:"+m.Id+":"+tool.Id,tool.Title,"Direct tool · "+m.Name,tool.Keywords,()=>LaunchWorkspaceTool(m.Id,tool.Id));
                foreach(var m in installed.OrderByDescending(m=>Layout.Shortcuts.Contains(m.Id)).ThenBy(m=>m.Name,StringComparer.OrdinalIgnoreCase))
                    Add("module:"+m.Id,"Open · "+m.Name,"Installed · "+m.Category,m.Id+" "+m.Description+" "+WorkspaceTools.Aliases(m.Id),()=>ModuleDetails(new Button{Tag=m},new RoutedEventArgs()));
                foreach(var m in entries.Where(m=>!ids.Contains(m.Id)).GroupBy(m=>m.Id,StringComparer.Ordinal).Select(g=>g.First()))
                    Add("catalog:"+m.Id,"View · "+m.Name,"Cached marketplace · "+m.Category,m.Id+" "+m.Description+" "+m.Publisher,()=>ModuleDetails(new Button{Tag=m},new RoutedEventArgs()));
            }
            var dialog=new CommandPaletteWindow(this,commands.ToArray());
            if(dialog.ShowDialog()==true&&!workspaceClosing)dialog.Selected?.Execute();
        }
        catch(Exception ex){App.WriteDiagnostic("Command palette",ex);MessageBox.Show(this,ex.Message,"Command palette");}
        finally{paletteOpen=false;}
    }
    private void LaunchWorkspaceTool(string moduleId,string toolId)
    {
        if(App.SafeMode||workspaceClosing||PackageSessionOpen)return;
        native.OpenTool(this,moduleId,toolId);RefreshDock();
    }
    private void OpenContentSearch(ModuleEntry[] installed)
    {
        if(App.SafeMode||workspaceClosing||PackageSessionOpen)return;
        var dialog=new ContentSearchWindow(this,dataDir,installed);
        if(dialog.ShowDialog()==true&&!workspaceClosing&&dialog.Selected is ContentHit hit&&installed.FirstOrDefault(m=>m.Id==hit.ModuleId&&m.Installed) is ModuleEntry module)
            ModuleDetails(new Button{Tag=module},new RoutedEventArgs());
    }
    private void ApplyPaletteProfile(int index)
    {
        if(App.SafeMode||index<0||index>=layouts.Profiles.Count)return;
        var next=WorkspaceLayouts.Copy(layouts);next.Active=index;WorkspaceLayouts.Save(LayoutFile,next);layouts=next;ShowPage("Home");Log("Workspace switched: "+Layout.Name);
    }
}
