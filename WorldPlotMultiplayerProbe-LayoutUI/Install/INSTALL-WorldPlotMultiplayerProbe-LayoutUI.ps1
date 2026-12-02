[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$RepoRoot
)

$ErrorActionPreference = 'Stop'
$RepoRoot = [IO.Path]::GetFullPath($RepoRoot)
$Game3D = Join-Path $RepoRoot 'Ny mappe (49)\samples\Game3D'
$Target = Join-Path $Game3D 'WorldPlotMultiplayerProbe.cs'
$UpdatedSource = Join-Path $PSScriptRoot '..\Source\WorldPlotMultiplayerProbe.cs'
$BaselineSource = Join-Path $PSScriptRoot '..\Source\WorldPlotMultiplayerProbe.baseline.cs'
$Marker = 'WORLD_PLOT_MULTIPLAYER_PROBE_LAYOUT_UI_V1'

foreach ($required in @($Target, $UpdatedSource, $BaselineSource, (Join-Path $Game3D 'Game3D.csproj'))) {
    if (-not (Test-Path -LiteralPath $required -PathType Leaf)) {
        throw "Required file not found: $required"
    }
}

$current = [IO.File]::ReadAllText($Target)
if ($current.Contains($Marker)) {
    Write-Host 'Multiplayer diagnostics movable/scalable UI is already installed. No files changed.' -ForegroundColor Yellow
    return
}

$baseline = [IO.File]::ReadAllText($BaselineSource)
$normalize = { param([string]$value) $value.Replace("`r`n", "`n").Replace("`r", "`n") }
$currentNormalized = & $normalize $current
$baselineNormalized = & $normalize $baseline
if (-not [string]::Equals($currentNormalized, $baselineNormalized, [StringComparison]::Ordinal)) {
    throw "Safe patch stopped: $Target differs from the expected multiplayer probe baseline. It was not overwritten. No files were changed."
}

$updated = [IO.File]::ReadAllText($UpdatedSource)
if (-not $updated.Contains($Marker)) {
    throw "Package source validation failed: marker '$Marker' is missing. No files were changed."
}

$backupDir = Join-Path $Game3D ('Backups\WorldPlotMultiplayerProbe-LayoutUI-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $backupDir -Force | Out-Null
# Use .bak rather than .cs so this backup can never become a second Compile item.
Copy-Item -LiteralPath $Target -Destination (Join-Path $backupDir 'WorldPlotMultiplayerProbe.cs.bak')

$utf8 = New-Object System.Text.UTF8Encoding($false)
[IO.File]::WriteAllText($Target, $updated, $utf8)

Write-Host ''
Write-Host 'WORLD PLOT MULTIPLAYER DIAGNOSTICS MOVABLE / SCALABLE UI INSTALLED' -ForegroundColor Green
Write-Host "Updated source: $Target"
Write-Host "Backup:         $backupDir"
Write-Host 'F8: open/close the multiplayer diagnostics panel.'
Write-Host 'F9: enter/leave UI layout edit mode (shared with the other HUD editors).'
Write-Host 'Move: drag the diagnostics panel header while F9 edit mode is active.'
Write-Host 'Resize: drag the bottom-right corner while F9 edit mode is active.'
Write-Host 'C: hide/show the diagnostics panel.'
Write-Host 'Position, size and visibility are saved per client profile under %APPDATA%\RiftWorld.'
Write-Host 'The probe still uses the existing player connection and local snapshot files only.'
Write-Host 'No Program.cs, project settings, source integrations, tables, reducers, connections, or subscriptions were changed.'
