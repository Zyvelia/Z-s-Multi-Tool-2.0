"""Regression for the missing workspace argument in the watcher review handler."""
from pathlib import Path
import re
m=Path(__file__).resolve().parents[1]/'Modules/MediaCenter/Downloader'
review=(m/'WatcherVideoView.cs').read_text()
watch=(m/'MusicWatcherView.cs').read_text()
assert 'private async Task ReviewMusicWatcher(TabControl tabs)' in review
assert watch.count('ReviewMusicWatcher(tabs)')==2
assert re.search(r'BuildMusicPages\(TabControl tabs\)',watch)
assert not any('ReviewMusicWatcher()' in p.read_text() for p in m.glob('*.cs'))
assert 'tabs.SelectedItem=tabs.Items.OfType<TabItem>().First(t=>Equals(t.Header,"Download queue"))' in review
assert review.index('finally{cts.Cancel();') < review.index('tabs.SelectedItem=') < review.index('await RunQueue(onlyJobs:')
assert '("Manual downloader",new[]{"Download queue"})' in (m/'WorkspaceView.cs').read_text()
print('PASS: watcher review receives workspace control from both entry points; cleanup and scoped queue start preserved (source).')
