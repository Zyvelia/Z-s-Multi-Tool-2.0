using Microsoft.Win32;
using System.IO;
using System.Text.Json;
using ZModuleSdk;
namespace ZMediaDownloader;

internal sealed partial class DownloaderView
{
    // Portable profiles contain media options only; no executable paths, tokens, subscriptions or automation.
    private sealed record PortableProfile(int Version,JobPreferences Options);
    private void ExportProfile()
    {
        if(Busy)return;
        try{
            var options=CapturePreferences() with {Cookies=CookieMode.Inherit,CookieFile=""};var dialog=new SaveFileDialog{Title="Export download profile",Filter="ZMT download profile (*.json)|*.json",FileName="download-profile.json",DefaultExt=".json",AddExtension=true,OverwritePrompt=true};
            if(dialog.ShowDialog(DialogOwner)!=true)return;
            var path=dialog.FileName;var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{File.WriteAllText(temp,JsonSerializer.Serialize(new PortableProfile(1,options),new JsonSerializerOptions{WriteIndented=true}));File.Move(temp,path,true);}finally{if(File.Exists(temp))File.Delete(temp);}
            status.Text="Download profile exported.";
        }catch(Exception ex){status.Text="Profile export failed: "+ex.Message;}
    }
    private void ImportProfile()
    {
        if(Busy)return;
        try{
            var dialog=new OpenFileDialog{Title="Import download profile",Filter="ZMT download profile (*.json)|*.json",CheckFileExists=true};if(dialog.ShowDialog(DialogOwner)!=true)return;
            var path=dialog.FileName;if(new FileInfo(path).Length>65536)throw new InvalidDataException("Profile too large.");
            var profile=JsonSerializer.Deserialize<PortableProfile>(File.ReadAllText(path));if(profile==null||profile.Version!=1||profile.Options==null||profile.Options.Exact!=null)throw new InvalidDataException("Unsupported profile.");
            var p=profile.Options;p.Validate();
            if(!ModuleDesign.Confirm(DialogOwner,"Apply download profile?",$"Use {p.Preset}, maximum resolution {(p.Height==0?"best":p.Height+"p")} and destination {p.Folder}? Existing queued jobs, tool paths and automation will not change."))return;
            folder.Text=p.Folder;preset.SelectedItem=preset.Items.OfType<Choice<Preset>>().First(x=>x.Value==p.Preset);quality.SelectedItem=quality.Items.OfType<Choice<int>>().First(x=>x.Value==p.Height);
            playlist.IsChecked=p.Playlist;limit.Text=p.Limit.ToString();subs.IsChecked=p.Subs;autoSubs.IsChecked=p.AutoSubs;metadata.IsChecked=p.Metadata;thumbnail.IsChecked=p.Thumbnail;rate.Text=p.Rate.ToString();
            status.Text="Profile applied to input controls. Save preferences to keep it, or add new links. Existing jobs unchanged.";
        }catch(Exception ex){status.Text="Profile import failed: "+ex.Message;}
    }
}
