$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw 'Install the .NET 8 SDK first.' }
$failed = [System.Collections.Generic.List[string]]::new()
function Invoke-Check([string]$Name, [string[]]$Arguments) {
    Write-Host "`n=== $Name ===" -ForegroundColor Cyan
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) { $failed.Add($Name); Write-Host "FAIL ($LASTEXITCODE): $Name" -ForegroundColor Red }
    else { Write-Host "PASS: $Name" -ForegroundColor Green }
}
Invoke-Check 'Client restore (win-x64)' @('restore','ZMultiTool/ZMultiTool.csproj','-r','win-x64','-p:SelfContained=false','--force')
if ($failed.Count -eq 0) { Invoke-Check 'Client build' @('build','ZMultiTool/ZMultiTool.csproj','-c','Release','-r','win-x64','--self-contained','false','--no-restore','--nologo') }
$projects = @(Get-ChildItem -LiteralPath 'Modules' -Filter '*.csproj' -Recurse | Sort-Object FullName)
$projects += @(Get-ChildItem -LiteralPath 'PublisherStudio' -Filter '*.csproj' -Recurse)
$projects += @(Get-ChildItem -LiteralPath 'BuildTools' -Filter '*.csproj' -Recurse)
$projects += @(Get-ChildItem -LiteralPath 'examples' -Filter '*.csproj' -Recurse)
foreach ($project in $projects) { Invoke-Check $project.BaseName @('build',$project.FullName,'-c','Release','--nologo') }
foreach ($project in (Get-ChildItem -LiteralPath 'tests' -Filter '*.csproj' -Recurse | Sort-Object FullName)) {
    Invoke-Check $project.BaseName @('run','--project',$project.FullName,'-c','Release')
}
if ($failed.Count -gt 0) { Write-Host ('Failed: '+($failed -join ', ')) -ForegroundColor Red; exit 1 }
Write-Host 'Builds and core test executables passed. Run the manual Windows smoke tests separately.' -ForegroundColor Green
exit 0
