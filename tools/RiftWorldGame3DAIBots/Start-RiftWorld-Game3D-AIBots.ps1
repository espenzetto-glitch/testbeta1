# RIFTWORLD_GAME3D_FULL_PLAYER_AI_BOTS_LAUNCHER_V1
[CmdletBinding()]
param(
    [string]$RepoRoot = 'E:\mmorpggo\testbeta1',
    [ValidateRange(1,10)][int]$Count = 5,
    [ValidateRange(30,86400)][int]$DurationSeconds = 180,
    [string]$PlotId = 'plot-001',
    [string]$ServerUri = 'https://maincloud.spacetimedb.com',
    [string]$Database = 'my-spacetime-app-xch90',
    [switch]$SkipMaincloudConfirmation,
    [switch]$KeepOpen
)

$ErrorActionPreference = 'Stop'
$Game3D = Join-Path $RepoRoot 'Ny mappe (49)\samples\Game3D'
$Project = Join-Path $Game3D 'Game3D.csproj'
$Required = @(
    (Join-Path $Game3D 'RiftWorldAiBotRuntime.cs'),
    (Join-Path $Game3D 'Scripts\Player\PlayerController.cs'),
    (Join-Path $Game3D 'WorldStreamCSharpBindings\Tables\WorldPlotGateAdmissionResult.g.cs')
)
foreach ($path in $Required) {
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "Required upgraded Game3D file is missing: $path. Run the installer first." }
}
if (-not (Test-Path -LiteralPath $Project -PathType Leaf)) { throw "Game3D project not found: $Project" }
if ([string]::IsNullOrWhiteSpace($PlotId)) { throw 'PlotId cannot be empty.' }

$isMaincloud = $ServerUri -match 'maincloud\.spacetimedb\.com'
if ($isMaincloud -and -not $SkipMaincloudConfirmation) {
    Write-Host "`nLIVE MAINCloud TEST" -ForegroundColor Yellow
    Write-Host "Server:   $ServerUri"
    Write-Host "Database: $Database"
    Write-Host "Bots:     $Count real Game3D player clients"
    Write-Host "Plot:     $PlotId"
    Write-Host "Duration: $DurationSeconds seconds"
    $answer = Read-Host 'Type MAIN to confirm launching separate player identities against live maincloud'
    if ($answer -cne 'MAIN') { Write-Host 'Cancelled. No bot clients were started.'; return }
}

$dotnet = Get-Command dotnet -ErrorAction Stop
Write-Host "`nBuilding the existing Game3D player client once..." -ForegroundColor Cyan
Push-Location $Game3D
try {
    & $dotnet.Source build '.\Game3D.csproj' -c Release -f net11.0 -p:SharpTfm=net11.0
    if ($LASTEXITCODE -ne 0) { throw "Game3D build failed with exit code $LASTEXITCODE. No bots were started." }
}
finally { Pop-Location }

$exe = Join-Path $Game3D 'bin\Release\net11.0\Game3D.exe'
$dll = Join-Path $Game3D 'bin\Release\net11.0\Game3D.dll'
if (-not (Test-Path -LiteralPath $exe -PathType Leaf) -and -not (Test-Path -LiteralPath $dll -PathType Leaf)) {
    throw "Build completed but neither Game3D.exe nor Game3D.dll was found under bin\Release\net11.0."
}

$profiles = @()
$processes = @()
try {
    for ($i = 0; $i -lt $Count; $i++) {
        $number = $i + 1
        $profile = 'RiftBot{0:D2}' -f $number
        $botName = 'RiftBot-{0:D2}' -f $number
        $slot = $i
        $profiles += $profile

        $names = @(
            'RIFTWORLD_PROFILE', 'RIFTWORLD_TOKEN_PATH', 'RIFTWORLD_AI_BOT', 'RIFTWORLD_AI_BOT_NAME',
            'RIFTWORLD_AI_PLOT_ID', 'RIFTWORLD_AI_CREATE_TEST_PORTAL', 'RIFTWORLD_SHARED_SPAWN', 'RIFTWORLD_SHARED_SPAWN_SLOT',
            'RIFTWORLD_SERVER_URI', 'RIFTWORLD_DATABASE'
        )
        $old = @{}
        foreach ($name in $names) { $old[$name] = [Environment]::GetEnvironmentVariable($name, 'Process') }
        try {
            $env:RIFTWORLD_PROFILE = $profile
            Remove-Item Env:RIFTWORLD_TOKEN_PATH -ErrorAction SilentlyContinue
            $env:RIFTWORLD_AI_BOT = '1'
            $env:RIFTWORLD_AI_BOT_NAME = $botName
            $env:RIFTWORLD_AI_PLOT_ID = $PlotId
            $env:RIFTWORLD_AI_CREATE_TEST_PORTAL = '1'
            $env:RIFTWORLD_SHARED_SPAWN = '1'
            $env:RIFTWORLD_SHARED_SPAWN_SLOT = [string]$slot
            $env:RIFTWORLD_SERVER_URI = $ServerUri
            $env:RIFTWORLD_DATABASE = $Database

            if (Test-Path -LiteralPath $exe -PathType Leaf) {
                $p = Start-Process -FilePath $exe -ArgumentList @('--player', '--client', $profile) -WorkingDirectory $Game3D -PassThru
            }
            else {
                $p = Start-Process -FilePath $dotnet.Source -ArgumentList @('"' + $dll + '"', '--player', '--client', $profile) -WorkingDirectory $Game3D -PassThru
            }
            $processes += $p
            Write-Host ("Started {0} | PID {1} | spawn slot {2} | profile {3}" -f $botName, $p.Id, $slot, $profile) -ForegroundColor Green
        }
        finally {
            foreach ($name in $names) {
                [Environment]::SetEnvironmentVariable($name, $old[$name], 'Process')
            }
        }
        Start-Sleep -Milliseconds 900
    }

    Write-Host "`nAll $Count Game3D clients were started. Each has its own profile/token and real PlayerCharacter." -ForegroundColor Green
    Write-Host "They share the same start region, then use the actual PlayerController to walk toward the '$PlotId' ScenePortal." 
    Write-Host 'Keep the normal owner/admin Game3D client open to observe them. Check that the target scene has a ScenePortal whose GatePlotId matches the requested plot.'

    if ($KeepOpen) {
        Write-Host 'KeepOpen was selected. Press Ctrl+C to stop this launcher; game clients remain open.'
        while ($true) {
            $alive = @($processes | Where-Object { -not $_.HasExited })
            if ($alive.Count -eq 0) { break }
            Start-Sleep -Seconds 2
        }
    }
    else {
        Write-Host "`nRunning the test for $DurationSeconds seconds..."
        Start-Sleep -Seconds $DurationSeconds
    }
}
finally {
    if (-not $KeepOpen) {
        foreach ($p in $processes) {
            try {
                $p.Refresh()
                if (-not $p.HasExited) {
                    if ($p.MainWindowHandle -ne 0) { [void]$p.CloseMainWindow() }
                }
            } catch { }
        }
        Start-Sleep -Seconds 3
        foreach ($p in $processes) {
            try {
                $p.Refresh()
                if (-not $p.HasExited) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue }
            } catch { }
        }
        Write-Host 'Bot clients stopped. Character records and their per-profile authentication tokens are retained.'
        Write-Host 'Server-side plot occupant rows expire through the existing presence lease after the clients disconnect.'
    }
}

