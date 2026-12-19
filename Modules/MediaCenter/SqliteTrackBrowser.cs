using System.IO;
namespace ZMediaCenter;

internal sealed record GroupSample(string Path,int Count);
internal sealed record GroupPage(int Total,int Offset,IReadOnlyList<GroupSample> Groups);
internal sealed record TrackPage(int Total,int Offset,IReadOnlyList<string> Paths);
internal sealed partial class SqliteMusicLibrary
{
    internal const int BrowsePageSize=200;
    // Derived index: authoritative tracks/metadata remain in schema 1. An older writer
    // changes library_state.revision, so a later new client rebuilds stale derived rows.
    private static void BrowseSchema(WindowsSqlite db){
        db.Execute("CREATE TABLE IF NOT EXISTS browse_state (id INTEGER PRIMARY KEY CHECK(id=1), revision TEXT NOT NULL)");
        db.Execute("CREATE TABLE IF NOT EXISTS browse_tracks (ordinal INTEGER PRIMARY KEY, path TEXT NOT NULL, path_key TEXT NOT NULL UNIQUE, title TEXT NOT NULL, artist TEXT NOT NULL, album TEXT NOT NULL, genre TEXT NOT NULL, duration INTEGER NOT NULL, added INTEGER NOT NULL, played INTEGER NOT NULL, plays INTEGER NOT NULL, track_no INTEGER NOT NULL DEFAULT 4294967295)");
        db.Execute("CREATE TABLE IF NOT EXISTS browse_format_265 (id INTEGER PRIMARY KEY CHECK(id=1), revision TEXT NOT NULL)");
        bool hasTrackNumber=false;
        using(var columns=db.Prepare("PRAGMA table_info(browse_tracks)")){while(columns.Step())if(columns.ReadText(1)=="track_no")hasTrackNumber=true;}
        if(!hasTrackNumber)db.Execute("ALTER TABLE browse_tracks ADD COLUMN track_no INTEGER NOT NULL DEFAULT 4294967295");
        db.Execute("CREATE INDEX IF NOT EXISTS browse_title ON browse_tracks(title,path_key)");
        db.Execute("CREATE INDEX IF NOT EXISTS browse_artist ON browse_tracks(artist,title,path_key)");
        db.Execute("CREATE INDEX IF NOT EXISTS browse_album ON browse_tracks(album,title,path_key)");
        db.Execute("CREATE INDEX IF NOT EXISTS browse_group_artist_265 ON browse_tracks(("+GroupArtist+"),title,path_key)");
        db.Execute("CREATE INDEX IF NOT EXISTS browse_group_album_265 ON browse_tracks(("+GroupArtist+"),("+GroupAlbum+"),track_no,title,path_key)");
    }
    private static bool BrowseCurrent(WindowsSqlite db,string expected){using var s=db.Prepare("SELECT b.revision,f.revision FROM browse_state b JOIN browse_format_265 f ON f.id=b.id WHERE b.id=1");return s.Step()&&s.ReadText(0)==expected&&s.ReadText(1)==expected;}
    private static void SetBrowseRevision(WindowsSqlite db,string next){using var s=db.Prepare("INSERT OR REPLACE INTO browse_state(id,revision) VALUES(1,?)");s.Text(1,next);s.Run();using var f=db.Prepare("INSERT OR REPLACE INTO browse_format_265(id,revision) VALUES(1,?)");f.Text(1,next);f.Run();}
    private static long DurationKey(double seconds)=>double.IsFinite(seconds)&&seconds>0?(long)Math.Min(seconds*1000000,1e15):0;
    private static void BindBrowseFields(WindowsSqlite.Statement s,int first,string p,TrackMetadata? m){
        s.Text(first,Key(string.IsNullOrWhiteSpace(m?.Title)?Path.GetFileNameWithoutExtension(p):m!.Title));s.Text(first+1,Key(m?.Artist??""));s.Text(first+2,Key(m?.Album??""));s.Text(first+3,Key(m?.Genre??""));s.Number(first+4,DurationKey(m?.Seconds??0));s.Number(first+5,m?.Added.Ticks??0);s.Number(first+6,m?.LastPlayed?.Ticks??0);s.Number(first+7,m?.Plays??0);s.Number(first+8,m?.TrackNumber is uint n&&n>0?n:uint.MaxValue);
    }
    private static void RebuildBrowse(WindowsSqlite db,LibraryData state){
        db.Execute("DELETE FROM browse_tracks");InsertBrowseSuffix(db,state,0);
    }
    private static void InsertBrowseSuffix(WindowsSqlite db,LibraryData state,int start){
        using var s=db.Prepare("INSERT INTO browse_tracks(ordinal,path,path_key,title,artist,album,genre,duration,added,played,plays,track_no) VALUES(?,?,?,?,?,?,?,?,?,?,?,?)");
        using var metadata=db.Prepare("SELECT payload FROM metadata WHERE path_key=?");
        for(int i=start;i<state.Tracks.Count;i++){var p=state.Tracks[i];s.Number(1,i);s.Text(2,p);s.Text(3,Key(p));BindBrowseFields(s,4,p,ReadStoredMetadata(metadata,p));s.Run();}
    }
    private static void UpdateBrowse(WindowsSqlite db,LibraryData state,IEnumerable<string> dirty){
        using var s=db.Prepare("UPDATE browse_tracks SET title=?,artist=?,album=?,genre=?,duration=?,added=?,played=?,plays=?,track_no=? WHERE path_key=?");
        foreach(var p in dirty){BindBrowseFields(s,1,p,state.Metadata.GetValueOrDefault(p));s.Text(10,Key(p));s.Run();}
    }
    private void EnsureBrowse(LibraryData state){
        using var db=new WindowsSqlite(path);Validate(db);db.Execute("BEGIN IMMEDIATE");
        try{if(ReadRevision(db)!=revision)throw new IOException("Library changed while opening index.");BrowseSchema(db);if(!BrowseCurrent(db,revision)){RebuildBrowse(db,state);SetBrowseRevision(db,revision);}db.Execute("COMMIT");}catch{db.DisposeTransaction();throw;}
    }
    internal static string BrowseOrder(string sort,bool descending){
        string direction=descending?" DESC":" ASC";
        return sort switch{
            "Title"=>"title"+direction+",path_key",
            "Artist"=>"artist"+direction+",title,path_key",
            "Album"=>"album"+direction+",title,path_key",
            "Genre"=>"genre"+direction+",title,path_key",
            "Duration"=>"duration"+direction+",title,path_key",
            "Date added"=>"added"+direction+",title,path_key",
            "Last played"=>"played"+direction+",title,path_key",
            "Play count"=>"plays"+direction+",title,path_key",
            "File path"=>"path_key"+direction+",title,path_key",
            _=>"ordinal"};
    }
    private const string BrowseWhere=" WHERE (?1='' OR instr(title,?1)>0 OR instr(artist,?1)>0 OR instr(album,?1)>0 OR instr(genre,?1)>0 OR instr(path_key,?1)>0)";
    internal TrackPage BrowseTracks(string term,string sort,bool descending,int offset,int count,CancellationToken token,bool clamp=true,string? groupArtist=null,string? groupAlbum=null){
        if(offset<0||count<1||count>20000)throw new ArgumentOutOfRangeException(nameof(count));
        token.ThrowIfCancellationRequested();using var db=new WindowsSqlite(path);Validate(db);using var interrupt=db.InterruptOnCancellation(token);db.Execute("BEGIN");
        try{
            string actual=ReadRevision(db);if(actual!=revision||!BrowseCurrent(db,actual))throw new IOException("Track index is stale; reopen the library.");
            string where=term.Length==0&&groupArtist==null?"":BrowseWhere;
            if(groupArtist!=null)where+=" AND ("+GroupArtist+")=?4";
            if(groupAlbum!=null)where+=" AND ("+GroupAlbum+")=?5";
            string order=sort=="Default"&&groupArtist!=null?(groupAlbum!=null?"track_no,title,path_key":"title,path_key"):BrowseOrder(sort,descending);
            void Bind(WindowsSqlite.Statement s){if(where.Length>0)s.Text(1,Key(term));if(groupArtist!=null)s.Text(4,Key(groupArtist));if(groupAlbum!=null)s.Text(5,Key(groupAlbum));}
            int total;using(var s=db.Prepare("SELECT count(*) FROM browse_tracks"+where)){Bind(s);s.Step();total=checked((int)s.ReadNumber(0));}
            token.ThrowIfCancellationRequested();if(clamp&&offset>=total)offset=total==0?0:(total-1)/count*count;
            var paths=new List<string>(Math.Min(total,count));using(var s=db.Prepare("SELECT path FROM browse_tracks"+where+" ORDER BY "+order+" LIMIT ?2 OFFSET ?3")){Bind(s);s.Number(2,count);s.Number(3,offset);while(s.Step()){token.ThrowIfCancellationRequested();paths.Add(s.ReadText(0));}}
            token.ThrowIfCancellationRequested();db.Execute("COMMIT");return new(total,offset,paths);
        }catch{db.DisposeTransaction();token.ThrowIfCancellationRequested();throw;}
    }
    // Group normalized artist/album values without materializing all matching Track objects.
    // Match the legacy unknown-label behavior, including Unicode whitespace.
    internal const string GroupArtist="CASE WHEN trim(artist,char(9,10,11,12,13,32,133,160,5760,8192,8193,8194,8195,8196,8197,8198,8199,8200,8201,8202,8232,8233,8239,8287,12288))='' THEN 'UNKNOWN ARTIST' ELSE artist END";
    internal const string GroupAlbum="CASE WHEN trim(album,char(9,10,11,12,13,32,133,160,5760,8192,8193,8194,8195,8196,8197,8198,8199,8200,8201,8202,8232,8233,8239,8287,12288))='' THEN 'UNKNOWN ALBUM' ELSE album END";
    internal static string GroupQuery(bool albums,bool count,string artist="",string sort="Name") {
        string key=albums?GroupArtist+","+GroupAlbum:GroupArtist;
        string filter=albums&&artist.Length>0?" AND ("+GroupArtist+")=?4":"";
        string order=sort switch{"Name descending"=>"g.b DESC,g.a DESC,g.sample", "Most tracks"=>"g.n DESC,g.b,g.a,g.sample", "Fewest tracks"=>"g.n ASC,g.b,g.a,g.sample",_=>"g.b,g.a,g.sample"};
        string groups="SELECT MIN(ordinal) AS sample,COUNT(*) AS n,"+GroupArtist+" AS a,"+(albums?GroupAlbum:"''")+" AS b FROM browse_tracks"+BrowseWhere+filter+" GROUP BY "+key;
        return count?"SELECT COUNT(*) FROM ("+groups+")":"SELECT t.path,g.n FROM ("+groups+") AS g JOIN browse_tracks AS t ON t.ordinal=g.sample ORDER BY "+order+" LIMIT ?2 OFFSET ?3";
    }
    internal GroupPage BrowseGroups(bool albums,string term,int offset,int count,CancellationToken token,string artist="",string sort="Name"){
        if(offset<0||count<1||count>200)throw new ArgumentOutOfRangeException(nameof(count));
        token.ThrowIfCancellationRequested();using var db=new WindowsSqlite(path);Validate(db);using var interrupt=db.InterruptOnCancellation(token);db.Execute("BEGIN");
        try{
            string actual=ReadRevision(db);if(actual!=revision||!BrowseCurrent(db,actual))throw new IOException("Group index is stale; reopen the library.");
            int total;using(var s=db.Prepare(GroupQuery(albums,true,artist,sort))){s.Text(1,Key(term));if(albums&&artist.Length>0)s.Text(4,Key(artist));s.Step();total=checked((int)s.ReadNumber(0));}
            token.ThrowIfCancellationRequested();if(offset>=total)offset=total==0?0:(total-1)/count*count;
            var groups=new List<GroupSample>(Math.Min(total,count));using(var s=db.Prepare(GroupQuery(albums,false,artist,sort))){s.Text(1,Key(term));if(albums&&artist.Length>0)s.Text(4,Key(artist));s.Number(2,count);s.Number(3,offset);while(s.Step()){token.ThrowIfCancellationRequested();groups.Add(new(s.ReadText(0),checked((int)s.ReadNumber(1))));}}
            token.ThrowIfCancellationRequested();db.Execute("COMMIT");return new(total,offset,groups);
        }catch{db.DisposeTransaction();token.ThrowIfCancellationRequested();throw;}
    }
}
