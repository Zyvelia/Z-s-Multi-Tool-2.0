from pathlib import Path
import json
root=Path(__file__).resolve().parents[1]
cache=(root/'Modules/GamingHub/Emulator/ArtworkCache.cs').read_text()
proj=(root/'Modules/GamingHub/ZGamingHub.csproj').read_text()
manifest=json.loads((root/'Modules/GamingHub/manifest.json').read_text())
assert 'MaxRedirects=5' in cache
assert 'GetResponseAsync(uri,token)' in cache
assert 'current.Scheme!=Uri.UriSchemeHttps' in cache
assert 'string.IsNullOrEmpty(current.UserInfo)' in cache
assert 'response.Dispose()' in cache
assert 'AllowAutoRedirect=false' in cache
assert '<Version>2.3.5</Version>' in proj
assert manifest['version']=='2.3.5'
print('Gaming Hub 2.3.5 redirect-hardening checks passed')
