param([switch]$QuickRelease)
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
function Invoke-Checked([string]$Program, [string[]]$Arguments) {
    & $Program @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Program failed (exit $LASTEXITCODE)." }
}
function Require-Sdk {
    if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw 'Install the .NET 8 SDK first.' }
}
function Start-LocalRelease {
    Require-Sdk
    $project = Join-Path $PSScriptRoot 'ZMultiTool/ZMultiTool.csproj'
    $dest = Join-Path $PSScriptRoot 'branded'
    $exe = Join-Path $dest 'ZMultiTool.exe'
    if (!(Test-Path -LiteralPath $project -PathType Leaf)) { throw "Project missing. Extract the complete source ZIP first. Expected $project" }
    Write-Host 'Building ZMT Release for Windows x64...' -ForegroundColor Magenta
    Invoke-Checked 'dotnet' @('publish',$project,'-c','Release','-r','win-x64','--self-contained','false','-p:EnableWindowsTargeting=true','-o',$dest)
    if (!(Test-Path -LiteralPath $exe -PathType Leaf)) { throw "Build missing $exe" }
    Start-Process -FilePath $exe -WorkingDirectory $dest
}
if ($QuickRelease) { Start-LocalRelease; exit 0 }
function Run-Client([bool]$SafeMode) {
    Require-Sdk
    $project = Join-Path $PSScriptRoot 'ZMultiTool/ZMultiTool.csproj'
    # Restore and build must use the same runtime and deployment mode.
    Write-Host 'Restoring Windows x64 client dependencies...'
    Invoke-Checked 'dotnet' @('restore',$project,'-r','win-x64','-p:SelfContained=false','--force')
    Invoke-Checked 'dotnet' @('build',$project,'-c','Debug','-r','win-x64','--self-contained','false','--no-restore')
    $exe = Join-Path $PSScriptRoot 'ZMultiTool/bin/Debug/net8.0-windows/win-x64/ZMultiTool.exe'
    if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) { throw "Client build did not produce the expected executable: $exe" }
    $params = @{ FilePath=$exe; Wait=$true; PassThru=$true }
    if ($SafeMode) { $params.ArgumentList = '--safe-mode' }
    $process = Start-Process @params
    if ($process.ExitCode -ne 0) { throw "Client exited with code $($process.ExitCode). See recovery logs." }
}
function New-OfficialPublisherResource([string]$OutputPath) {
    $publisherDir = Join-Path $env:LOCALAPPDATA 'ZPublisherStudio'
    $publicKey = Join-Path $publisherDir 'Keys/publisher-public.pem'
    $publisherId = 'zyvelia'
    $preferences = Join-Path $publisherDir 'preferences.json'
    if (Test-Path -LiteralPath $preferences -PathType Leaf) {
        if ((Get-Item -LiteralPath $preferences).Length -gt 65536) { throw 'Publisher preferences too large.' }
        $settings = Get-Content -LiteralPath $preferences -Raw | ConvertFrom-Json
        if ($settings.Publisher) { $publisherId = [string]$settings.Publisher }
        if ($settings.PublicKey) { $publicKey = [string]$settings.PublicKey }
    }
    if ($publisherId -cnotmatch '^[a-z0-9][a-z0-9._-]{0,63}$') { throw 'Invalid saved Publisher ID. Correct it in Publisher Studio and save preferences.' }
    if (-not [IO.Path]::IsPathRooted($publicKey) -or -not (Test-Path -LiteralPath $publicKey -PathType Leaf)) {
        throw "Public PEM not found: $publicKey. Set your PUBLIC key path and publisher ID in Publisher Studio, then save preferences. Never use the private key."
    }
    Write-Host "Official publisher: $publisherId | Public PEM: $publicKey"
    Invoke-Checked 'dotnet' @('run','--project','BuildTools/OfficialPublisherKey/OfficialPublisherKey.csproj','-c','Release','--',$publicKey,$publisherId,$OutputPath)
    if (-not (Test-Path -LiteralPath $OutputPath -PathType Leaf)) { throw 'Official key resource was not generated.' }
}
function Publish-Client {
    Require-Sdk
    $dest = Join-Path $PSScriptRoot 'Publish'
    # Use a fresh staging directory; replace only the generated output directory on success.
    $stage = Join-Path $PSScriptRoot ('Publish.staging.'+[Guid]::NewGuid().ToString('N'))
    $keyStage = Join-Path ([IO.Path]::GetTempPath()) ('zmt-official-'+[Guid]::NewGuid().ToString('N'))
    New-Item -ItemType Directory -Path $keyStage | Out-Null
    $officialResource = Join-Path $keyStage 'official-publisher.json'
    try {
        New-OfficialPublisherResource $officialResource
        # Clean RID-specific intermediates to prevent reuse of an older embedded key.
        Invoke-Checked 'dotnet' @('restore','ZMultiTool/ZMultiTool.csproj','-r','win-x64','-p:SelfContained=true','--force')
        Invoke-Checked 'dotnet' @('clean','ZMultiTool/ZMultiTool.csproj','-c','Release','-r','win-x64','-p:SelfContained=true')
        Invoke-Checked 'dotnet' @('publish','ZMultiTool/ZMultiTool.csproj','-c','Release','-r','win-x64','--self-contained','true','--no-restore','-o',$stage,"-p:OfficialPublisherResource=$officialResource")
        foreach ($name in @('ZMultiTool.exe','ZMultiTool.dll','ZMultiTool.deps.json','ZMultiTool.runtimeconfig.json','ZModuleSdk.dll')) {
            $file=Join-Path $stage $name
            if (-not (Test-Path -LiteralPath $file -PathType Leaf) -or (Get-Item -LiteralPath $file).Length -le 0) { throw "Incomplete publish: $name" }
        }
        # LibVLC is part of the host, not the signed module's flat DLL inventory.
        foreach ($name in @('LibVLCSharp.dll','libvlc/win-x64/libvlc.dll','libvlc/win-x64/libvlccore.dll','libvlc/win-x64/plugins/codec/libavcodec_plugin.dll','ThirdParty/LibVLC-Notices.txt','ThirdParty/LGPL-2.1.txt')) {
            $file=Join-Path $stage $name
            if (!(Test-Path -LiteralPath $file -PathType Leaf) -or (Get-Item -LiteralPath $file).Length -le 0) { throw "Incomplete multimedia runtime: $name" }
        }
        $plugins=Join-Path $stage 'libvlc/win-x64/plugins'
        if (!(Test-Path -LiteralPath $plugins -PathType Container) -or @(Get-ChildItem -LiteralPath $plugins -Recurse -File -Filter '*.dll').Count -lt 20) { throw 'Incomplete LibVLC codec plugin directory.' }
        Invoke-Checked 'dotnet' @('run','--project','BuildTools/OfficialPublisherKey/OfficialPublisherKey.csproj','-c','Release','--','--verify',(Join-Path $stage 'ZMultiTool.dll'),$officialResource)
        # Keep the previous generated build. Unique folders avoid deleting an older recovery copy.
        $backup = $null
        if (Test-Path -LiteralPath $dest) {
            if (-not (Test-Path -LiteralPath $dest -PathType Container) -or ((Get-Item -LiteralPath $dest -Force).Attributes -band [IO.FileAttributes]::ReparsePoint)) { throw 'Publish output is not a regular directory; refusing to replace it.' }
            $backup=Join-Path $PSScriptRoot ('Publish.previous.'+[Guid]::NewGuid().ToString('N'))
            Move-Item -LiteralPath $dest -Destination $backup
        }
        try { Move-Item -LiteralPath $stage -Destination $dest }
        catch {
            if ($backup -and -not (Test-Path -LiteralPath $dest)) { Move-Item -LiteralPath $backup -Destination $dest }
            throw
        }
        if ($backup) { Write-Host "Previous generated client retained: $backup" }
        Write-Host 'Client ready: Publish/ZMultiTool.exe. Keep the entire output folder together.'
    } finally { if (Test-Path -LiteralPath $stage) { Remove-Item -LiteralPath $stage -Recurse -Force }; if (Test-Path -LiteralPath $keyStage) { Remove-Item -LiteralPath $keyStage -Recurse -Force } }
}
function Build-Installer {
    $compiler = Get-Command ISCC.exe -ErrorAction SilentlyContinue | Select-Object -First 1
    $iscc = if ($compiler) { $compiler.Source } else { $null }
    if (-not $iscc) {
        foreach ($dir in @(${env:ProgramFiles(x86)},$env:ProgramFiles,(Join-Path $env:LOCALAPPDATA 'Programs'))) {
            if (-not $dir) { continue }
            $candidate = Join-Path $dir 'Inno Setup 6/ISCC.exe'
            if (Test-Path -LiteralPath $candidate -PathType Leaf) { $iscc=$candidate; break }
        }
    }
    if (-not $iscc) { throw 'Inno Setup 6 not found.' }
    $installerDir = Join-Path $PSScriptRoot 'Installer'
    $iss = Join-Path $installerDir 'ZMultiTool.iss'
    $icon = Join-Path $PSScriptRoot 'ZMultiTool\Assets\ZMultiTool.ico'
    foreach ($art in @('wizard-brand.bmp','wizard-small.bmp')) { if (-not (Test-Path -LiteralPath (Join-Path $installerDir $art) -PathType Leaf)) { throw "Missing installer artwork: $art" } }
    foreach ($file in @($iss,$icon)) {
        if (-not (Test-Path -LiteralPath $file -PathType Leaf)) { throw "Installer input missing: $file. Extract the complete source ZIP to a short local path such as C:\ZMT." }
    }
    if ($PSScriptRoot.Length -gt 100) {
        Write-Warning 'Long project path. If publishing or Inno Setup fails, extract to a short local path such as C:\ZMT and retry.'
    }
    Publish-Client
    $publish = Join-Path $PSScriptRoot 'Publish'
    $exe = Join-Path $publish 'ZMultiTool.exe'
    if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) { throw "Installer input missing: $exe. Publish the client first." }
    $tooLong = Get-ChildItem -LiteralPath $publish -Recurse -Force -ErrorAction Stop | Where-Object { $_.FullName.Length -ge 260 -or ($_.PSIsContainer -and $_.FullName.Length -ge 248) } | Select-Object -First 1
    if ($tooLong) { throw "Publish path exceeds the legacy Windows path budget: $($tooLong.FullName). Extract to a shorter root, such as C:\ZMT, and publish again." }
    $dist = Join-Path $PSScriptRoot 'Dist'
    New-Item -ItemType Directory -Force -Path $dist | Out-Null
    Write-Host "Installer script: $iss"
    Write-Host "Published files: $publish"
    Write-Host "Installer output: $dist"
    Push-Location -LiteralPath $installerDir
    try {
        # Keep the script argument short; the ISS paths are relative to its own directory.
        Invoke-Checked $iscc @('ZMultiTool.iss')
    } catch {
        throw "Installer compilation failed: $($_.Exception.Message) Script: $iss. Check the compiler output above. If a path is missing, use a short local project path and verify Publish and Dist."
    } finally { Pop-Location }
    Write-Host 'Installer ready in Dist. No module binaries or Publisher Studio bundled.'
}
function Build-Packages {
    Require-Sdk
    $id = (Read-Host 'Module ID, or all (default)').Trim()
    if (-not $id) { $id = 'all' }
    if ($id -cnotmatch '^[a-z0-9][a-z0-9-]{0,63}$') { throw 'Invalid module ID.' }
    Invoke-Checked 'powershell.exe' @('-NoProfile','-ExecutionPolicy','Bypass','-File',(Join-Path $PSScriptRoot 'Build_ZMods.ps1'),$id)
    Write-Host 'Packages ready in Packages. Install or remove modules inside ZMT > Manage ZMods.'
}
function Open-Logs {
    $root=Join-Path $env:LOCALAPPDATA 'ZMultiTool'
    $legacy=Join-Path $env:LOCALAPPDATA 'ZsMultiTool.CSharp.Preview'
    if (!(Test-Path -LiteralPath $root)) { $root=$legacy }
    $dir=Join-Path $root 'logs'
    if (!(Test-Path -LiteralPath $dir)) { Write-Host 'No crash logs yet. Launch ZMT first.'; return }
    Start-Process explorer.exe -ArgumentList ('"'+$dir+'"')
}
while ($true) {
    Write-Host "`n=== ZMT | C# development launcher ===" -ForegroundColor Cyan
    Write-Host '1  Build and open ZMT (Debug)'
    Write-Host '2  Build native .zmod packages'
    Write-Host '3  Publish client EXE (self-contained)'
    Write-Host '4  Build public client installer'
    Write-Host '5  Open Publisher Studio'
    Write-Host '6  Publish Publisher Studio EXE'
    Write-Host '7  Verify Windows builds and core tests'
    Write-Host '8  Open ZMT in safe mode'
    Write-Host '9  Open crash logs'
    Write-Host '10 Publish Release and open ZMT (branded)' -ForegroundColor Magenta
    Write-Host '0  Exit'
    $choice = Read-Host 'Select an action (Enter = open ZMT)'
    if ($choice -eq '') { $choice='1' }
    if ($choice -eq '0') { break }
    try {
        switch ($choice) {
            '1' { Run-Client $false }
            '2' { Build-Packages }
            '3' { Publish-Client }
            '4' { Build-Installer }
            '5' { Require-Sdk; Invoke-Checked 'dotnet' @('run','--project','PublisherStudio/PublisherStudio.csproj','-c','Release') }
            '6' { Require-Sdk; Invoke-Checked 'dotnet' @('publish','PublisherStudio/PublisherStudio.csproj','-c','Release','-r','win-x64','--self-contained','true','-o','PublisherBuild'); Write-Host 'PublisherBuild/ZPublisherStudio.exe is ready.' }
            '7' { Require-Sdk; Invoke-Checked 'powershell.exe' @('-NoProfile','-ExecutionPolicy','Bypass','-File',(Join-Path $PSScriptRoot 'Verify_Windows.ps1')) }
            '8' { Run-Client $true }
            '9' { Open-Logs }
            '10' { Start-LocalRelease }
            default { Write-Host 'Choose a number from 0 to 10.' }
        }
    } catch { Write-Host $_.Exception.Message -ForegroundColor Red }
}
