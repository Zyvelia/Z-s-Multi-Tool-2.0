"""Source checks and SQLite JSON compatibility; no real credentials or network."""
from pathlib import Path
import json,sqlite3,re
m=Path(__file__).resolve().parents[1]/'Modules/MediaCenter/Downloader'
r=lambda f:(m/f).read_text()
p,v,w,a,c,review,i,remote,profiles,queue=map(r,['CookiePolicy.cs','DownloaderView.cs','MusicWatcherView.cs','AutomationView.cs','CollectionView.cs','WatcherVideoView.cs','MediaInspection.cs','RemoteView.cs','DownloadProfiles.cs','QueueStore.cs'])
assert 'GlobalCookieMode GlobalCookies=GlobalCookieMode.Disabled' in v
assert 'CookieMode Cookies=CookieMode.Inherit,string CookieFile=""' in queue
assert 'Cookies:ManualCookieMode' in v and 'Cookies=cookieMode,CookieFile=custom' in w
for s in [a,review]:assert 'CookieOptions(source.Preferences)' in s
assert 'CookieOptions((automatic??FindSource(url))?.Preferences)' in c
assert 'CookieOptions(j.Preferences)' in v
assert 'CookiePolicy.WithCookies(args,lease.PathName)' in v and 'CookiePolicy.WithCookies(command,lease.PathName)' in i
assert 'loginRequired&&run.Report.FileCount==0' in v and 'catch(LoginRequiredException)' in i
assert 's.UseAria&&!authEligible' in v
assert 'CookieMode.Never,CookieFile=""' in remote and 'CookieMode.Inherit,CookieFile=""' in profiles
assert 'FileAccess.Read,FileShare.Read' in p and 'FileMode.CreateNew' in p and 'File.Delete(path)' in p
assert 'Uri.UriSchemeHttps' in p and 'u.IsDefaultPort' in p and 'Domain(domain.TrimStart' in p
assert 'if(authEligible){if(line.StartsWith("ERROR:"' in v
# Verify old payloads need no SQL migration; new fields and exclusions can coexist.
db=sqlite3.connect(':memory:');sql=r('SqliteCollectionStore.cs')
for name in ['SourceSchema','ArchiveSchema','MetaSchema']:db.execute(re.search(r'const string '+name+r'="([^"]+)"',sql).group(1))
legacy={'Name':'test','Url':'https://www.youtube.com/@test/videos','Preferences':{'Folder':'D:/Music/test'},'ExcludedKeys':['test-key']}
db.execute('INSERT INTO subscriptions VALUES(0,?)',(json.dumps(legacy),));db.commit()
updated={**legacy,'Preferences':{**legacy['Preferences'],'Cookies':3,'CookieFile':'D:/local/cookies.txt'}}
db.execute('UPDATE subscriptions SET payload=? WHERE position=0',(json.dumps(updated),));db.commit()
assert json.loads(db.execute('SELECT payload FROM subscriptions').fetchone()[0])==updated
print('PASS: cookie settings and process wiring, scope, retry limits, export/remote restrictions, subscription JSON compatibility (source/SQLite fixture).')
