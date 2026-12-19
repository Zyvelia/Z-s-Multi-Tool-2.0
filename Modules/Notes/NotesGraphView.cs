using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
namespace ZNotes;

internal sealed partial class NotesWindow {
    void ShowGraph(){
        Save(); // never leave unsaved edits behind when opening the graph
        var dlg=CaptureWindow("Notes · Knowledge graph",1160,760);
        dlg.MinWidth=760;dlg.MinHeight=480;
        var root=new DockPanel{Margin=new Thickness(12)};dlg.Content=root;
        var top=new StackPanel();DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
        Add(top,T("Knowledge graph",25,Ink),T("Explore real wiki links · click to inspect · double-click to open · drag nodes or the background · wheel to zoom",12,Muted));
        var tools=new WrapPanel{Margin=new Thickness(0,6,0,4)};top.Children.Add(tools);
        var query=CaptureField(240);query.Width=200;query.ToolTip="Search operators: title:, tag:, folder:, is:pinned";
        var tagBox=new ComboBox{Width=155,MaxDropDownHeight=300};ApplyControlStyle(tagBox);
        var allTags=notes.SelectMany(n=>NoteStore.SplitTags(n.Tags)).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(t=>t,StringComparer.OrdinalIgnoreCase).ToArray();
        tagBox.ItemsSource=new[]{"All tags"}.Concat(allTags).ToArray();tagBox.SelectedIndex=0;
        var connected=new CheckBox{Content="Connected only",Foreground=Ink,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,8,0)};
        var labels=new CheckBox{Content="Labels",IsChecked=preferences.GraphLabels,Foreground=Ink,VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(8,0,8,0)};
        var graph=new NotesGraphSurface{ShowGrid=preferences.GraphGrid,FolderColors=preferences.GraphFolderColors};graph.SetLabels(preferences.GraphLabels);
        string? center=null,openId=null;Action rebuild=()=>{};
        var summary=T("",12,Muted);summary.TextWrapping=TextWrapping.Wrap;top.Children.Add(summary);
        var area=new Grid();area.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});area.ColumnDefinitions.Add(new(){Width=new GridLength(240)});root.Children.Add(area);
        var graphBorder=new Border{Child=graph,CornerRadius=new CornerRadius(10),BorderBrush=Line,BorderThickness=new Thickness(1),Margin=new Thickness(0,6,6,0),ClipToBounds=true};area.Children.Add(graphBorder);
        var info=new StackPanel{Margin=new Thickness(9)};var details=new Border{Child=new ScrollViewer{Content=info,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled},Background=Panel,BorderBrush=Line,BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(10),Margin=new Thickness(0,6,0,0)};Grid.SetColumn(details,1);area.Children.Add(details);
        var name=T("Select a note",19,Ink);name.TextWrapping=TextWrapping.Wrap;var metadata=T("",12,Muted);metadata.TextWrapping=TextWrapping.Wrap;var connections=T("",12,Accent);connections.TextWrapping=TextWrapping.Wrap;
        var open=Btn("Open note",()=>{if(graph.Current is GraphNode n){openId=n.Id;dlg.DialogResult=true;}});
        var local=Btn("Local graph",()=>{if(graph.Current is GraphNode n){center=n.Id;rebuild();}});
        var global=Btn("Global graph",()=>{center=null;rebuild();});
        var legend=new StackPanel();
        Add(info,T("SELECTED NOTE",10,Accent),name,metadata,connections,open,local,global,T("FOLDER COLORS",10,Accent),legend,T("Node size indicates visible connections. Duplicate titles are not guessed. Missing and ambiguous link totals refer to the whole library.",11,Muted));
        GraphData current=new(Array.Empty<GraphNode>(),Array.Empty<GraphEdge>(),0,false,0,0,null);
        void Selection(GraphNode? n){open.IsEnabled=local.IsEnabled=n!=null;name.Text=n?.Title??"Select a note";metadata.Text=n==null?"Click a node to inspect its details.":(n.Folder.Length==0?"Unfiled":n.Folder)+"\n"+(n.Tags.Length==0?"No tags":n.Tags)+(n.Pinned?"\nPinned":"");if(n==null){connections.Text="";return;}int i=Array.FindIndex(current.Nodes,x=>x.Id==n.Id);connections.Text=$"{current.Edges.Count(e=>e.Source==i)} outgoing · {current.Edges.Count(e=>e.Target==i)} incoming (visible)";}
        void Rebuild(){
            if(center!=null&&!notes.Any(n=>n.Id==center))center=null;
            string tag=tagBox.SelectedIndex>0?allTags[tagBox.SelectedIndex-1]:"";
            current=NotesGraph.Build(notes,linkIndex,center,tag,query.Text.Trim(),connected.IsChecked==true);
            graph.SetData(current);global.IsEnabled=center!=null;
            string scope=center==null?"Global graph":"Local graph · "+(notes.FirstOrDefault(n=>n.Id==center)?.Title??"");
            summary.Text=$"{scope} · {current.Nodes.Length} / {current.Total} matching notes · {current.Edges.Length} links · Library: {current.Missing} missing, {current.Ambiguous} ambiguous"+(current.Total>NotesGraph.MaxNodes?" · Node cap reached; narrow filters.":"")+(current.EdgeLimit?" · Link cap reached.":"")+(center!=null?" · Center always shown.":"");
            legend.Children.Clear();var folders=current.Nodes.Select(n=>n.Folder.Split('/')[0]).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s=>s,StringComparer.OrdinalIgnoreCase).ToArray();
            foreach(var f in (preferences.GraphFolderColors?folders.Take(20):Enumerable.Empty<string>())){var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new Thickness(0,2,0,2)};var dot=new Border{Width=10,Height=10,CornerRadius=new CornerRadius(5),Background=NotesGraphSurface.ColorForFolder(f),Margin=new Thickness(0,0,6,0),VerticalAlignment=VerticalAlignment.Center};var label=T(f.Length==0?"Unfiled":f,11,Muted);label.MaxWidth=180;label.TextTrimming=TextTrimming.CharacterEllipsis;Add(row,dot,label);legend.Children.Add(row);}if(preferences.GraphFolderColors&&folders.Length>20)legend.Children.Add(T($"+ {folders.Length-20} other folders",11,Muted));
        }
        rebuild=Rebuild;
        graph.SelectionChanged+=Selection;graph.OpenRequested+=n=>{openId=n.Id;dlg.DialogResult=true;};
        Add(tools,T("Search",11,Muted),query,T("Tag",11,Muted),tagBox,connected,labels,Btn("Apply",Rebuild),Btn("Current note",()=>{if(selected!=null){center=selected.Id;Rebuild();}}),Btn("Fit",graph.Fit),Btn("−",()=>graph.Zoom(1/1.2)),Btn("+",()=>graph.Zoom(1.2)),Btn("Reset layout",Rebuild),Btn("Close",dlg.Close));
        labels.Checked+=(_,_)=>graph.SetLabels(true);labels.Unchecked+=(_,_)=>graph.SetLabels(false);
        query.KeyDown+=(_,e)=>{if(e.Key==Key.Enter){Guard(Rebuild);e.Handled=true;}};
        dlg.PreviewKeyDown+=(_,e)=>{if(e.Key==Key.Escape){dlg.Close();e.Handled=true;}else if(e.Key==Key.Enter&&graph.IsKeyboardFocused&&graph.Current is GraphNode n){openId=n.Id;dlg.DialogResult=true;e.Handled=true;}};
        dlg.Loaded+=(_,_)=>Guard(Rebuild);
        dlg.ShowDialog();if(openId!=null)SwitchTab(openId); // re-resolve ID and use existing guarded navigation
    }
}
