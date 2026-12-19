using System.Windows;
using System.Windows.Controls;
namespace ZMediaCenter;

public partial class PlayerWindow
{
    private sealed record GroupLocation(string View,string Group,string Label,string Artist,string Term,int Page,string Sort);
    private readonly Stack<GroupLocation> groupHistory=new();
    private string discographyArtist="",groupSort="Name";
    private void ResetGroupNavigation(){groupHistory.Clear();discographyArtist="";}
    private void PushGroupLocation()=>groupHistory.Push(new(view,group,groupLabel,discographyArtist,Search.Text,groupPage,groupSort));
    private void OpenBrowseGroup(BrowseGroup item){
        if(!BrowsingGroups||searchDebounce.IsEnabled)return;
        PushGroupLocation();group=item.Key;groupLabel=item.Label;Search.Clear();Refresh();
    }
    private void BackGroupNavigation(){
        if(groupHistory.TryPop(out var previous)){
            view=previous.View;group=previous.Group;groupLabel=previous.Label;discographyArtist=previous.Artist;
            Search.Text=previous.Term;groupPage=previous.Page;groupSort=previous.Sort;
        }else{ResetGroupNavigation();group="";groupLabel="";Search.Clear();groupPage=0;}
        Refresh();
    }
    private void OpenDiscography(object sender,RoutedEventArgs e){
        if(selected!=null||view!="Artists"||group.Length==0||searchDebounce.IsEnabled)return;
        PushGroupLocation();discographyArtist=group;view="Albums";group="";groupLabel="";Search.Clear();groupPage=0;Refresh();
    }
    private void UpdateGroupNavigation(bool browsing){
        GroupTools.Visibility=browsing?Visibility.Visible:Visibility.Collapsed;
        GroupBackButton.Visibility=browsing&&discographyArtist.Length>0?Visibility.Visible:Visibility.Collapsed;
        GroupSortButton.Content="Sort groups: "+(groupSort switch{"Name descending"=>"Z–A","Most tracks"=>"Most tracks","Fewest tracks"=>"Fewest tracks",_=>"A–Z"});
        GroupHint.Text=view=="Artists"?"Open an artist to explore tracks and albums":view=="Albums"?"Open an album to view its tracks":"Open a folder";
        GroupProfile.Visibility=Visibility.Collapsed;ApplyGroupArt(ProfileArtwork,null);
        ProfilePlay.IsEnabled=false;
    }
    private void ShowGroupSort(object sender,RoutedEventArgs e){
        var menu=MusicMenu(GroupSortButton);
        foreach(var value in new[]{"Name","Name descending","Most tracks","Fewest tracks"}){
            var choice=value;MusicAction(menu,(choice==groupSort?"✓  ":"    ")+choice,(_,__)=>{groupSort=choice;groupPage=0;Refresh();});
        }
        menu.Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom;menu.IsOpen=true;
    }
    private IEnumerable<BrowseGroup> OrderGroups(IEnumerable<BrowseGroup> rows)=>groupSort switch{
        "Name descending"=>rows.OrderByDescending(g=>g.Label,Paths).ThenByDescending(g=>g.Subtitle,Paths).ThenBy(g=>g.Key,Paths),
        "Most tracks"=>rows.OrderByDescending(g=>g.Count).ThenBy(g=>g.Label,Paths).ThenBy(g=>g.Subtitle,Paths),
        "Fewest tracks"=>rows.OrderBy(g=>g.Count).ThenBy(g=>g.Label,Paths).ThenBy(g=>g.Subtitle,Paths),
        _=>rows.OrderBy(g=>g.Label,Paths).ThenBy(g=>g.Subtitle,Paths).ThenBy(g=>g.Key,Paths)};
    private void RenderGroupProfile(Track? first=null,int? total=null){
        if(selected!=null||group.Length==0||view is not ("Albums" or "Artists"))return;
        bool album=view=="Albums";var paths=legacyPagePaths;int count=total??paths?.Count??0;
        GroupProfile.Visibility=Visibility.Visible;ProfileKind.Text=album?"ALBUM • LOCAL LIBRARY":"ARTIST • LOCAL LIBRARY";
        ProfileTitle.Text=groupLabel;ProfileTitle.ToolTip=groupLabel;
        ProfileDiscography.Visibility=album?Visibility.Collapsed:Visibility.Visible;
        ProfilePlay.IsEnabled=count>0;ProfilePlay.Content=Search.Text.Trim().Length==0?(album?"▶ Play album":"▶ Play artist"):"▶ Play results";
        string detail=$"{count:N0} {(Search.Text.Trim().Length==0?"tracks":"matching tracks")}";
        if(count>0&&(first!=null||paths is {Count:>0})){
            var sample=first?.Path??paths![0];var metadata=first!=null?first.Metadata:ReadMetadata(sample);
            if(album){detail=(string.IsNullOrWhiteSpace(metadata?.Artist)?"Unknown artist":metadata!.Artist)+" · "+detail;if(metadata?.Year is uint year&&year>0)detail+=" · "+year;}
            if(ArtworkMode!="Off")_=LoadGroupArtwork(groupGeneration,new(){(sample,ProfileArtwork)});
        }
        ProfileDetails.Text=detail;ProfileDetails.ToolTip=detail;
    }
    private void PlayGroupResults(object sender,RoutedEventArgs e){
        if(searchDebounce.IsEnabled||GroupProfile.Visibility!=Visibility.Visible||queueQueryBusy)return;
        if(displayedPage is {Total:>0} page){
            if(page.Offset==0&&TrackList.Items.Count>0){TrackList.SelectedIndex=0;StartSelection();}
            else _=PlayFirstIndexedGroup();
            return;
        }
        if(legacyPagePaths is not {Count:>0})return;
        trackPageOffset=0;ShowLegacyPage(null);TrackList.SelectedIndex=0;StartSelection();
    }
    private async Task PlayFirstIndexedGroup(){
        if(queueQueryBusy)return;
        using var request=CancellationTokenSource.CreateLinkedTokenSource(libraryLifetime.Token);queuePageRequest=request;
        queueQueryBusy=true;int generation=trackPageGeneration,intent=playbackIntent;
        try{
            var result=await QueryTracks(Search.Text.Trim(),library.Sort,library.SortDescending,0,PlaybackSession.MaxEntries,request.Token,false);
            if(closing||generation!=trackPageGeneration||intent!=playbackIntent||searchDebounce.IsEnabled||result.Paths.Count==0)return;
            var rows=await LoadBrowseRows(result.Paths,request.Token);
            if(closing||generation!=trackPageGeneration||intent!=playbackIntent||searchDebounce.IsEnabled)return;
            queue=rows;shuffleCycle.Reset();queueWindowLimited=result.Total>PlaybackSession.MaxEntries;Start(0);
        }catch(OperationCanceledException){}catch(Exception ex){if(!closing&&generation==trackPageGeneration)StatusLabel.Text="Cannot play group: "+ex.Message;}
        finally{if(ReferenceEquals(queuePageRequest,request))queuePageRequest=null;queueQueryBusy=false;}
    }
}
