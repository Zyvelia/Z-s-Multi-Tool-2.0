using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace ZNotes;
internal sealed partial class NotesWindow {
 readonly string preferencesPath=Path.Combine(DataDir,"preferences.json");
 NotesPreferences preferences=new();
 void ApplyPreferences(){
  body.FontFamily=new FontFamily(preferences.EditorFont);body.FontSize=preferences.EditorSize;
  Accent=B(preferences.AccentHex);navWidth=new GridLength(preferences.LibraryWidth);if(!navHidden)navCol.Width=navWidth;
  body.TextWrapping=preferences.WordWrap?TextWrapping.Wrap:TextWrapping.NoWrap;
  body.HorizontalScrollBarVisibility=preferences.WordWrap?ScrollBarVisibility.Disabled:ScrollBarVisibility.Auto;
  renderTimer.Interval=TimeSpan.FromMilliseconds(preferences.PreviewDelayMs);
  journal.Retention=preferences.HistoryRetention;attachments.StorageBudget=preferences.AttachmentBudgetMiB*1048576L;
  attachmentThumbnails.Clear();renderedSource=null;if(preview.Visibility==Visibility.Visible)Render();
 }
 void ShowSettings(){
  Save();var dlg=CaptureWindow("Notes · Settings",690,720);var root=new DockPanel{Margin=new Thickness(16)};dlg.Content=root;
  var header=new StackPanel();DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);Add(header,T("Notes settings",25,Ink),T("Editor, recovery, graph and local storage preferences",12,Muted));
  var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};DockPanel.SetDock(actions,Dock.Bottom);root.Children.Add(actions);
  var fields=new StackPanel{Margin=new Thickness(0,8,8,8)};root.Children.Add(new ScrollViewer{Content=fields,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  ComboBox Choice(string label,string[] values){var box=new ComboBox{ItemsSource=values,Margin=new Thickness(0,2,0,8)};ApplyControlStyle(box);Add(fields,T(label,12,Muted),box);return box;}
  Slider Range(string label,int min,int max,int step){var value=T("",12,Ink);var slider=new Slider{Minimum=min,Maximum=max,TickFrequency=step,IsSnapToTickEnabled=true,Margin=new Thickness(0,2,0,10)};slider.ValueChanged+=(_,_)=>value.Text=label+" · "+(int)slider.Value;Add(fields,value,slider);value.Text=label+" · "+(int)slider.Value;return slider;}
  CheckBox Toggle(string label){var box=new CheckBox{Content=label,Foreground=Ink,Margin=new Thickness(0,5,0,5)};fields.Children.Add(box);return box;}
  fields.Children.Add(T("WORKSPACE LAYOUT",15,Accent));
  var profile=Choice("Workspace profile",new[]{"Default","Writer","Research","Planner"}.Concat(preferences.LayoutProfiles.Keys).Distinct(StringComparer.OrdinalIgnoreCase).ToArray());
  var libraryWidth=Range("Library panel width (pixels)",220,440,10);var split=Range("Editor share in split view (%)",30,70,5);var accent=new TextBox{Margin=new Thickness(0,2,0,8),Text=preferences.AccentHex};ApplyControlStyle(accent);Add(fields,T("Accent color · HEX (#RRGGBB)",12,Muted),accent);
  var profileName=new TextBox{Margin=new Thickness(0,2,0,8),MaxLength=32};ApplyControlStyle(profileName);Add(fields,T("Save current layout as profile",12,Muted),profileName);
  bool layoutSync=false;
  void ApplyProfile(string name){NotesLayoutProfile? lp=name switch{"Writer"=>new(240,65,"#A78BFA"),"Research"=>new(340,50,"#60A5FA"),"Planner"=>new(300,40,"#34D399"),"Default"=>new(),_=>preferences.LayoutProfiles.TryGetValue(name,out var saved)?saved:null};if(lp==null)return;layoutSync=true;libraryWidth.Value=lp.LibraryWidth;split.Value=lp.SplitPercent;accent.Text=lp.AccentHex;layoutSync=false;}
  profile.SelectionChanged+=(_,_)=>{if(!layoutSync&&profile.SelectedItem is string name)ApplyProfile(name);};
  fields.Children.Add(T("Profiles adjust the library width, editor/preview balance and accent color. Custom profiles are stored locally with Notes preferences.",12,Muted));
  fields.Children.Add(T("WORKSPACE LAYOUT EDITOR",15,Accent));var vertical=Toggle("Place preview below editor instead of beside it");var showProperties=Toggle("Show note properties panel");var showBacklinks=Toggle("Show backlinks panel");Add(fields,Btn("Customize toolbar…",ShowToolbarLayoutEditor));fields.Children.Add(T("The toolbar editor lets you hide actions and move them up or down. Layout changes are local to this device.",12,Muted));fields.Children.Add(T("EDITOR & PREVIEW",15,Accent));var font=Choice("Editor font",NotesPreferences.Fonts);var fontSize=Range("Editor font size",11,32,1);var previewSize=Range("Preview base font size",11,28,1);var mode=Choice("Default mode for new tabs",new[]{"Editor","Split","Preview"});var wrap=Toggle("Wrap long lines in the editor");var restore=Toggle("Restore previous tabs and focus layout on startup");
  fields.Children.Add(T("SAVING & RECOVERY",15,Accent));var autosave=Range("Autosave idle delay (seconds)",1,60,1);var history=Range("Previous revisions retained per note",5,100,5);fields.Children.Add(T("Draft checkpoints remain every second. Lowering retention prunes older revisions on future saves, not immediately.",12,Muted));
  fields.Children.Add(T("KNOWLEDGE GRAPH",15,Accent));var labels=Toggle("Show graph labels by default");var grid=Toggle("Show graph background grid");var colors=Toggle("Color nodes by folder");
  fields.Children.Add(T("ATTACHMENTS & PERFORMANCE",15,Accent));var imageLimit=Range("Maximum inline images (0 disables thumbnails)",0,12,1);var resolution=Range("Thumbnail longest edge (pixels)",200,800,100);var budget=Range("Attachment import budget (MiB)",64,512,32);var delay=Range("Preview refresh delay (milliseconds)",150,1500,50);fields.Children.Add(T("The budget includes archived files. Lowering it blocks new unique imports above the limit; no existing attachments are deleted. Existing file size and count safeguards remain.",12,Muted));
  void Fill(NotesPreferences p){vertical.IsChecked=p.PreviewBelowEditor;showProperties.IsChecked=p.ShowPropertiesPanel;showBacklinks.IsChecked=p.ShowBacklinksPanel;profile.SelectedItem=p.ActiveLayoutProfile;libraryWidth.Value=p.LibraryWidth;split.Value=p.SplitPercent;accent.Text=p.AccentHex;font.SelectedItem=p.EditorFont;fontSize.Value=p.EditorSize;previewSize.Value=p.PreviewSize;mode.SelectedIndex=p.DefaultMode;wrap.IsChecked=p.WordWrap;restore.IsChecked=p.RestoreWorkspace;autosave.Value=p.AutosaveSeconds;history.Value=p.HistoryRetention;labels.IsChecked=p.GraphLabels;grid.IsChecked=p.GraphGrid;colors.IsChecked=p.GraphFolderColors;imageLimit.Value=p.ImageLimit;resolution.Value=p.ImageResolution;budget.Value=p.AttachmentBudgetMiB;delay.Value=p.PreviewDelayMs;}
  Fill(preferences);
  Add(actions,Btn("Save profile",()=>{string name=profileName.Text.Trim();if(name.Length==0){MessageBox.Show(dlg,"Enter a profile name first.","Workspace profile");return;}if(name.Length>32){MessageBox.Show(dlg,"Profile names are limited to 32 characters.","Workspace profile");return;}preferences.LayoutProfiles[name]=new NotesLayoutProfile((int)libraryWidth.Value,(int)split.Value,accent.Text.Trim());preferences.ActiveLayoutProfile=name;preferences.Save(preferencesPath);profile.ItemsSource=new[]{"Default","Writer","Research","Planner"}.Concat(preferences.LayoutProfiles.Keys).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();profile.SelectedItem=name;status.Text="Workspace profile saved";}),Btn("Restore defaults",()=>{Fill(new NotesPreferences());profile.SelectedItem="Default";}),Btn("Cancel",dlg.Close),Btn("Save settings",()=>{
   var p=new NotesPreferences{PreviewBelowEditor=vertical.IsChecked==true,ShowPropertiesPanel=showProperties.IsChecked==true,ShowBacklinksPanel=showBacklinks.IsChecked==true,ToolbarOrder=preferences.ToolbarOrder.ToList(),HiddenToolbarItems=preferences.HiddenToolbarItems.ToList(),LayoutProfiles=new Dictionary<string,NotesLayoutProfile>(preferences.LayoutProfiles,StringComparer.OrdinalIgnoreCase),ActiveLayoutProfile=(string?)profile.SelectedItem??"Default",LibraryWidth=(int)libraryWidth.Value,SplitPercent=(int)split.Value,AccentHex=accent.Text.Trim(),EditorFont=(string?)font.SelectedItem??"Segoe UI",EditorSize=(int)fontSize.Value,PreviewSize=(int)previewSize.Value,DefaultMode=mode.SelectedIndex,WordWrap=wrap.IsChecked==true,RestoreWorkspace=restore.IsChecked==true,AutosaveSeconds=(int)autosave.Value,HistoryRetention=(int)history.Value,GraphLabels=labels.IsChecked==true,GraphGrid=grid.IsChecked==true,GraphFolderColors=colors.IsChecked==true,ImageLimit=(int)imageLimit.Value,ImageResolution=(int)resolution.Value,AttachmentBudgetMiB=(int)budget.Value,PreviewDelayMs=(int)delay.Value};
   p.Normalize();if(p.HistoryRetention<preferences.HistoryRetention&&MessageBox.Show(dlg,"Older revisions beyond this limit will be removed on future saves. Continue?","History retention",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;
   p.Save(preferencesPath);preferences=p;ApplyPreferences();status.Text="Notes settings saved";dlg.Close();
  }));dlg.ShowDialog();
 }
}
