"""Source wiring checks; executable tag round trips are in MediaDownloaderCoreTests."""
from pathlib import Path
import json,xml.etree.ElementTree as ET
m=Path(__file__).resolve().parents[1]/'Modules/MediaCenter/Downloader'
r=lambda n:(m/n).read_text()
i,v,d,q,miss,lib,w=map(r,['MusicIdentity.cs','MusicIdentityView.cs','DownloaderView.cs','QueueStore.cs','MissingMediaView.cs','LibraryCatalog.cs','MusicWatcherView.cs'])
assert json.loads(r('manifest.json'))['version']=='3.1.1'
assert json.loads(r('manifest.json'))['dependencies']==['TagLibSharp.dll']
assert ET.fromstring(r('ZMediaDownloader.csproj')).find('.//PackageReference').attrib=={'Include':'TagLibSharp','Version':'2.3.0'}
assert 'ZMT_YOUTUBE_ID' in i and 'UserTextInformationFrame.Get' in i and 'SetDashBox' in i and 'SetField' in i
assert 'File.Copy(file,temp,false)' in i and 'ReadId(temp)!=id' in i and 'File.Replace(temp,file,null)' in i and 'File.Move(file,target,false)' in i
assert 'media.Tag.Title=' not in i and 'media.Save()' in i
assert 'await CleanDownloadedMusic(j,run.Report)' in d and d.index('await CleanDownloadedMusic(j,run.Report)')<d.index('var verifiedPath=run.Report.ArchiveReports()')
assert 'report.RelocateFiles(moved)' in v and 'archived[i]=(item.Url,path)' in q and 'job.LastFile=relocated' in v
assert 'musicIdentityIndex.Find(searchDir,key)' in miss and 'uncertain?RecordedMediaState.Unknown:recorded' in miss
assert 'snapshot.Complete?RecordedMediaState.Missing:RecordedMediaState.Unknown' in i and 'MaxEntries=10000' in i
assert 'MusicIdentity.ReadId(path)' in lib and 'Clean music filenames' in w and 'ModuleDesign.Confirm' in v
assert 'catalog.Archive.Remove' not in miss and 'SaveQueue()' in v
print('PASS: identity tag, collision-safe rename, relocated reports, directory lookup, inventory recognition and opt-in cleanup wiring (source).')
