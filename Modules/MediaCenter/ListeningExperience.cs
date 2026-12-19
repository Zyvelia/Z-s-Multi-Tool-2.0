using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using ZModuleSdk;

namespace ZMediaCenter;

public partial class PlayerWindow
{
    private DateTime? sleepDeadline;
    private bool sleepAtEnd;
    private Window? lyricsWindow;
    private ListBox? lyricsList;
    private TextBlock? lyricsHeader;
    private LocalLyrics? lyrics;
    private string? lyricsPath;
    private int lyricsGeneration,activeLyric=-1;
    private readonly System.Threading.SemaphoreSlim lyricsGate=new(1,1);

    private void TickListening(){
        if(sleepDeadline is DateTime due){if(DateTime.UtcNow>=due){ExpireSleep();}else SleepButton.Content="Sleep · "+Clock((due-DateTime.UtcNow).TotalSeconds);}
        TryCrossfade();UpdateLyrics();
    }
    private void ResetSleep(){sleepDeadline=null;sleepAtEnd=false;SleepButton.Content="Sleep timer";}
    private void ExpireSleep(){
        ResetSleep();CancelCrossfade();
        if(activeStream!=null){StopPlayback();StatusLabel.Text="Sleep timer ended · stream stopped.";return;}
        if(playing){if(opened)TogglePlayback();if(playing){resumePosition=PlaybackPosition();ReleaseEngine();playing=false;opened=false;resumePending=current!=null;Seek.IsEnabled=false;SavePlayback();Notify();}}
        StatusLabel.Text="Sleep timer ended · playback paused.";
    }
    private bool SleepAtTrackEnd(){
        if(sleepDeadline is DateTime due&&DateTime.UtcNow>=due){ResetSleep();StopPlayback();StatusLabel.Text="Sleep timer ended · queue retained.";return true;}
        if(!sleepAtEnd)return false;ResetSleep();StopPlayback();StatusLabel.Text="Sleep timer ended after the track · queue retained.";return true;
    }
    private void SleepClick(object sender,RoutedEventArgs e){
        var menu=MusicMenu(sender as FrameworkElement??SleepButton);
        void Add(string label,Action action)=>MusicAction(menu,label,(_,_)=>action());
        foreach(int minutes in new[]{15,30,45,60,90,120})Add(minutes+" minutes",()=>{sleepAtEnd=false;sleepDeadline=DateTime.UtcNow.AddMinutes(minutes);SleepButton.Content="Sleep · "+Clock(minutes*60);StatusLabel.Text="Sleep timer armed for "+minutes+" minutes.";});
        Add("After current track",()=>{if(current==null){StatusLabel.Text="Select a track first.";return;}CancelCrossfade();sleepDeadline=null;sleepAtEnd=true;SleepButton.Content="Sleep · track end";StatusLabel.Text="Playback will stop after the track ends.";});
        menu.Items.Add(new Separator());Add("Cancel sleep timer",()=>{ResetSleep();StatusLabel.Text="Sleep timer cancelled.";});menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom;menu.IsOpen=true;
    }
    private void LyricsClick(object sender,RoutedEventArgs e){
        if(lyricsWindow!=null){lyricsWindow.Activate();return;}
        var panel=new DockPanel{Margin=new Thickness(18)};
        var top=new StackPanel{Margin=new Thickness(0,0,0,10)};DockPanel.SetDock(top,Dock.Top);panel.Children.Add(top);
        top.Children.Add(ModuleDesign.Heading("Lyrics"));lyricsHeader=new TextBlock{Text="Select a track",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(0,5,0,8)};lyricsHeader.SetResourceReference(TextBlock.ForegroundProperty,ModuleTheme.Muted);top.Children.Add(lyricsHeader);
        var reload=new Button{Content="Reload local lyrics"};reload.Click+=(_,_)=>{lyricsPath=null;UpdateLyrics();};top.Children.Add(reload);
        lyricsList=new ListBox{SelectionMode=SelectionMode.Single};ScrollViewer.SetHorizontalScrollBarVisibility(lyricsList,ScrollBarVisibility.Disabled);
        var text=new FrameworkElementFactory(typeof(TextBlock));text.SetBinding(TextBlock.TextProperty,new System.Windows.Data.Binding("Text"));text.SetValue(TextBlock.TextWrappingProperty,TextWrapping.Wrap);text.SetValue(FrameworkElement.MarginProperty,new Thickness(5,8,5,8));lyricsList.ItemTemplate=new DataTemplate{VisualTree=text};
        var container=new Style(typeof(ListBoxItem));if(Resources[typeof(ListBoxItem)] is Style parent)container.BasedOn=parent;container.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty,HorizontalAlignment.Stretch));lyricsList.ItemContainerStyle=container;
        panel.Children.Add(lyricsList);
        var window=new Window{Title="Z Music · Lyrics",Width=460,Height=620,MinWidth=320,MinHeight=300,Owner=hostOwner,WindowStartupLocation=WindowStartupLocation.CenterOwner,Content=panel};
        window.SetResourceReference(Window.BackgroundProperty,ModuleTheme.Background);window.SetResourceReference(Window.ForegroundProperty,ModuleTheme.Text);
        foreach(var type in new[]{typeof(Button),typeof(TextBlock),typeof(ListBox),typeof(ListBoxItem),typeof(System.Windows.Controls.Primitives.ScrollBar)})if(Resources[type] is Style style)window.Resources[type]=style;
        lyricsWindow=window;window.Closed+=(_,_)=>{lyricsGeneration++;lyricsWindow=null;lyricsList=null;lyricsHeader=null;lyrics=null;lyricsPath=null;activeLyric=-1;};window.Show();UpdateLyrics();
    }
    private void UpdateLyrics(){
        if(lyricsWindow==null||lyricsList==null)return;
        var path=activeStream==null?current?.Path??"":"";
        if(!Paths.Equals(lyricsPath,path)){lyricsPath=path;lyrics=null;activeLyric=-1;lyricsList.ItemsSource=null;lyricsHeader!.Text=path.Length==0?"Select a track to view lyrics.":"Loading lyrics…";int token=++lyricsGeneration;if(path.Length>0)_=LoadLyrics(path,token);return;}
        if(lyrics?.Timed!=true)return;int index=lyrics.ActiveIndex(PlaybackPosition());if(index==activeLyric)return;activeLyric=index;lyricsList.SelectedIndex=index;if(index>=0)lyricsList.ScrollIntoView(lyricsList.Items[index]);
    }
    private async Task LoadLyrics(string path,int token){
        await lyricsGate.WaitAsync();
        try{if(closing||token!=lyricsGeneration)return;var result=await Task.Run(()=>ReadLyrics(path));if(closing||token!=lyricsGeneration||lyricsList==null)return;lyrics=result.Lyrics;lyricsList.ItemsSource=lyrics.Lines;lyricsHeader!.Text=lyrics.Lines.Count==0?"No local lyrics found. Place a matching .lrc or .txt file beside the song.":(lyrics.Timed?"Synchronized · ":"Plain text · ")+result.Source;UpdateLyrics();}
        catch(Exception ex){if(!closing&&token==lyricsGeneration&&lyricsHeader!=null)lyricsHeader.Text="Lyrics unavailable: "+ex.Message;}finally{lyricsGate.Release();}
    }
    private static (LocalLyrics Lyrics,string Source) ReadLyrics(string path){
        if(!LocalMedia(path)||!File.Exists(path))return (LocalLyrics.Parse(""),"Unavailable track");
        foreach(var ext in new[]{".lrc",".txt"}){var sidecar=Path.ChangeExtension(path,ext);if(!File.Exists(sidecar))continue;using var stream=new FileStream(sidecar,FileMode.Open,FileAccess.Read,FileShare.Read);if(stream.Length>LocalLyrics.MaxChars*4L)throw new InvalidDataException("Lyrics file too large.");using var reader=new StreamReader(stream,new UTF8Encoding(false,true),true);var buffer=new char[LocalLyrics.MaxChars+1];int n=reader.ReadBlock(buffer,0,buffer.Length);return (LocalLyrics.Parse(new string(buffer,0,n)),Path.GetFileName(sidecar));}
        using var media=TagLib.File.Create(path);return (LocalLyrics.Parse(media.Tag.Lyrics??""),"Embedded lyrics");
    }
    private void DisposeListening(){ResetSleep();lyricsWindow?.Close();CancelCrossfade();}
}
