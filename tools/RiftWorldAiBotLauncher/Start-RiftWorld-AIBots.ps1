[CmdletBinding()]
param(
    [ValidateRange(1,20)][int]$Count = 5,
    [string]$PlotId = 'plot-001',
    [ValidateRange(0,86400)][int]$DurationSeconds = 180,
    [ValidateRange(1000,60000)][int]$IntervalMs = 2500,
    [string]$ServerUri = 'https://maincloud.spacetimedb.com',
    [string]$Database = 'my-spacetime-app-xch90',
    [string]$Scene = '',
    [int]$ChunkX = 0,
    [int]$ChunkY = 0
)

$ErrorActionPreference = 'Stop'
$LauncherDir = $PSScriptRoot
$RepoRoot = (Resolve-Path (Join-Path $LauncherDir '..\..')).Path
$Project = Join-Path $LauncherDir 'RiftWorldAiBotLauncher.csproj'
$Bindings = Join-Path $RepoRoot 'Ny mappe (49)\samples\Game3D\WorldStreamCSharpBindings'

if (!(Test-Path -LiteralPath $Project)) { throw "Bot launcher project not found: $Project" }
if (!(Test-Path -LiteralPath $Bindings)) { throw "WorldStreamCSharpBindings folder not found: $Bindings" }

Write-Host ''
Write-Host 'RIFTWORLD AI BOT TEST' -ForegroundColor Cyan
Write-Host "Server:   $ServerUri"
Write-Host "Database: $Database"
Write-Host "Plot:     $PlotId"
Write-Host "Bots:     $Count"
Write-Host "Duration: $DurationSeconds seconds (0 = until Ctrl+C)"
Write-Host "Interval: $IntervalMs ms"
Write-Host ''
Write-Warning 'These are real independent SpacetimeDB clients. They create Mage test characters, write WorldStream presence, and issue real plot gate-admission requests.'
Write-Warning 'This is the live maincloud database unless you supplied another server/database. Test characters persist after shutdown. Stop them with Ctrl+C.'

if ($ServerUri -eq 'https://maincloud.spacetimedb.com' -and $Database -eq 'my-spacetime-app-xch90') {
    $confirmation = Read-Host 'Type MAIN to confirm launching bots against the live maincloud database'
    if ($confirmation -cne 'MAIN') {
        Write-Host 'Cancelled. No bot clients were started.'
        return
    }
}

$DotnetVersion = (dotnet --version).Trim()
$SdkBase = ($DotnetVersion -split '-')[0]
Write-Host "Using .NET SDK: $DotnetVersion"
if ([version]$SdkBase -lt [version]'11.0.100') {
    throw "The bot launcher targets net11.0. Install/use .NET SDK 11.0.100 or newer. Found $DotnetVersion."
}

$BotArgs = @(
    '--count', $Count.ToString(),
    '--plot-id', $PlotId,
    '--duration-seconds', $DurationSeconds.ToString(),
    '--interval-ms', $IntervalMs.ToString(),
    '--server-uri', $ServerUri,
    '--database', $Database,
    '--chunk-x', $ChunkX.ToString(),
    '--chunk-y', $ChunkY.ToString()
)
if (![string]::IsNullOrWhiteSpace($Scene)) {
    $BotArgs += @('--scene', $Scene)
}

Push-Location $RepoRoot
try {
    & dotnet run --project $Project -c Release -- @BotArgs
    $ExitCode = $LASTEXITCODE
}
finally {
    Pop-Location
}

if ($ExitCode -ne 0) {
    throw "RiftWorld AI bot launcher exited with code $ExitCode."
}
