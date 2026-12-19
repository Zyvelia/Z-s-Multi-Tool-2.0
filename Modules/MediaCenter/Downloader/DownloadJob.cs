using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace ZMediaDownloader;

internal sealed class DownloadJob : INotifyPropertyChanged
{
    public string Url {get;}
    public Guid Id {get;}
    internal string MediaKey {get;}
    public JobPreferences Preferences {get;set;}
    public string Format=>Preferences.Exact is { } exact?"Exact · "+exact.Label:Preferences.Preset+ (Preferences.Height>0? $" · {Preferences.Height}p":"");
    public DateTimeOffset? Finished {get;set;}
    private DateTimeOffset? scheduledUtc;
    public DateTimeOffset? ScheduledUtc {get=>scheduledUtc;set{scheduledUtc=value;PropertyChanged?.Invoke(this,new(nameof(ScheduleLabel)));}}
    public string ScheduleLabel=>ScheduledUtc?.ToLocalTime().ToString("g")??"Manual";
    public int AutomaticAttempts {get;set;}
    public bool LastTransient {get;set;}
    private string failure="";
    public string Failure {get=>failure;set=>Set(ref failure,value); }
    public void SettingsChanged()=>PropertyChanged?.Invoke(this,new(nameof(Format)));
    public string Site=>new Uri(Url).Host;
    private string title="Awaiting media details",output="—";
    public string Title{get=>title;set=>Set(ref title,value);}
    public string Output{get=>output;set=>Set(ref output,value);}
    public string? LastFile{get;set;}
    public string? Destination{get;set;}
    private string state="Queued",progress="—",speed="—",eta="—";
    public string State{get=>state;set=>Set(ref state,value);}
    public string Progress{get=>progress;set=>Set(ref progress,value);}
    public string Speed{get=>speed;set=>Set(ref speed,value);}
    public string Eta{get=>eta;set=>Set(ref eta,value);}
    public DownloadJob(string url,JobPreferences preferences,Guid? id=null){Url=url;MediaKey=CollectionCatalog.Key(url);Preferences=preferences;Id=id??Guid.NewGuid();title=Site+" · awaiting details";}
    public event PropertyChangedEventHandler? PropertyChanged;
    private void Set(ref string field,string value,[CallerMemberName]string? property=null){if(field==value)return;field=value;PropertyChanged?.Invoke(this,new(property));}
    public void Reset(){State="Queued";Progress=Speed=Eta="—";Finished=null;Failure="";}
}

