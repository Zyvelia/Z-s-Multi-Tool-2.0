using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace ZMultiTool;
public partial class MainWindow
{
    private WorkspaceLayouts layouts=new();
    private WorkspaceLayout Layout=>layouts.Current;
    private string? selectedCollection;
    private string LayoutFile=>Path.Combine(dataDir,"settings","workspace-layouts.json");
    private List<ModuleEntry> workspaceInventory=new();
    private Point dragOrigin;
    private string? dragId;
    private bool dragging, syncingProfiles;
    private const string DragFormat="ZMultiTool.WorkspaceCard.v1";
    private void LoadLayouts(){try{if(File.Exists(LayoutFile))layouts=WorkspaceLayouts.Load(LayoutFile);}catch(Exception ex){App.WriteDiagnostic("Workspace layouts",ex);Log("Layout unavailable; using default. Original file retained until you apply a layout.");}}
    private void EditWorkspace(object sender,RoutedEventArgs e){try{var dlg=new WorkspaceLayoutWindow(this,layouts,native.Installed());if(dlg.ShowDialog()!=true)return;WorkspaceLayouts.Save(LayoutFile,dlg.Result);layouts=dlg.Result;selectedCollection=null;ShowPage("Home");Log("Workspace applied: "+Layout.Name);}catch(Exception ex){App.WriteDiagnostic("Workspace layout editor",ex);MessageBox.Show(this,ex.Message,"Workspace layout");}}
    private void ApplyWorkspaceSections(){
        bool home=page=="Home";
        BannerFrame.Visibility=Layout.Banner?Visibility.Visible:Visibility.Collapsed;
        HomeStatusPanel.Visibility=Layout.Status?Visibility.Visible:Visibility.Collapsed;
        WorkspaceProfileBar.Visibility=home?Visibility.Visible:Visibility.Collapsed;
        WorkspaceProfileLabel.Text=Layout.Name;
        syncingProfiles=true;try{WorkspaceProfilePicker.ItemsSource=layouts.Profiles.Select(p=>p.Name).ToArray();WorkspaceProfilePicker.SelectedIndex=layouts.Active;}finally{syncingProfiles=false;}
        Application.Current.Resources["WorkspaceGripVisibility"]=home&&!App.SafeMode?Visibility.Visible:Visibility.Collapsed;
        BottomDockFrame.Visibility=Layout.BottomDock?Visibility.Visible:Visibility.Collapsed;
        BottomDockRow.Height=Layout.BottomDock?new GridLength(66):new GridLength(0);
        Application.Current.Resources["CardHeight"]=home&&Layout.CardHeight>0?(double)Layout.CardHeight:prefs.Spacious?190d:prefs.Compact?148d:156d;
        if(!Layout.RecentGames)RecentGamesPanel.Visibility=Visibility.Collapsed;
    }
    private void SwitchWorkspaceProfile(object sender,SelectionChangedEventArgs e){if(!ready||syncingProfiles||WorkspaceProfilePicker.SelectedIndex<0||WorkspaceProfilePicker.SelectedIndex==layouts.Active)return;try{var next=WorkspaceLayouts.Copy(layouts);next.Active=WorkspaceProfilePicker.SelectedIndex;WorkspaceLayouts.Save(LayoutFile,next);layouts=next;ShowPage("Home");Log("Workspace switched: "+Layout.Name);}catch(Exception ex){Log("Unable to switch workspace: "+ex.Message);ApplyWorkspaceSections();}}
    private void SetWorkspaceView(string mode){try{var next=WorkspaceLayouts.Copy(layouts);next.Current.View=mode;WorkspaceLayouts.Save(LayoutFile,next);layouts=next;UpdateDensity();}catch(Exception ex){Log("Unable to save view: "+ex.Message);}}
    private bool WorkspaceListMode=>page=="Home"&&Layout.View!="Default"?Layout.View=="List":prefs.ListMode;
    private int WorkspaceColumns(double width){if(WorkspaceListMode)return 1;int target=page=="Home"&&Layout.CardWidth>0?Layout.CardWidth:prefs.Compact?275:prefs.Spacious?365:335;return Math.Clamp((int)(width/target),1,page=="Home"&&Layout.CardWidth>0?5:prefs.Compact?4:3);}
    private void TogglePinnedDashboard(){var next=WorkspaceLayouts.Copy(layouts);next.Current.PinnedOnly=!next.Current.PinnedOnly;WorkspaceLayouts.Save(LayoutFile,next);layouts=next;ShowPage("Home");}
    private void WorkspaceExtras(List<ModuleEntry> visible){
        CollectionButtons.Children.Clear();QuickAccessButtons.Children.Clear();
        bool home=page=="Home";CollectionButtons.Visibility=Visibility.Collapsed;QuickAccessPanel.Visibility=Visibility.Collapsed;
        if(!home)return;
        var groups=visible.Select(m=>Layout.Collections.GetValueOrDefault(m.Id,"")).Where(c=>c.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(c=>c).ToList();
        if(selectedCollection!=null&&!groups.Contains(selectedCollection,StringComparer.OrdinalIgnoreCase))selectedCollection=null;
        if(groups.Count>0){CollectionButtons.Visibility=Visibility.Visible;foreach(var group in new string?[]{null}.Concat(groups)){var b=new Button{Content=group??"All collections",Style=(Style)FindResource("Pill")};if(string.Equals(group,selectedCollection,StringComparison.OrdinalIgnoreCase)){b.Background=(Brush)FindResource("AccentDark");b.BorderBrush=(Brush)FindResource("Accent");}b.Click+=(_,_)=>{selectedCollection=group;category="All";RefreshCards();};CollectionButtons.Children.Add(b);}}
        var pinned=visible.Where(m=>m.Installed&&Layout.Shortcuts.Contains(m.Id)).ToList();
        if(Layout.QuickAccess&&!Layout.PinnedOnly&&pinned.Count>0){QuickAccessPanel.Visibility=Visibility.Visible;foreach(var m in pinned){var b=new Button{Content=m.Name+"  ↗",Tag=m,Style=(Style)FindResource("Pill")};b.Click+=ModuleDetails;QuickAccessButtons.Children.Add(b);}}
    }
    private bool CanArrange=>page=="Home"&&category=="All"&&selectedCollection==null&&string.IsNullOrWhiteSpace(SearchBox.Text)&&!App.SafeMode;
    private void CardDragStart(object sender,MouseButtonEventArgs e){dragId=null;if(!CanArrange||sender is not FrameworkElement {DataContext:ModuleEntry m})return;dragOrigin=e.GetPosition(this);dragId=m.Id;e.Handled=true;}
    private void CardDragEnd(object sender,MouseButtonEventArgs e){if(!dragging)dragId=null;}
    private void CardDragMove(object sender,MouseEventArgs e){if(e.LeftButton!=MouseButtonState.Pressed){dragId=null;return;}if(!CanArrange||dragging||e.LeftButton!=MouseButtonState.Pressed||dragId==null||sender is not FrameworkElement {DataContext:ModuleEntry m}||m.Id!=dragId)return;var p=e.GetPosition(this);if(Math.Abs(p.X-dragOrigin.X)<SystemParameters.MinimumHorizontalDragDistance&&Math.Abs(p.Y-dragOrigin.Y)<SystemParameters.MinimumVerticalDragDistance)return;dragging=true;try{DragDrop.DoDragDrop((DependencyObject)sender,new DataObject(DragFormat,dragId),DragDropEffects.Move);}catch(Exception ex){App.WriteDiagnostic("Workspace drag",ex);}finally{dragging=false;dragId=null;}}
    private bool ValidDrop(object sender,DragEventArgs e)=>dragging&&CanArrange&&dragId!=null&&sender is FrameworkElement {DataContext:ModuleEntry target}&&target.Id!=dragId&&e.Data.GetDataPresent(DragFormat,false)&&e.Data.GetData(DragFormat,false) is string id&&id==dragId;
    private void CardDragOver(object sender,DragEventArgs e){e.Effects=ValidDrop(sender,e)?DragDropEffects.Move:DragDropEffects.None;e.Handled=true;}
    private void CardDrop(object sender,DragEventArgs e){e.Handled=true;if(!ValidDrop(sender,e)||sender is not FrameworkElement {DataContext:ModuleEntry target})return;try{var next=WorkspaceLayouts.Copy(layouts);WorkspaceLayouts.Move(next.Current,workspaceInventory.Select(m=>m.Id),dragId!,target.Id);WorkspaceLayouts.Save(LayoutFile,next);layouts=next;Dispatcher.BeginInvoke(new Action(()=>RefreshCards()));e.Effects=DragDropEffects.Move;}catch(Exception ex){e.Effects=DragDropEffects.None;Log("Unable to save arrangement: "+ex.Message);}}
}
