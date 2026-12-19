using System.Windows;
using System.Windows.Controls;
using ZModuleSdk;
namespace ZGamingHub;
internal sealed class ModProfileEditor : Window {
 readonly TextBox name=new(){MaxLength=80};
 readonly ListBox available=new(){DisplayMemberPath=nameof(GameMod.Label)};
 readonly ListBox ordered=new(){DisplayMemberPath=nameof(GameMod.Label)};
 readonly List<GameMod> chosen=new();readonly GameMod[] all;
 internal string ProfileName=>name.Text.Trim();internal string[] ModIds=>chosen.Select(m=>m.Id).ToArray();
 internal ModProfileEditor(Window owner,GameMod[] all,ModProfile? existing){this.all=all;Owner=owner;Title=existing==null?"New mod profile":"Edit mod profile";Width=760;Height=510;MinWidth=580;MinHeight=370;WindowStartupLocation=WindowStartupLocation.CenterOwner;SetResourceReference(BackgroundProperty,ModuleTheme.Background);SetResourceReference(ForegroundProperty,ModuleTheme.Text);name.Text=existing?.Name??"";name.IsReadOnly=existing!=null;
  if(existing!=null){foreach(var id in existing.ModIds){var m=all.FirstOrDefault(x=>x.Id==id);if(m!=null)chosen.Add(m);}}else chosen.AddRange(all.Where(x=>x.State=="Enabled"));
  var root=new DockPanel{Margin=new Thickness(16)};Content=root;var top=new StackPanel();top.Children.Add(ModuleDesign.Label("Profile name"));top.Children.Add(name);top.Children.Add(new TextBlock{Text="Order controls installation sequence only. Conflicting paths are not permitted. Review conflicts before applying.",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,8,0,8)});DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
  var bottom=new WrapPanel{Margin=new Thickness(0,8,0,0)};bottom.Children.Add(ModuleDesign.Action("Add selected",()=>{if(available.SelectedItem is GameMod m){chosen.Add(m);Refresh(m.Id);}}));bottom.Children.Add(ModuleDesign.Action("Remove selected",()=>{if(ordered.SelectedItem is GameMod m){chosen.Remove(m);Refresh();}}));bottom.Children.Add(ModuleDesign.Action("Move up",()=>Move(-1)));bottom.Children.Add(ModuleDesign.Action("Move down",()=>Move(1)));bottom.Children.Add(ModuleDesign.Action("Save",()=>{if(string.IsNullOrWhiteSpace(ProfileName)||string.Equals(ProfileName,"Vanilla",StringComparison.OrdinalIgnoreCase)){MessageBox.Show(this,"Enter a nonempty name other than Vanilla.");return;}DialogResult=true;}));bottom.Children.Add(ModuleDesign.Action("Cancel",()=>DialogResult=false));DockPanel.SetDock(bottom,Dock.Bottom);root.Children.Add(bottom);
  var grid=new Grid();grid.ColumnDefinitions.Add(new());grid.ColumnDefinitions.Add(new());var left=new DockPanel{Margin=new Thickness(0,0,8,0)};var l=ModuleDesign.Label("Available mods");DockPanel.SetDock(l,Dock.Top);left.Children.Add(l);left.Children.Add(available);grid.Children.Add(left);var right=new DockPanel();var r=ModuleDesign.Label("Ordered profile mods");DockPanel.SetDock(r,Dock.Top);right.Children.Add(r);right.Children.Add(ordered);Grid.SetColumn(right,1);grid.Children.Add(right);root.Children.Add(grid);foreach(var c in new Control[]{name,available,ordered}){c.SetResourceReference(Control.ForegroundProperty,ModuleTheme.Text);c.SetResourceReference(Control.BackgroundProperty,ModuleTheme.Background);}Refresh();}
 void Refresh(string? id=null){available.ItemsSource=all.Where(m=>!chosen.Any(x=>x.Id==m.Id)).ToArray();ordered.ItemsSource=chosen.ToArray();ordered.SelectedItem=chosen.FirstOrDefault(m=>m.Id==id);}
 void Move(int delta){var i=ordered.SelectedIndex;var j=i+delta;if(i<0||j<0||j>=chosen.Count)return;var m=chosen[i];chosen.RemoveAt(i);chosen.Insert(j,m);Refresh(m.Id);}
}
