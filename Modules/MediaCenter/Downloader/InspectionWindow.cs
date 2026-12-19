using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ZModuleSdk;

namespace ZMediaDownloader;

internal sealed record InspectionResult(DownloadJob Job,MediaDetails? Details,string? Error)
{
    public override string ToString()=>Details==null?"Failed · "+Job.Site:Job.Title;
}
internal sealed class InspectionWindow : Window
{
    private sealed record Choice(string Label,MediaFormat? Format){public override string ToString()=>Label;}
    private readonly ListBox entries=new(){MinWidth=180};
    private readonly ComboBox type=new(){ItemsSource=new[]{"All formats","Video + audio","Video only","Audio only"},SelectedIndex=0};
    private readonly TextBox query=ModuleDesign.Input(),filename=ModuleDesign.Input();
    private readonly ComboBox primary=new(),audio=new(),language=new();
    private readonly CheckBox subs=new(){Content="Save manual subtitles"},auto=new(){Content="Save automatic captions"};
    private readonly TextBlock info=ModuleDesign.Label(""),estimate=ModuleDesign.Label(""),status=ModuleDesign.Label("");
    private readonly Button apply,reset;
    private readonly bool hasFfmpeg;private readonly Action onApply;
    private bool loading;private InspectionResult? selected;
    internal InspectionWindow(Window owner,IReadOnlyList<InspectionResult> results,bool hasFfmpeg,Action onApply)
    {
        this.hasFfmpeg=hasFfmpeg;this.onApply=onApply;
        Owner=owner;Title="Media Inspection Studio";Width=1060;Height=690;MinWidth=720;MinHeight=500;WindowStartupLocation=WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty,ModuleTheme.Background);SetResourceReference(ForegroundProperty,ModuleTheme.Text);FontFamily=new FontFamily("Segoe UI");FontSize=13;UseLayoutRounding=true;
        var root=new DockPanel{Margin=new Thickness(16)};Content=root;
        var top=new StackPanel{Margin=new Thickness(0,0,0,10)};top.Children.Add(ModuleDesign.Heading("MEDIA / INSPECTION STUDIO"));top.Children.Add(ModuleDesign.Label("Select an inspected link, choose the exact streams and save the choices to its queue entry. Nothing is downloaded here."));DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
        var bottom=new StackPanel{Margin=new Thickness(0,8,0,0)};status.TextWrapping=TextWrapping.Wrap;bottom.Children.Add(status);
        var buttons=new WrapPanel();apply=ModuleDesign.Action("Apply exact formats",Apply,ModuleDesign.PrimaryStyle);reset=ModuleDesign.Action("Return to saved preset",Reset);var close=ModuleDesign.Action("Close",Close);foreach(var b in new[]{apply,reset,close}){b.Margin=new Thickness(0,4,8,0);buttons.Children.Add(b);}bottom.Children.Add(buttons);DockPanel.SetDock(bottom,Dock.Bottom);root.Children.Add(bottom);
        var grid=new Grid();grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(1,GridUnitType.Star),MinWidth=180});grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(3,GridUnitType.Star),MinWidth=400});root.Children.Add(grid);
        var left=new DockPanel{Margin=new Thickness(0,0,12,0)};var leftLabel=ModuleDesign.Label($"INSPECTED LINKS · {results.Count}");DockPanel.SetDock(leftLabel,Dock.Top);left.Children.Add(leftLabel);entries.ItemsSource=results;left.Children.Add(entries);grid.Children.Add(left);
        var right=new StackPanel();var scroll=new ScrollViewer{Content=right,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};Grid.SetColumn(scroll,1);grid.Children.Add(scroll);
        info.TextWrapping=TextWrapping.Wrap;right.Children.Add(info);Field(right,"Format category",type);Field(right,"Search format ID, resolution, FPS, codec, container or bitrate",query);query.MaxLength=120;Field(right,"Primary source format (exact ID)",primary);Field(right,"Optional separate audio stream (requires FFmpeg)",audio);
        estimate.TextWrapping=TextWrapping.Wrap;right.Children.Add(estimate);Field(right,"Custom filename stem (optional; extension chosen by engine)",filename);filename.MaxLength=100;
        right.Children.Add(subs);right.Children.Add(auto);Field(right,"Subtitle language (reported by source)",language);
        var note=ModuleDesign.Label("Exact formats replace the normal quality and conversion preset. Single streams retain their original container; merging uses yt-dlp's compatible container choice. Metadata and thumbnail preferences remain unchanged. Format availability may change before downloading.");note.TextWrapping=TextWrapping.Wrap;right.Children.Add(note);
        entries.SelectionChanged+=(_,_)=>LoadSelection();type.SelectionChanged+=(_,_)=>RefreshFormats();query.TextChanged+=(_,_)=>RefreshFormats();primary.SelectionChanged+=(_,_)=>RefreshAudio();audio.SelectionChanged+=(_,_)=>UpdateEstimate();subs.Checked+=(_,_)=>RefreshLanguages();subs.Unchecked+=(_,_)=>RefreshLanguages();auto.Checked+=(_,_)=>RefreshLanguages();auto.Unchecked+=(_,_)=>RefreshLanguages();
        entries.SelectedIndex=results.Count>0?0:-1;
    }
    private static void Field(Panel p,string text,Control c){var label=ModuleDesign.Label(text);label.Margin=new Thickness(0,10,0,3);p.Children.Add(label);p.Children.Add(c);}
    private void LoadSelection()
    {
        selected=entries.SelectedItem as InspectionResult;loading=true;
        var d=selected?.Details;var saved=selected?.Job.Preferences;var exact=saved?.Exact;
        info.Text=d==null?selected?.Error??"Select a result.":$"{d.Title}\n{d.Uploader} · {d.Site} · {(d.Duration is double duration?$"{duration:0} seconds":"Unknown duration")} · {d.Formats.Count} selectable formats";
        apply.IsEnabled=d!=null;reset.IsEnabled=d!=null;
        primary.ItemsSource=null;audio.ItemsSource=null;language.ItemsSource=null;type.SelectedIndex=0;query.Clear();filename.Text=exact?.FileName??"";subs.IsChecked=saved?.Subs??false;auto.IsChecked=saved?.AutoSubs??false;
        loading=false;RefreshFormats(exact?.Primary);RefreshAudio(exact?.Audio);RefreshLanguages(exact?.Language);
        bool changed=exact!=null&&((primary.SelectedItem as MediaFormat)?.Id!=exact.Primary||((audio.SelectedItem as Choice)?.Format?.Id)!=exact.Audio||(exact.Language!=null&&(language.SelectedItem as string)!=exact.Language));
        status.Text=d==null?"No format choices available for this link.":changed?"Some saved formats or languages are no longer available. Choose replacements and apply explicitly, or keep the saved job unchanged.":exact!=null?"Saved exact selection loaded. Apply any changes before switching links.":"Choose a format and apply it, or close to keep the current preset.";
    }
    private void RefreshFormats(string? preferred=null)
    {
        if(loading)return;var old=preferred??(primary.SelectedItem as MediaFormat)?.Id;var q=query.Text.Trim();var kind=type.SelectedItem as string??"All formats";
        var items=(selected?.Details?.Formats??Array.Empty<MediaFormat>()).Where(f=>(kind=="All formats"||f.Kind==kind)&&(q.Length==0||f.Display.Contains(q,StringComparison.OrdinalIgnoreCase))).ToArray();
        loading=true;primary.ItemsSource=items;primary.SelectedItem=items.FirstOrDefault(f=>f.Id==old);if(primary.SelectedIndex<0&&items.Length>0)primary.SelectedIndex=0;loading=false;RefreshAudio();
    }
    private void RefreshAudio(string? preferred=null)
    {
        if(loading)return;var old=preferred??(audio.SelectedItem as Choice)?.Format?.Id;var f=primary.SelectedItem as MediaFormat;var items=new List<Choice>{new("No separate audio stream",null)};
        if(f is {HasVideo:true,HasAudio:false}&&hasFfmpeg&&selected?.Details is { } d)items.AddRange(d.Formats.Where(x=>x.HasAudio&&!x.HasVideo).Select(x=>new Choice(x.Display,x)));
        loading=true;audio.ItemsSource=items;audio.SelectedItem=items.FirstOrDefault(x=>x.Format?.Id==old)??items[0];audio.IsEnabled=items.Count>1;loading=false;UpdateEstimate();
    }
    private void RefreshLanguages(string? preferred=null)
    {
        if(loading)return;var old=preferred??language.SelectedItem as string;var tags=new List<string>();if(selected?.Details is { } d){if(subs.IsChecked==true)tags.AddRange(d.Subtitles);if(auto.IsChecked==true)tags.AddRange(d.AutoSubtitles);}
        var items=new[]{"Default English"}.Concat(tags.Distinct().OrderBy(x=>x,StringComparer.Ordinal)).ToArray();language.ItemsSource=items;language.SelectedItem=items.Contains(old)?old:items[0];language.IsEnabled=subs.IsChecked==true||auto.IsChecked==true;
    }
    private void UpdateEstimate()
    {
        if(loading)return;var f=primary.SelectedItem as MediaFormat;var a=(audio.SelectedItem as Choice)?.Format;
        if(f==null){estimate.Text="No matching format.";return;}
        var bytes=a==null?f.Bytes:f.Bytes+a.Bytes;
        estimate.Text=$"Selected: {f.Kind} · {MediaInspection.Size(bytes,f.Approximate||a?.Approximate==true)}{(a!=null?" before merging":"")}"+(f.HasVideo&&!f.HasAudio&&a==null?" · Video will be silent.":"")+(f.HasVideo&&!f.HasAudio&&!hasFfmpeg?" Configure FFmpeg to combine separate audio.":"");
    }
    private void Apply()
    {
        if(selected?.Details==null||primary.SelectedItem is not MediaFormat f){status.Text="Choose a source format.";return;}
        var j=selected.Job;if(j.State!="Queued"||j.Destination!=null||j.Preferences.Playlist){status.Text="This job is no longer editable.";return;}
        try{var a=(audio.SelectedItem as Choice)?.Format;var lang=language.SelectedItem as string;var stem=filename.Text.Trim();var exact=new ExactFormat(f.Id,a?.Id,stem.Length==0?null:stem,lang=="Default English"?null:lang);exact.Validate();
            var p=j.Preferences with{Exact=exact,Subs=subs.IsChecked==true,AutoSubs=auto.IsChecked==true};p.Validate();j.Preferences=p;j.SettingsChanged();onApply();status.Text="Saved exact source selection: "+exact.Label+". Start the queue to download.";
        }catch(Exception ex){status.Text=ex.Message;}
    }
    private void Reset(){if(selected?.Details==null)return;var j=selected.Job;if(j.State!="Queued"||j.Destination!=null)return;j.Preferences=j.Preferences with{Exact=null};j.SettingsChanged();onApply();LoadSelection();status.Text="Returned to normal download preset (current subtitle toggles retained).";}
}
