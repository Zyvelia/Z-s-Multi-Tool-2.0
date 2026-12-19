using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Controls.Primitives;
using ZModuleSdk;
namespace ZNotes;
internal sealed partial class NotesWindow {
 void ShowCalendar()=>ShowCalendar(null);
 void ShowCalendar(DateTime? initialDate){
  Save();
  var storage=new NotesCalendarStore(Path.Combine(DataDir,"calendar.json"));
  var events=storage.Load();var focus=initialDate?.Date??DateTime.Today;var mode="Month";var dlg=CaptureWindow("Notes · Calendar",1180,800);dlg.MinWidth=780;dlg.MinHeight=560;
  var root=new DockPanel{Margin=new Thickness(12)};dlg.Content=root;
  var header=new StackPanel();DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
  Add(header,T("Calendar",25,Ink),T("Plan events, deadlines and linked notes · stored locally on this PC",12,Muted));
  var toolbar=new WrapPanel();header.Children.Add(toolbar);var range=T("",13,Ink);header.Children.Add(range);
  var content=new Grid();content.ColumnDefinitions.Add(new(){Width=new GridLength(2,GridUnitType.Star)});content.ColumnDefinitions.Add(new(){Width=new GridLength(3,GridUnitType.Star)});root.Children.Add(content);
  var days=new UniformGrid{Columns=7,Rows=7,Margin=new Thickness(4)};Grid.SetColumn(days,0);content.Children.Add(new ScrollViewer{Content=days,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  var side=new DockPanel{Margin=new Thickness(8,4,4,4)};Grid.SetColumn(side,1);content.Children.Add(Card(side));
  var selectedTitle=T("",18,Ink);DockPanel.SetDock(selectedTitle,Dock.Top);side.Children.Add(selectedTitle);
  var dayItems=new StackPanel();side.Children.Add(new ScrollViewer{Content=dayItems,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  var summary=T("",11,Muted);DockPanel.SetDock(summary,Dock.Bottom);side.Children.Add(summary);
  void Persist(){storage.Save(events);}
  void EditEvent(NotesCalendarEvent? original=null,DateTime? onDate=null){
   var seed=original??new NotesCalendarEvent(NotesCalendarStore.NewId(),"","",onDate??focus,(onDate??focus).AddHours(1),"General",null);
   var win=CaptureWindow(original==null?"New calendar event":"Edit calendar event",620,700);win.Owner=dlg;var p=new StackPanel{Margin=new Thickness(16)};win.Content=new ScrollViewer{Content=p,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
   var name=CaptureField(180,seed.Title);var desc=CaptureField(4000,seed.Description,true);desc.Height=90;
   var start=new DatePicker{SelectedDate=seed.Start.Date};var end=new DatePicker{SelectedDate=seed.End.Date};
   var startTime=CaptureField(5,seed.Start.ToString("HH:mm"));var endTime=CaptureField(5,seed.End.ToString("HH:mm"));
   var category=CaptureField(60,seed.Category);
   var recurrence=new ComboBox{ItemsSource=new[]{"None","Daily","Weekly","Monthly"},SelectedItem=seed.Recurrence};ApplyControlStyle(recurrence);
   var choices=new List<(string? Id,string Label)>{(null,"No linked note")};choices.AddRange(notes.OrderBy(n=>n.Title).Select(n=>((string?)n.Id,n.Title)));
   var link=new ComboBox{ItemsSource=choices.Select(x=>new{ x.Id,x.Label }).ToArray(),DisplayMemberPath="Label",SelectedValuePath="Id",SelectedValue=seed.NoteId};ApplyControlStyle(link);
   Add(p,T("Event title",12,Muted),name,T("Description",12,Muted),desc,T("Start date / time",12,Muted),start,startTime,T("End date / time",12,Muted),end,endTime,T("Category",12,Muted),category,T("Repeat",12,Muted),recurrence,T("Linked note",12,Muted),link);
   Add(p,DialogButton(win,"Save event",()=>{
    if(string.IsNullOrWhiteSpace(name.Text)||start.SelectedDate==null||end.SelectedDate==null||!TimeOnly.TryParse(startTime.Text,out var st)||!TimeOnly.TryParse(endTime.Text,out var et))throw new InvalidOperationException("Enter a title, valid dates and times.");
    var from=start.SelectedDate.Value.Date+st.ToTimeSpan();var to=end.SelectedDate.Value.Date+et.ToTimeSpan();if(to<=from)throw new InvalidOperationException("End must be after start.");if(to-from>TimeSpan.FromDays(7))throw new InvalidOperationException("Events cannot exceed seven days.");
    var item=seed with{Title=name.Text.Trim(),Description=desc.Text,Start=from,End=to,Category=string.IsNullOrWhiteSpace(category.Text)?"General":category.Text.Trim(),Recurrence=(string)recurrence.SelectedItem!,NoteId=choices[Math.Max(0,link.SelectedIndex)].Id};
    if(original==null)events.Add(item);else events[events.FindIndex(x=>x.Id==original.Id)]=item;Persist();focus=from.Date;Refresh();win.DialogResult=true;
   }),DialogButton(win,"Cancel",win.Close));win.ShowDialog();
  }
  void DeleteEvent(NotesCalendarEvent e){if(MessageBox.Show(dlg,$"Delete '{e.Title}'?","Calendar",MessageBoxButton.YesNo,MessageBoxImage.Warning)!=MessageBoxResult.Yes)return;events.RemoveAll(x=>x.Id==e.Id);Persist();Refresh();}
  IEnumerable<(DateTime Start,NotesCalendarEvent Event)> Instances(DateTime from,DateTime to){
   foreach(var e in events){if(e.Recurrence=="None"){if(e.Start.Date<=to&&e.End.Date>=from)yield return(e.Start,e);continue;}
    var cursor=e.Start;int guard=0;while(cursor.Date<=to&&guard++<5000){if(cursor.Date>=from)yield return(cursor,e);cursor=e.Recurrence switch{"Daily"=>cursor.AddDays(1),"Weekly"=>cursor.AddDays(7),"Monthly"=>cursor.AddMonths(1),_=>to.AddDays(1)};}
   }
  }
  var weekdays=new[]{"Mon","Tue","Wed","Thu","Fri","Sat","Sun"};
  void Refresh(){
   days.Children.Clear();dayItems.Children.Clear();days.Columns=7;days.Rows=7;
   DateTime from,to;
   if(mode=="Month"){var first=new DateTime(focus.Year,focus.Month,1);from=first.AddDays(-(((int)first.DayOfWeek+6)%7));to=from.AddDays(41);}
   else if(mode=="Week"){from=focus.Date.AddDays(-(((int)focus.DayOfWeek+6)%7));to=from.AddDays(6);}
   else{from=focus.Date;to=from;}
   range.Text=mode=="Month"?focus.ToString("MMMM yyyy"):mode=="Week"?$"Week of {from:MMM d, yyyy}":focus.ToString("dddd, MMMM d, yyyy");
   if(mode=="Month"){
    foreach(var d in weekdays)days.Children.Add(T(d,11,Accent));
    for(int i=0;i<42;i++){var date=from.AddDays(i);var stack=new StackPanel();var button=new Button{Content=stack,Padding=new Thickness(5),Margin=new Thickness(2),MinHeight=65,Background=date.Month==focus.Month?Field:Bg,BorderBrush=date.Date==focus.Date?Accent:Line,BorderThickness=new Thickness(date.Date==focus.Date?2:1)};stack.Children.Add(T(date.Day.ToString(),12,date.Month==focus.Month?Ink:Muted));
     foreach(var e in Instances(date,date).Take(2))stack.Children.Add(T("• "+e.Event.Title,10,Accent));
     var due=GetDueTasks(date).Take(1).ToArray();foreach(var t in due)stack.Children.Add(T("◆ "+t,9,Muted));
     button.Click+=(_,_)=>{focus=date;Refresh();};days.Children.Add(button);
    }
   }else{
    days.Columns=1;days.Rows=mode=="Week"?7:1;
    for(var date=from;date<=to;date=date.AddDays(1)){var d=date;var stack=new StackPanel();stack.Children.Add(T(d.ToString("dddd, MMM d"),13,Ink));foreach(var e in Instances(d,d).Take(3))stack.Children.Add(T("• "+e.Event.Title,10,Accent));var b=new Button{Content=stack,MinHeight=mode=="Week"?70:110,Margin=new Thickness(3),Background=Field,BorderBrush=Line};b.Click+=(_,_)=>{focus=d;Refresh();};days.Children.Add(b);}
   }
   selectedTitle.Text=focus.ToString("dddd, MMMM d");var rows=Instances(focus.Date,focus.Date).OrderBy(x=>x.Start).ToArray();
   foreach(var x in rows){var card=new StackPanel();Add(card,T(x.Event.Title,14,Ink),T($"{x.Start:HH:mm} · {x.Event.Category}"+(x.Event.Recurrence!="None"?" · "+x.Event.Recurrence:""),11,Accent));if(x.Event.Description.Length>0)card.Children.Add(T(x.Event.Description,11,Muted));var actions=new WrapPanel();Add(actions,Btn("Edit",()=>EditEvent(x.Event)),Btn("Delete",()=>DeleteEvent(x.Event)));if(x.Event.NoteId!=null&&notes.Any(n=>n.Id==x.Event.NoteId))actions.Children.Add(Btn("Open note",()=>{var id=x.Event.NoteId;dlg.Close();var note=notes.FirstOrDefault(n=>n.Id==id);if(note!=null)Set(note);}));card.Children.Add(actions);dayItems.Children.Add(Card(card));}
   var tasks=GetDueTasks(focus.Date).ToArray();foreach(var task in tasks)dayItems.Children.Add(T("◆ "+task,11,Muted));
   summary.Text=$"{rows.Length} event(s) · {tasks.Length} Kanban deadline(s) on this date";
  }
  IEnumerable<string> GetDueTasks(DateTime date){
   var path=Path.Combine(DataDir,"kanban.json");if(!File.Exists(path))return Array.Empty<string>();
   try{var boards=new KanbanStore(path).Load();return boards.SelectMany(b=>b.Tasks.Where(t=>t.Due==DateOnly.FromDateTime(date)).Select(t=>$"{t.Title} · {b.Name}")).ToArray();}
   catch{return Array.Empty<string>();}
  }
  Add(toolbar,Btn("←",()=>{focus=mode=="Month"?focus.AddMonths(-1):mode=="Week"?focus.AddDays(-7):focus.AddDays(-1);Refresh();}),Btn("Today",()=>{focus=DateTime.Today;Refresh();}),Btn("→",()=>{focus=mode=="Month"?focus.AddMonths(1):mode=="Week"?focus.AddDays(7):focus.AddDays(1);Refresh();}),Btn("+ Event",()=>EditEvent(null,focus)));
  var view=new ComboBox{ItemsSource=new[]{"Month","Week","Day"},SelectedItem=mode,Width=110,Margin=new Thickness(4)};ApplyControlStyle(view);view.SelectionChanged+=(_,_)=>{if(view.SelectedItem is string v){mode=v;Refresh();}};toolbar.Children.Add(view);
  Add(toolbar,Btn("Refresh deadlines",Refresh));
  Refresh();dlg.ShowDialog();
 }
}
