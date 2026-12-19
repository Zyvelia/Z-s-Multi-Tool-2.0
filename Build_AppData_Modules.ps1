$ErrorActionPreference = 'Stop'
$ids = @('ai-chat','application-manager','gaming-hub','media-player','notes','system-monitor','quick-send','secure-vault','media-converter-studio')
$failed = @()
foreach ($id in $ids) {
    try { & (Join-Path $PSScriptRoot 'Build_ZMods.ps1') -Module $id }
    catch { $failed += $id; Write-Warning ("Build failed for " + $id + ": " + $_.Exception.Message) }
}
if ($failed.Count -gt 0) { throw ("Failed AppData module builds: " + ($failed -join ', ')) }
Write-Host 'All current AppData migration packages built. Sign and update them in Publisher Studio / Manage ZMods. No installed data has been changed.'
