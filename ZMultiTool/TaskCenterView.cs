using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ZModuleSdk;
namespace ZMultiTool;
internal sealed class TaskCenterView:StackPanel
{
    private readonly TaskCenter center;
    private readonly StackPanel tasks=new(),notices=new();
    private readonly TextBlock summary=new(){FontSize=14,Margin=new Thickness(0,0,0,10)};
    private readonly CheckBox unread=new(){Content="Unread notifications only",Margin=new Thickness(0,0,0,10)};
    private TaskItem[] previousTasks=Array.Empty<TaskItem>();
    private CenterNotice[] previousNotices=Array.Empty<CenterNotice>();
    private bool force=true;
    private readonly TextBlock workerStatus=new(){TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,4,0,8)};
    internal TaskCenterView(TaskCenter center){this.center=center;Children.Add(summary);
        Children.Add(Label("Shared worker limit (this session only)"));
        var limits=new ComboBox{ItemsSource=new[]{1,2,3,4},SelectedItem=center.Worker.Summary().Limit,Width=100,HorizontalAlignment=HorizontalAlignment.Left};
        limits.SelectionChanged+=(_,__)=>{if(limits.SelectedItem is int count){center.Worker.SetLimit(count);Refresh();}};
        Children.Add(limits);Children.Add(workerStatus);var actions=new WrapPanel{Margin=new Thickness(0,0,0,12)};actions.Children.Add(ModuleDesign.Action("Mark all read",()=>{center.ReadAll();Refresh();}));actions.Children.Add(ModuleDesign.Action("Clear finished & notifications",()=>{center.ClearHistory();Refresh();}));Children.Add(actions);Children.Add(ModuleDesign.Heading("Background tasks"));Children.Add(tasks);Children.Add(ModuleDesign.Heading("Notifications"));Children.Add(unread);Children.Add(notices);unread.Checked+=(_,__)=>{force=true;Refresh();};unread.Unchecked+=(_,__)=>{force=true;Refresh();};}
    internal void Refresh(){var snapshot=center.Snapshot();summary.Text=$"{snapshot.Tasks.Count(t=>t.State is "Queued" or "Running" or "Cancelling")} active tasks  ·  {snapshot.Notices.Count(n=>!n.Read)} unread  ·  This session";
        var worker=center.Worker.Summary();workerStatus.Text=$"Workers {worker.Running}/{worker.Limit} · Queued {worker.Queued}/{BackgroundWorkQueue.QueueLimit} · Resource units {worker.Units}/{BackgroundWorkQueue.ResourceBudget}. Existing unscheduled tasks are counted separately.";
        if(force||!previousTasks.SequenceEqual(snapshot.Tasks)){tasks.Children.Clear();if(snapshot.Tasks.Length==0)tasks.Children.Add(Label("No tasks reported yet."));foreach(var t in snapshot.Tasks.OrderByDescending(t=>t.State is "Queued" or "Running" or "Cancelling")){var panel=new StackPanel();var header=new DockPanel();if(t.CanCancel){var b=ModuleDesign.Action("Cancel",async ()=>{await center.Cancel(t.Id);Refresh();});DockPanel.SetDock(b,Dock.Right);header.Children.Add(b);}header.Children.Add(new TextBlock{Text=t.Title,FontSize=16,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap});panel.Children.Add(header);panel.Children.Add(Label($"{t.Source} · {t.State} · {t.Time:HH:mm:ss}"));if(t.State is "Queued" or "Running" or "Cancelling"){var p=new ProgressBar{Minimum=0,Maximum=100,Value=t.Percent??0,IsIndeterminate=t.State!="Queued"&&t.Percent==null&&!App.SafeMode,Height=6,Margin=new Thickness(0,6,0,4)};p.SetResourceReference(Control.ForegroundProperty,ModuleTheme.Accent);panel.Children.Add(p);if(t.Percent is double value)panel.Children.Add(Label($"{value:0}%"));}panel.Children.Add(Label(t.Detail));tasks.Children.Add(Card(panel));}previousTasks=snapshot.Tasks;}
        if(force||!previousNotices.SequenceEqual(snapshot.Notices)){notices.Children.Clear();var visible=snapshot.Notices.Where(n=>unread.IsChecked!=true||!n.Read).ToArray();if(visible.Length==0)notices.Children.Add(Label("No notifications to display."));foreach(var n in visible){var p=new StackPanel();p.Children.Add(new TextBlock{Text=(n.Read?"":"●  ")+n.Title,FontWeight=FontWeights.SemiBold,TextWrapping=TextWrapping.Wrap});p.Children.Add(Label($"{n.Source} · {n.Time:HH:mm:ss}"));p.Children.Add(Label(n.Detail));notices.Children.Add(Card(p));}previousNotices=snapshot.Notices;}force=false;}
    private static Border Card(UIElement child){var b=new Border{Child=child,Padding=new Thickness(14),CornerRadius=new CornerRadius(10),Margin=new Thickness(0,6,0,4),BorderThickness=new Thickness(1)};b.SetResourceReference(Border.BackgroundProperty,ModuleTheme.Panel);b.SetResourceReference(Border.BorderBrushProperty,ModuleTheme.Border);return b;}
    private static TextBlock Label(string s){var t=new TextBlock{Text=s,TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,3,0,3)};t.SetResourceReference(TextBlock.ForegroundProperty,ModuleTheme.Muted);return t;}
}
