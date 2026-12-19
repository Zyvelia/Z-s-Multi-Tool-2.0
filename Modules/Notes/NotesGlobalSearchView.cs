using ZModuleSdk;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
namespace ZNotes;

internal sealed partial class NotesWindow {
 sealed record GlobalHit(string Kind,string Title,string Detail,DateTimeOffset When,int Score,Action Open);
 void ShowGlobalSearch(){
  Save();
  var dlg=CaptureWindow("Notes · Global Search",1120,760);dlg.MinWidth=760;dlg.MinHeight=520;
  var root=new DockPanel{Margin=new Thickness(14)};dlg.Content=root;
  var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
  Add(top,T("Global Search",25,Ink),T("Search active workspace content; use History & drafts to find recoverable versions.",12,Muted));
  var query=CaptureField(500);query.ToolTip="Use words or quoted phrases. All terms must match.";
  var filters=new WrapPanel{Margin=new Thickness(0,8,0,4)};
  var category=new ComboBox{Width=180,ItemsSource=new[]{"All content","Notes","Kanban tasks","Calendar events","Code snippets","Attachments","History & drafts"},SelectedIndex=0,Margin=new Thickness(3)};ApplyControlStyle(category);
  var from=new DatePicker{Width=135,Margin=new Thickness(3)};var to=new DatePicker{Width=135,Margin=new Thickness(3)};
  var priority=new ComboBox{Width=125,ItemsSource=new[]{"Any priority"}.Concat(KanbanStore.Priorities).ToArray(),SelectedIndex=0,Margin=new Thickness(3)};ApplyControlStyle(priority);
  var language=new ComboBox{Width=145,ItemsSource=new[]{"All languages"}.Concat(SnippetStore.Languages).ToArray(),SelectedIndex=0,Margin=new Thickness(3)};ApplyControlStyle(language);
  var favorites=new CheckBox{Content="Snippet favorites only",VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,4,4,4)};favorites.SetResourceReference(Control.ForegroundProperty,ModuleTheme.Text);
  var order=new ComboBox{Width=135,ItemsSource=new[]{"Most relevant","Newest first","Oldest first"},SelectedIndex=0,Margin=new Thickness(3)};ApplyControlStyle(order);
  Add(filters,T("Content",10,Muted),category,T("From",10,Muted),from,T("To",10,Muted),to,T("Task priority",10,Muted),priority,T("Snippet language",10,Muted),language,favorites,order);top.Children.Add(query);top.Children.Add(filters);
  var summary=T("Enter a search term to begin.",12,Muted);DockPanel.SetDock(summary,Dock.Bottom);root.Children.Add(summary);
  var actions=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right};DockPanel.SetDock(actions,Dock.Bottom);root.Children.Add(actions);
  var results=new ListBox{HorizontalContentAlignment=HorizontalAlignment.Stretch};ApplyControlStyle(results);root.Children.Add(results);
  var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(220)};bool loading=false;
  string[] Terms(string value)=>NotesSearch.Parse(value).Select(t=>(t.Negative?"-":"")+t.Value).Where(x=>x.Length>0).ToArray();
  bool Match(string haystack,string[] terms){foreach(var raw in terms){bool neg=raw.StartsWith('-')&&raw.Length>1;var term=neg?raw[1..]:raw;bool found=haystack.Contains(term,StringComparison.OrdinalIgnoreCase);if(neg?found:!found)return false;}return true;}
  bool DateMatch(DateTimeOffset stamp)=>stamp==DateTimeOffset.MinValue?(from.SelectedDate==null&&to.SelectedDate==null):(from.SelectedDate==null||stamp.LocalDateTime.Date>=from.SelectedDate.Value.Date)&&(to.SelectedDate==null||stamp.LocalDateTime.Date<=to.SelectedDate.Value.Date);
  var allHits=new List<GlobalHit>();var warnings=new List<string>();
  void BuildIndex(){
   allHits.Clear();var kind=category.SelectedItem as string??"All content";var terms=Terms(query.Text.Trim());
   if(terms.Length==0){results.Items.Clear();summary.Text="Enter a search term to begin.";return;}
   bool Include(string k)=>kind=="All content"||kind==k;
   void AddHit(string k,string titleText,string detail,DateTimeOffset when,Action open,string haystack){
    if(!DateMatch(when)||!Match(haystack,terms))return;
    int score=terms.Where(x=>!x.StartsWith('-')).Sum(term=>titleText.Equals(term,StringComparison.OrdinalIgnoreCase)?10:titleText.Contains(term,StringComparison.OrdinalIgnoreCase)?5:haystack.Contains(term,StringComparison.OrdinalIgnoreCase)?1:0);
    allHits.Add(new(k,titleText,detail,when,score,open));
   }
   if(Include("Notes")){
    foreach(var n in notes){var hay=$"{n.Title}\n{n.Body}\n{n.Folder}\n{n.Tags}";AddHit("Note",n.Title,(n.Folder.Length==0?"Unfiled":n.Folder)+" · "+NoteStore.Snippet(n.Body),n.Updated,()=>{dlg.Close();SwitchTab(n.Id);},hay);}
   }
   if(Include("Kanban tasks")){
    try{var boards=new KanbanStore(Path.Combine(DataDir,"kanban.json")).Load();foreach(var b in boards){foreach(var task in b.Tasks){var col=b.Columns.FirstOrDefault(c=>c.Id==task.ColumnId);var stamp=task.Due.HasValue?new DateTimeOffset(task.Due.Value.ToDateTime(TimeOnly.MinValue)):DateTimeOffset.MinValue;if(stamp==DateTimeOffset.MinValue&&from.SelectedDate!=null||stamp==DateTimeOffset.MinValue&&to.SelectedDate!=null)continue;if(priority.SelectedIndex>0&&task.Priority!=(priority.SelectedItem as string))continue;var done=col?.Complete==true;var detail=$"{b.Name} · {col?.Name??"Unknown column"} · {task.Priority}"+(task.Due.HasValue?" · Due "+task.Due.Value.ToString("yyyy-MM-dd"):"");AddHit("Task",task.Title,detail,stamp,()=>{dlg.Close();ShowKanban(b.Id);},$"{task.Title}\n{task.Description}\n{task.Tags}\n{task.Subtasks}\n{task.Files}\n{b.Name}\n{col?.Name}\n{task.Priority}\n{(done?"completed":"open")}");}}}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException){warnings.Add("Kanban: "+ex.Message);}
   }
   if(Include("Calendar events")){
    try{var rows=new NotesCalendarStore(Path.Combine(DataDir,"calendar.json")).Load();foreach(var e in rows){var stamp=new DateTimeOffset(e.Start);var detail=$"{e.Start:g} · {e.Category}"+(e.Recurrence!="None"?" · "+e.Recurrence:"");AddHit("Event",e.Title,detail,stamp,()=>{dlg.Close();ShowCalendar(e.Start.Date);},$"{e.Title}\n{e.Description}\n{e.Category}\n{e.Recurrence}");}}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException){warnings.Add("Calendar: "+ex.Message);}
   }
   if(Include("Code snippets")){
    try{var rows=new SnippetStore(Path.Combine(DataDir,"snippets.json")).Load();foreach(var s in rows){if(language.SelectedIndex>0&&s.Language!=(language.SelectedItem as string))continue;if(favorites.IsChecked==true&&!s.Favorite)continue;AddHit("Snippet",s.Title,$"{s.Language} · {s.Project} · {s.Tags}",s.Updated,()=>{dlg.Close();ShowSnippets(s.Title);},$"{s.Title}\n{s.Project}\n{s.Tags}\n{s.Language}\n{s.Code}");}}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException or System.Text.Json.JsonException){warnings.Add("Snippets: "+ex.Message);}
   }
   if(Include("Attachments")){
    try{var refs=notes.SelectMany(n=>NotesMarkdown.Lines(n.Body).Select(l=>NotesAttachments.Parse(l.Text)).Where(r=>r!=null).Select(r=>(Id:r!.Id,Label:r.Label,Note:n.Title,Updated:n.Updated))).GroupBy(x=>x.Id).ToDictionary(g=>g.Key,g=>g.ToArray());foreach(var group in new[]{(Rows:attachments.List(),Archived:false),(Rows:attachments.List(true),Archived:true)})foreach(var a in group.Rows){var linked=refs.TryGetValue(a.Id,out var matches)?matches:Array.Empty<(string Id,string Label,string Note,DateTimeOffset Updated)>();var label=linked.FirstOrDefault().Label??a.Id;var noteNames=string.Join(", ",linked.Select(x=>x.Note).Distinct().Take(5));var file=Path.Combine(DataDir,group.Archived?"attachment-archive":"attachments",a.Id+".blob");var stamp=new DateTimeOffset(File.GetLastWriteTimeUtc(file));if(stamp==DateTimeOffset.MinValue&&linked.Length>0)stamp=linked[0].Updated;AddHit("Attachment",label,$"{(group.Archived?"Archived":"Active")} · {a.Size/1024.0:F1} KiB"+(noteNames.Length>0?" · "+noteNames:""),stamp,()=>{dlg.Close();ExportAttachment(a.Id,label);},$"{label}\n{a.Id}\n{noteNames}\n{(group.Archived?"archived":"active")}");}}catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException){warnings.Add("Attachments: "+ex.Message);}
   }
   if(kind=="History & drafts"){
    try{var draftRows=journal.Drafts(out _);foreach(var snap in draftRows){var n=snap.Note;AddHit("Draft",n.Title,"Recoverable draft · "+snap.Time.LocalDateTime.ToString("g"),snap.Time,()=>{dlg.Close();RecoverDrafts();},$"{n.Title}\n{n.Body}\n{n.Folder}\n{n.Tags}");}
     foreach(var n in notes.OrderByDescending(x=>x.Updated).Take(50)){var history=journal.History(n.Id,out _);foreach(var snap in history){var old=snap.Note;AddHit("History",old.Title,"Previous version · "+snap.Time.LocalDateTime.ToString("g"),snap.Time,()=>{dlg.Close();SwitchTab(n.Id);History();},$"{old.Title}\n{old.Body}\n{old.Folder}\n{old.Tags}");}}
    }catch(Exception ex) when(ex is IOException or UnauthorizedAccessException or InvalidDataException){warnings.Add("History: "+ex.Message);}
   }
   IEnumerable<GlobalHit> ordered=order.SelectedIndex switch{1=>allHits.OrderByDescending(x=>x.When),2=>allHits.OrderBy(x=>x.When),_=>allHits.OrderByDescending(x=>x.Score).ThenByDescending(x=>x.When)};
   var shown=ordered.Take(500).ToArray();results.Items.Clear();foreach(var hit in shown){var panel=new StackPanel{Margin=new Thickness(4)};Add(panel,T(hit.Title,14,Ink),T(hit.Kind+" · "+hit.Detail,11,Muted));var row=new ListBoxItem{Content=panel,Tag=hit,Padding=new Thickness(7),HorizontalContentAlignment=HorizontalAlignment.Stretch};results.Items.Add(row);}
   summary.Text=$"{allHits.Count} result(s) · showing {shown.Length} · capped at 500"+(warnings.Count>0?" · Some sources unavailable: "+string.Join("; ",warnings):"");
  }
  void Refresh(){if(loading)return;loading=true;try{BuildIndex();}finally{loading=false;}}
  void Schedule(){timer.Stop();timer.Start();}
  timer.Tick+=(_,_)=>{timer.Stop();Refresh();};
  query.TextChanged+=(_,_)=>Schedule();category.SelectionChanged+=(_,_)=>Refresh();from.SelectedDateChanged+=(_,_)=>Refresh();to.SelectedDateChanged+=(_,_)=>Refresh();priority.SelectionChanged+=(_,_)=>Refresh();language.SelectionChanged+=(_,_)=>Refresh();favorites.Checked+=(_,_)=>Refresh();favorites.Unchecked+=(_,_)=>Refresh();order.SelectionChanged+=(_,_)=>Refresh();
  results.MouseDoubleClick+=(_,_)=>{if((results.SelectedItem as ListBoxItem)?.Tag is GlobalHit hit)hit.Open();};
  results.KeyDown+=(_,e)=>{if(e.Key==Key.Enter&&(results.SelectedItem as ListBoxItem)?.Tag is GlobalHit hit){hit.Open();e.Handled=true;}};
  Add(actions,Btn("Open result",()=>{if((results.SelectedItem as ListBoxItem)?.Tag is GlobalHit hit)hit.Open();}),Btn("Close",()=>dlg.Close()));
  Refresh();dlg.Loaded+=(_,_)=>query.Focus();dlg.Closed+=(_,_)=>timer.Stop();dlg.ShowDialog();
 }
}
