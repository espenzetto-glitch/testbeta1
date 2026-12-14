# RIFTWORLD_GAME3D_FULL_PLAYER_AI_BOTS_OWNER_VIEW_V1
[CmdletBinding()]
param(
    [string]$RepoRoot = 'E:\mmorpggo\testbeta1',
    [string]$PlotId = 'plot-001',
    [string]$ServerUri = 'https://maincloud.spacetimedb.com',
    [string]$Database = 'my-spacetime-app-xch90'
)

$ErrorActionPreference = 'Stop'
$Game3D = Join-Path $RepoRoot 'Ny mappe (49)\samples\Game3D'
if (-not (Test-Path -LiteralPath (Join-Path $Game3D 'Game3D.csproj') -PathType Leaf)) {
    throw "Game3D project not found: $Game3D"
}
if ([string]::IsNullOrWhiteSpace($PlotId)) { throw 'PlotId cannot be empty.' }
$dotnet = Get-Command dotnet -ErrorAction Stop
$names = @(
    'RIFTWORLD_PROFILE', 'RIFTWORLD_AI_BOT', 'RIFTWORLD_AI_PLOT_ID',
    'RIFTWORLD_AI_CREATE_TEST_PORTAL', 'RIFTWORLD_SHARED_SPAWN',
    'RIFTWORLD_SHARED_SPAWN_SLOT', 'RIFTWORLD_SERVER_URI', 'RIFTWORLD_DATABASE'
)
$old = @{}
foreach ($name in $names) { $old[$name] = [Environment]::GetEnvironmentVariable($name, 'Process') }
try {
    # Default profile intentionally keeps the user's existing admin/owner token.
    $env:RIFTWORLD_PROFILE = 'default'
    $env:RIFTWORLD_AI_BOT = '0'
    $env:RIFTWORLD_AI_PLOT_ID = $PlotId
    $env:RIFTWORLD_AI_CREATE_TEST_PORTAL = '1'
    Remove-Item Env:RIFTWORLD_SHARED_SPAWN -ErrorAction SilentlyContinue
    Remove-Item Env:RIFTWORLD_SHARED_SPAWN_SLOT -ErrorAction SilentlyContinue
    $env:RIFTWORLD_SERVER_URI = $ServerUri
    $env:RIFTWORLD_DATABASE = $Database

    Write-Host "Starting the regular Game3D owner/admin player client for plot '$PlotId'." -ForegroundColor Cyan
    Write-Host 'It will keep the default admin profile and add a local test ScenePortal only when no matching portal is already present.'
    Push-Location $Game3D
    try {
        & $dotnet.Source run --project '.\Game3D.csproj' -c Release -f net11.0 -p:SharpTfm=net11.0 -- --player
        if ($LASTEXITCODE -ne 0) { throw "Game3D exited with code $LASTEXITCODE." }
    }
    finally { Pop-Location }
}
finally {
    foreach ($name in $names) {
        [Environment]::SetEnvironmentVariable($name, $old[$name], 'Process')
    }
}
