$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { throw 'Install the .NET 8 SDK first.' }
$checks = @(
    'tests/DiscordPresenceTests/DiscordPresenceTests.csproj',
    'tests/DiscordWebhookTests/DiscordWebhookTests.csproj',
    'tests/PackageCoreTests/PackageCoreTests.csproj'
)
foreach ($project in $checks) {
    & dotnet run --project $project -c Release
    if ($LASTEXITCODE -ne 0) { throw "Test failed: $project" }
}
& dotnet restore ZMultiTool/ZMultiTool.csproj -r win-x64 -p:SelfContained=false --force
if ($LASTEXITCODE -ne 0) { throw 'Client restore failed.' }
& dotnet build ZMultiTool/ZMultiTool.csproj -c Release -r win-x64 --self-contained false --no-restore --nologo
if ($LASTEXITCODE -ne 0) { throw 'Client build failed.' }
Write-Host 'Discord and package runtime tests and client build passed. Complete docs/DISCORD_STABLE_610.md live smoke checks before release.' -ForegroundColor Green
