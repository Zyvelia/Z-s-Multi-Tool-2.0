param([string]$Module='all')
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
Add-Type -AssemblyName System.IO.Compression
Add-Type -AssemblyName System.IO.Compression.FileSystem
$specs=@(
 @{id='media-player';folder='MediaCenter';project='ZMediaCenter';type='ZMediaCenter.MediaModule';deps=@('TagLibSharp.dll')},
 @{id='secure-vault';folder='SecureVault';project='ZSecureVault';type='ZSecureVault.VaultModule';deps=@()},
 @{id='quick-send';folder='QuickSend';project='ZQuickSend';type='ZQuickSend.QuickSendModule';deps=@('QRCoder.dll')},
 @{id='remote-hub';folder='RemoteHub';project='ZRemoteHub';type='ZRemoteHub.RemoteHubModule';deps=@('QRCoder.dll')},
 @{id='ai-chat';folder='AiChat';project='ZAiChat';type='ZAiChat.AiChatModule';deps=@()},
 @{id='emulator';folder='Emulator';project='ZEmulator';type='ZEmulator.EmulatorModule';deps=@()},
 @{id='system-monitor';folder='SystemMonitor';project='ZSystemMonitor';type='ZSystemMonitor.SystemMonitorModule';deps=@()},
 @{id='gaming-hub';folder='GamingHub';project='ZGamingHub';type='ZGamingHub.GamingHubModule';deps=@()},
 @{id='notes';folder='Notes';project='ZNotes';type='ZNotes.NotesModule';deps=@()},
 @{id='game-server-manager';folder='GameServerManager';project='ZGameServer';type='ZGameServer.ServerModule';deps=@()}
)
# Additional native projects are opt-in source manifests with one .csproj and optional dependencies array.
foreach($folder in Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'Modules') -Directory){
 $manifestPath=Join-Path $folder.FullName 'manifest.json';if(!(Test-Path -LiteralPath $manifestPath)){continue}
 $m=Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
 if(@($specs | Where-Object {$_.id -eq $m.id}).Count -gt 0){continue}
 # The unified converter replaces Image Studio for new default builds. Explicit legacy builds remain supported.
 if($m.id -eq 'image-studio' -and $Module -ne 'image-studio'){continue}
 if($m.id -eq 'process-commander' -and $Module -ne 'process-commander'){continue}
 if($m.id -eq 'media-downloader' -and $Module -ne 'media-downloader'){continue}
 if($m.runtime -ne 'dotnet-wpf' -or $m.sdk -ne 1){continue}
 if($m.id -cnotmatch '^[a-z0-9][a-z0-9-]{0,63}$' -or $m.id -match '^(con|prn|aux|nul|com[0-9]|lpt[0-9]|all)$'){throw "Invalid module ID: $($m.id)"}
 if($m.entry -notmatch '^[A-Za-z0-9_][A-Za-z0-9_.-]{0,119}\.dll$' -or $m.type -cnotmatch '^[A-Za-z_][A-Za-z0-9_.]{0,239}$'){throw "Invalid entry/type: $($m.id)"}
 $projects=@(Get-ChildItem -LiteralPath $folder.FullName -File -Filter '*.csproj');if($projects.Count -ne 1){throw "Expected one project in $folder"}
 $deps=@();if($null -ne $m.dependencies){$deps=@($m.dependencies)}
 $files=@($m.entry)+$deps
 if($files.Count -gt 11 -or @($files | Select-Object -Unique).Count -ne $files.Count){throw "Invalid dependency inventory: $($m.id)"}
 foreach($f in $files){if($f -notmatch '^[A-Za-z0-9_][A-Za-z0-9_.-]{0,119}\.dll$' -or $f.Contains('..') -or $f -match '^(con|prn|aux|nul|com[0-9]|lpt[0-9])\.' -or $f -in @('ZModuleSdk.dll','ZMultiTool.dll')){throw "Invalid DLL name: $f"}}
 $specs+=@{id=$m.id;folder=$folder.Name;project=$projects[0].BaseName;entry=$m.entry;type=$m.type;deps=$deps}
}
# Legacy gaming packages remain explicitly buildable, but are not default outputs.
if($Module -eq 'all'){$specs=@($specs | Where-Object {$_.id -notin @('emulator','game-server-manager')})}
if($Module -ne 'all' -and @($specs | Where-Object {$_.id -eq $Module}).Count -ne 1){throw "Unknown module: $Module"}
$out=Join-Path $PSScriptRoot 'Packages'; New-Item -ItemType Directory -Force -Path $out | Out-Null
$succeeded=[System.Collections.Generic.List[string]]::new()
$failed=[System.Collections.Generic.List[string]]::new()
foreach($s in $specs){
 if($Module -ne 'all' -and $Module -ne $s.id){continue}
 try{
 $dir=Join-Path $PSScriptRoot ('Modules\'+$s.folder)
 $project=Join-Path $dir ($s.project+'.csproj')
 Write-Host "Building $($s.id)..."
 & dotnet build $project -c Release --nologo --verbosity minimal
 $buildExit=$LASTEXITCODE
 if($buildExit -ne 0){throw "Build failed for $($s.id) (dotnet exit $buildExit). See compiler output above; no new package was created for this module."}
 $bin=Join-Path $dir 'bin\Release\net8.0-windows'
 # ProtectedData is a NuGet runtime dependency. Some SDK/NuGet combinations
 # resolve its compile asset without copying the runtime DLL to the module output.
 # The package manifest explicitly requires this DLL, so stage the Windows runtime
 # asset from the restored NuGet cache before validating/packaging dependencies.
 if($s.id -eq 'ssh-manager' -and !(Test-Path -LiteralPath (Join-Path $bin 'System.Security.Cryptography.ProtectedData.dll'))){
  $nugetRoot=Join-Path $env:USERPROFILE '.nuget\packages\system.security.cryptography.protecteddata'
  if(Test-Path -LiteralPath $nugetRoot -PathType Container){
   $candidates=@(Get-ChildItem -LiteralPath $nugetRoot -Recurse -File -Filter 'System.Security.Cryptography.ProtectedData.dll' | Where-Object {$_.FullName -notmatch '[\\/]ref[\\/]'} | Sort-Object @{Expression={if($_.FullName -match '[\\/]runtimes[\\/]win[\\/]lib[\\/]net8\.0[\\/]'){0}elseif($_.FullName -match '[\\/]lib[\\/]net8\.0[\\/]'){1}else{2}}},FullName)
   if($candidates.Count -gt 0){Copy-Item -LiteralPath $candidates[0].FullName -Destination (Join-Path $bin 'System.Security.Cryptography.ProtectedData.dll') -Force}
  }
 }
 $m=Get-Content -LiteralPath (Join-Path $dir 'manifest.json') -Raw | ConvertFrom-Json
 $entryName=$s.project+'.dll';if($s.ContainsKey('entry')){$entryName=$s.entry};$files=@($entryName)+@($s.deps)
 if($s.id -eq 'media-player' -and [version]$m.version -ge [version]'1.4.0'){$files+=@('NAudio.Core.dll','NAudio.Wasapi.dll')}
 if($s.id -eq 'media-player' -and [version]$m.version -ge [version]'2.5.0'){$files+=@('ZAudio.Core.dll','ZAudio.Windows.dll','NAudio.dll','NAudio.WinMM.dll','NAudio.Asio.dll','NAudio.Midi.dll')}
 # Fail before hashing or replacing a package when a required output is missing.
 foreach($f in $files){
  $required=Join-Path $bin $f
  if(!(Test-Path -LiteralPath $required -PathType Leaf) -or (Get-Item -LiteralPath $required).Length -le 0){
   $found=if(Test-Path -LiteralPath $bin -PathType Container){(Get-ChildItem -LiteralPath $bin -File -Filter '*.dll' | Select-Object -ExpandProperty Name) -join ', '}else{'(output directory missing)'}
   if(!$found){$found='(none)'}
   throw "Packaging failed for $($s.id): required DLL '$f' is missing or empty in '$bin'. Available DLLs: $found. No new package was created. Check the project's dependency output and rebuild."
  }
 }
 $hashes=[ordered]@{};foreach($f in $files){$hashes[$f]=(Get-FileHash -LiteralPath (Join-Path $bin $f) -Algorithm SHA256).Hash.ToLowerInvariant()}
 $manifest=[ordered]@{id=$m.id;name=$m.name;category=$m.category;desc=$m.desc;version=$m.version;sdk=1;runtime='dotnet-wpf';entry=$m.entry;type=$s.type;package_format='zmod-dotnet-1';files=$hashes}
 if($null -ne $m.min_host){$manifest['min_host']=$m.min_host}
 if($null -ne $m.required_capabilities){$manifest['required_capabilities']=@($m.required_capabilities)}
 if($m.id -cne $s.id -or $m.entry -cne $entryName -or ($null -ne $m.type -and $m.type -cne $s.type) -or $m.version -notmatch '^\d+\.\d+\.\d+(\.\d+)?$'){throw 'Manifest does not match build specification.'}
 $target=Join-Path $out ($m.id+'-'+$m.version+'.zmod');$tmp=$target+'.'+[Guid]::NewGuid().ToString('N')+'.tmp'
 try{
  $archive=[IO.Compression.ZipFile]::Open($tmp,[IO.Compression.ZipArchiveMode]::Create)
  try{
   $entry=$archive.CreateEntry('manifest.json');$entry.LastWriteTime=[DateTimeOffset]::new(2000,1,1,0,0,0,[TimeSpan]::Zero);$writer=[IO.StreamWriter]::new($entry.Open(),[Text.UTF8Encoding]::new($false))
   try{$writer.Write(($manifest | ConvertTo-Json -Depth 5))}finally{$writer.Dispose()}
   foreach($f in $files){
    # In Create mode entry metadata must be assigned BEFORE opening its write stream.
    $payloadEntry=$archive.CreateEntry(('payload/'+$f),[IO.Compression.CompressionLevel]::Optimal)
    $payloadEntry.LastWriteTime=[DateTimeOffset]::new(2000,1,1,0,0,0,[TimeSpan]::Zero)
    $source=[IO.File]::OpenRead((Join-Path $bin $f))
    try{
     $destination=$payloadEntry.Open()
     try{$source.CopyTo($destination)}finally{$destination.Dispose()}
    }finally{$source.Dispose()}
   }
  }finally{$archive.Dispose()}
  Move-Item -LiteralPath $tmp -Destination $target -Force
  Write-Host "Created $target"
  Write-Host ('Archive SHA-256: '+(Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash)
 }finally{if(Test-Path -LiteralPath $tmp){Remove-Item -LiteralPath $tmp -Force}}
  $succeeded.Add($s.id)
 }catch{
  $failed.Add($s.id)
  Write-Host ("FAILED " + $s.id + ": " + $_.Exception.Message) -ForegroundColor Red
  Write-Host "Any previously generated package for this module is not a new successful build."
  if($Module -ne 'all'){throw}
 }
}
Write-Host "`n=== Module build summary ==="
Write-Host ("Succeeded ($($succeeded.Count)): " + ($succeeded -join ', '))
Write-Host ("Failed ($($failed.Count)): " + ($failed -join ', '))
if($failed.Count -gt 0){throw "One or more modules failed: $($failed -join ', '). See individual errors above."}
