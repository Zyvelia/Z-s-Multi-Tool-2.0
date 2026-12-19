using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Microsoft.Win32;
using ZModuleSdk;

namespace ZMediaDownloader;
internal sealed partial class DownloaderView
{
    private TabItem? conversionTab;
    private readonly TextBox convertRoot=ModuleDesign.Input(),convertTitle=ModuleDesign.Input(),convertArtist=ModuleDesign.Input(),convertAlbum=ModuleDesign.Input(),convertGenre=ModuleDesign.Input();
    private readonly ComboBox convertFormat=new(){ItemsSource=ConversionPolicy.Formats,SelectedIndex=0},convertBitrate=new(){ItemsSource=new[]{64,96,128,160,192,256,320},SelectedIndex=4},convertRate=new(){ItemsSource=new[]{0,44100,48000},SelectedIndex=0},convertHeight=new(){ItemsSource=new[]{0,480,720,1080,2160},SelectedIndex=0},convertCrf=new(){ItemsSource=new[]{18,20,23,26,30,35},SelectedIndex=2};
    private readonly TextBlock conversionStatus=ModuleDesign.Label("Select files in Media library, then Metadata / convert.");
    private readonly DataGrid conversionGrid=new(){AutoGenerateColumns=false,IsReadOnly=true,CanUserAddRows=false,EnableRowVirtualization=true,EnableColumnVirtualization=true};
    private readonly ProgressBar conversionProgress=new(){Height=6,Minimum=0,Maximum=100};
    private LocalMedia[] conversionFiles=Array.Empty<LocalMedia>();private readonly List<string> convertedOutputs=new();
    private sealed record ConversionRow(string File,string Detail,string Status);
    private void BuildConversionTab(TabControl tabs)
    {
        var top=new StackPanel();top.Children.Add(PageHeading("Metadata & Conversion Studio"));top.Children.Add(ModuleDesign.Label("Inspect, convert or create tag-edited copies. Originals stay unchanged. Video conversion selects the first real video and optional first audio stream; subtitles and extra tracks are not copied."));
        var destination=Actions();convertRoot.Width=320;convertRoot.IsReadOnly=true;destination.Children.Add(convertRoot);destination.Children.Add(Action("Choose output folder",()=>{var d=new OpenFolderDialog{Title="Choose conversion output folder"};if(d.ShowDialog(DialogOwner)==true)convertRoot.Text=d.FolderName;}));top.Children.Add(destination);
        var choices=Actions();void ChoiceField(string label,ComboBox input){var p=new StackPanel{Width=140,Margin=new Thickness(0,0,6,2)};Field(p,label,input);choices.Children.Add(p);idleControls.Add(input);}
        ChoiceField("Output format",convertFormat);ChoiceField("Audio kbps",convertBitrate);ChoiceField("Sample rate (0 = original)",convertRate);ChoiceField("Max height (0 = original)",convertHeight);ChoiceField("Video CRF (lower = higher)",convertCrf);top.Children.Add(choices);
        var tags=Actions();void TagField(string label,TextBox input){var p=new StackPanel{Width=170,Margin=new Thickness(0,0,6,2)};input.MaxLength=300;Field(p,label,input);tags.Children.Add(p);idleControls.Add(input);}
        TagField("Title",convertTitle);TagField("Artist",convertArtist);TagField("Album",convertAlbum);TagField("Genre",convertGenre);top.Children.Add(tags);top.Children.Add(ModuleDesign.Label("Blank tags preserve source values where the container supports them. Metadata copy remuxes streams without re-encoding; unsupported combinations fail safely. Lossless conversion does not restore lost quality."));
        foreach(var (name,property,width) in new[]{("File",nameof(ConversionRow.File),280),("Media information / output",nameof(ConversionRow.Detail),420),("State",nameof(ConversionRow.Status),170)})conversionGrid.Columns.Add(new DataGridTextColumn{Header=name,Binding=new Binding(property),Width=new DataGridLength(width)});
        ThemeGrid(conversionGrid);var bottom=new StackPanel();var actions=Actions();actions.Children.Add(Action("Inspect selection",()=>_ = RunConversion("inspect")));actions.Children.Add(Action("Preview output paths",PreviewConversions));actions.Children.Add(Action("Convert / tag copies",()=>_ = RunConversion("convert"),true));actions.Children.Add(Action("Detect hardware encoders",()=>_ = RunConversion("encoders")));actions.Children.Add(Action("Cancel",()=>current?.Cancel(),false,false));actions.Children.Add(Action("Send outputs to Media Player",()=>{if(!Busy)SendToPlayer("Import",convertedOutputs);}));bottom.Children.Add(actions);bottom.Children.Add(conversionProgress);conversionStatus.TextWrapping=TextWrapping.Wrap;bottom.Children.Add(conversionStatus);conversionTab=new TabItem{Header="Conversion",Content=BrowseLayout(top,conversionGrid,bottom)};tabs.Items.Add(conversionTab);
    }
    private void OpenConversion()
    {
        if(Busy||disposed)return;var chosen=libraryGrid.SelectedItems.OfType<LocalMedia>().Take(ConversionPolicy.MaxBatch+1).ToArray();if(chosen.Length is <1 or >ConversionPolicy.MaxBatch){libraryStatus.Text="Select 1–50 local media files.";return;}
        conversionFiles=chosen;conversionGrid.ItemsSource=chosen.Select(f=>new ConversionRow(f.Name,f.Path,"Selected")).ToArray();conversionStatus.Text=$"{chosen.Length} files selected. Choose inspection or conversion.";if(conversionTab!=null)conversionTab.IsSelected=true;
    }
    private ConversionOptions ConversionSettings()=>new((string)convertFormat.SelectedItem,(int)convertBitrate.SelectedItem,(int)convertRate.SelectedItem,(int)convertHeight.SelectedItem,(int)convertCrf.SelectedItem,convertTitle.Text,convertArtist.Text,convertAlbum.Text,convertGenre.Text);
    private string[] PlanConversions(LocalMedia[] files,string root,ConversionOptions options)
    {
        if(files.Length==0)throw new ArgumentException("Select media in the library first.");var paths=files.Select(f=>ConversionPolicy.Target(root,f,options)).ToArray();if(paths.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=paths.Length)throw new IOException("Multiple selected files have the same output name. Convert them in separate folders.");return paths;
    }
    private void PreviewConversions(){if(Busy||disposed)return;try{var paths=PlanConversions(conversionFiles,convertRoot.Text,ConversionSettings());conversionGrid.ItemsSource=conversionFiles.Select((f,i)=>new ConversionRow(f.Name,paths[i],"Planned")).ToArray();conversionStatus.Text="Review output paths; conversion will recheck collisions.";}catch(Exception ex){conversionStatus.Text=ex.Message;}}
    private async Task RunConversion(string operation)
    {
        if(Busy||disposed)return;var files=conversionFiles.ToArray();string root=convertRoot.Text;var options=ConversionSettings();string ff,probe;string[] paths=Array.Empty<string>();
        try{ff=DownloadCore.Exe(ffmpeg.Text.Trim(),"ffmpeg.exe");probe=operation=="encoders"?ff:DownloadCore.Exe(Path.Combine(Path.GetDirectoryName(ff)!,"ffprobe.exe"),"ffprobe.exe");if(operation!="encoders"&&files.Length==0)throw new ArgumentException("Select media in the library first.");if(operation=="convert"){paths=PlanConversions(files,root,options);if(!ModuleDesign.Confirm(DialogOwner,"Create media copies?",$"Create {files.Length} new {options.Format} files in {root}? Originals will not be overwritten. First output: {paths[0]}"))return;if(Busy||disposed)return;}}
        catch(Exception ex){conversionStatus.Text=ex.Message;return;}
        using var cts=CancellationTokenSource.CreateLinkedTokenSource(session?.Lifetime??CancellationToken.None);current=cts;SetBusy(true);conversionProgress.Value=0;var rows=new List<ConversionRow>();var outputs=new List<string>();if(operation=="convert")convertedOutputs.Clear();
        try{
            if(operation=="encoders"){
                using var timeout=CancellationTokenSource.CreateLinkedTokenSource(cts.Token);timeout.CancelAfter(TimeSpan.FromSeconds(20));var found=new List<string>();int code=await Task.Run(()=>DownloadCore.RunAsync(ff,new[]{"-hide_banner","-encoders"},Path.GetDirectoryName(ff)!,line=>{if(new[]{"_nvenc","_qsv","_amf","_mf","_vaapi"}.Any(x=>line.Contains(x,StringComparison.OrdinalIgnoreCase)))lock(found){if(found.Count<100)found.Add(line.Trim());}},timeout.Token));if(code!=0)throw new IOException("Encoder listing failed.");conversionGrid.ItemsSource=found.Select(x=>new ConversionRow("Encoder",x,"Advertised")).ToArray();conversionStatus.Text=$"{found.Count} hardware encoder entries advertised; device availability not verified. Conversion uses software encoders.";return;
            }
            for(int i=0;i<files.Length;i++){
                cts.Token.ThrowIfCancellationRequested();var f=files[i];int index=i;conversionStatus.Text=$"{i+1}/{files.Length}: {f.Name}";
                var report=new Progress<(double Percent,string Message)>(p=>{if(!disposed&&ReferenceEquals(current,cts)&&!cts.IsCancellationRequested){conversionProgress.Value=(index+p.Percent/100)*100/files.Length;conversionStatus.Text=$"{index+1}/{files.Length}: {p.Message}";}});
                try{if(operation=="inspect"){
                    var info=await Task.Run(()=>ConversionPolicy.Probe(f.Path,probe,cts.Token));string detail=$"{info.Format} · {info.Duration:N1}s · {info.Streams}\nTitle: {info.Title} | Artist: {info.Artist} | Album: {info.Album} | Genre: {info.Genre}";rows.Add(new(f.Name,detail,"Inspected"));
                }else{
                    var output=await Task.Run(()=>ConversionPolicy.Convert(f,root,options,ff,probe,(p,m)=>((IProgress<(double,string)>)report).Report((p,m)),cts.Token));outputs.Add(output);rows.Add(new(f.Name,output,"Verified header"));
                }}catch(OperationCanceledException)when(cts.IsCancellationRequested){throw;}catch(Exception ex){rows.Add(new(f.Name,ex.Message,"Failed"));}
                if(disposed)break;conversionGrid.ItemsSource=rows.ToArray();conversionProgress.Value=(i+1)*100d/files.Length;
            }
            conversionStatus.Text=$"Finished · {rows.Count(x=>x.Status!="Failed")} successful · {rows.Count(x=>x.Status=="Failed")} failed.";
        }catch(OperationCanceledException){conversionStatus.Text="Cancelled; published outputs retained.";}catch(Exception ex){conversionStatus.Text=ex.Message;}
        finally{
            try{if(!disposed&&outputs.Count>0){convertedOutputs.AddRange(outputs);if(libraryWritable){var map=library.Files.ToDictionary(f=>f.Path,StringComparer.OrdinalIgnoreCase);foreach(var output in outputs){if(map.Count>=LibraryCatalog.MaxFiles&&!map.ContainsKey(output))continue;try{var f=LibraryCatalog.Read(output,null);if(f.State=="Available")map[f.Path]=f;}catch{}}if(!await SaveLibraryAsync(library with {Files=map.Values.ToList()}))conversionStatus.Text+=" Inventory save failed; files retained.";libraryScanned=false;RefreshLibraryRows();}}}
            finally{current=null;if(!disposed)SetBusy(false);}
        }
    }
}
