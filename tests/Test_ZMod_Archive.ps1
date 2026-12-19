# Windows PowerShell 5.1 regression test for the actual archive builder, using synthetic DLL bytes.
# No actual compilation, installation, signing or publication occurs.
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$temp=Join-Path ([IO.Path]::GetTempPath()) ('zmt-archive-test-'+[Guid]::NewGuid().ToString('N'))
function Assert-Check([bool]$condition,[string]$message){if(!$condition){throw $message}}
# The builder invokes dotnet; substitute a successful build in this script's scope only.
function dotnet { $global:LASTEXITCODE=0 }
Push-Location
try{
 $module=Join-Path $temp 'Modules\MediaCenter'
 $bin=Join-Path $module 'bin\Release\net8.0-windows'
 New-Item -ItemType Directory -Force -Path $bin | Out-Null
 Copy-Item -LiteralPath (Join-Path $root 'Build_ZMods.ps1') -Destination $temp
 Copy-Item -LiteralPath (Join-Path $root 'Modules\MediaCenter\manifest.json') -Destination $module
 $manifest=Get-Content -LiteralPath (Join-Path $module 'manifest.json') -Raw | ConvertFrom-Json
 $files=@('ZMediaCenter.dll','TagLibSharp.dll')
 foreach($file in $files){[IO.File]::WriteAllBytes((Join-Path $bin $file),[Text.Encoding]::UTF8.GetBytes('Synthetic archive test: '+$file))}
 $builder=Join-Path $temp 'Build_ZMods.ps1'
 & $builder -Module media-player
 $package=Join-Path $temp ('Packages\media-player-'+$manifest.version+'.zmod')
 $hash1=(Get-FileHash -LiteralPath $package -Algorithm SHA256).Hash
 $zip=[IO.Compression.ZipFile]::OpenRead($package)
 try{
  Assert-Check ($zip.Entries.Count -eq 3) 'Expected manifest and two payloads.'
  foreach($entry in $zip.Entries){Assert-Check ($entry.LastWriteTime.DateTime -eq [datetime]::new(2000,1,1)) ('Incorrect ZIP timestamp: '+$entry.FullName)}
  $reader=[IO.StreamReader]::new($zip.GetEntry('manifest.json').Open())
  try{$packed=$reader.ReadToEnd() | ConvertFrom-Json}finally{$reader.Dispose()}
  foreach($file in $files){
   $entry=$zip.GetEntry('payload/'+$file)
   Assert-Check ($null -ne $entry) ('Missing payload: '+$file)
   $stream=$entry.Open();$sha=[Security.Cryptography.SHA256]::Create()
   try{$digest=[BitConverter]::ToString($sha.ComputeHash($stream)).Replace('-','').ToLowerInvariant()}finally{$sha.Dispose();$stream.Dispose()}
   Assert-Check ($digest -eq $packed.files.PSObject.Properties[$file].Value) ('Payload digest differs from manifest: '+$file)
   Assert-Check ($digest -eq (Get-FileHash -LiteralPath (Join-Path $bin $file) -Algorithm SHA256).Hash.ToLowerInvariant()) ('Payload digest differs from input: '+$file)
  }
 }finally{$zip.Dispose()}
 foreach($file in $files){[IO.File]::SetLastWriteTimeUtc((Join-Path $bin $file),[datetime]::UtcNow.AddDays(-3))}
 & $builder -Module media-player
 $hash2=(Get-FileHash -LiteralPath $package -Algorithm SHA256).Hash
 Assert-Check ($hash1 -eq $hash2) 'Identical input bytes should produce an identical archive on this runtime.'
 Write-Host 'PASS: archive creation, payload hashes, fixed timestamps and repeated-build consistency.'
}finally{
 Pop-Location
 if(Test-Path -LiteralPath $temp){Remove-Item -LiteralPath $temp -Recurse -Force}
}
