using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace ZMediaCenter;

public partial class PlayerWindow
{
    private ShuffleMode ActiveShuffleMode=>ShufflePolicy.Parse(library.ShuffleMode);
    private ShuffleTrack ShuffleMetadata(int i){
        var t=queue[i];var m=library.Metadata.TryGetValue(t.Path,out var updated)?updated:t.Metadata;
        return new(t.Path,m?.Artist??"",m?.LastPlayed,m?.Plays??0,m?.Favorite??false);
    }
    private void RefreshShuffleMetadata(string path,TrackMetadata metadata){
        // Queue snapshots can survive SQLite cache eviction and saving the dirty overlay.
        for(int i=0;i<queue.Count;i++)if(Paths.Equals(queue[i].Path,path))queue[i]=queue[i] with{Metadata=metadata};
    }
    private void ChooseShuffleMode(ShuffleMode? mode){
        if(!ready||closing)return;
        CancelCrossfade();crossfadeAttempted=false;
        bool wasEnabled=library.Shuffle;
        library.Shuffle=mode.HasValue;
        if(mode.HasValue)library.ShuffleMode=mode.Value.ToString();
        // Retain played history and explicit Play Next entries when switching active modes.
        if(wasEnabled!=library.Shuffle){shuffleCycle.Reset();if(library.Shuffle&&index>=0)shuffleCycle.Record(index);}
        UpdateModes();Save();SavePlayback();
    }
    private void ToggleShuffle(object sender,RoutedEventArgs e){
        if(!ready||closing)return;
        var menu=MusicMenu(ShuffleButton);menu.Placement=PlacementMode.Top;
        MusicAction(menu,(!library.Shuffle?"●  ":"")+"Shuffle off",(_,__)=>ChooseShuffleMode(null));
        foreach(var mode in Enum.GetValues<ShuffleMode>()){
            var selected=library.Shuffle&&ActiveShuffleMode==mode;
            var label=(selected?"●  ":"")+ShufflePolicy.Label(mode);
            var item=MusicAction(menu,label,(_,__)=>ChooseShuffleMode(mode));
            ToolTipService.SetIsEnabled(item, false);
            item.ToolTip=mode switch{
                ShuffleMode.Classic=>"Random; repeat all can revisit tracks.",
                ShuffleMode.Smart=>"Prefer tracks you haven't played recently.",
                ShuffleMode.FullRotation=>"Play every queue entry before repeating.",
                ShuffleMode.ArtistBalanced=>"Prefer a different artist when possible.",
                ShuffleMode.Discovery=>"Give rarely played tracks more chance.",
                ShuffleMode.FavoritesMix=>"Favor starred tracks without excluding others.",
                _=>"Shuffle mode"};
        }
        menu.IsOpen=true;
    }
}
