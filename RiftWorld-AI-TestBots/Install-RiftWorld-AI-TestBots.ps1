[CmdletBinding()]
param(
    [string]$RepoRoot = 'E:\mmorpggo\testbeta1'
)

$ErrorActionPreference = 'Stop'
$Source = Join-Path $PSScriptRoot 'RiftWorldAiBotLauncher'
$Destination = Join-Path $RepoRoot 'tools\RiftWorldAiBotLauncher'
$Game3D = Join-Path $RepoRoot 'Ny mappe (49)\samples\Game3D'

if (!(Test-Path -LiteralPath $Game3D)) {
    throw "Game3D folder not found: $Game3D. Set -RepoRoot to E:\mmorpggo\testbeta1."
}
if (!(Test-Path -LiteralPath $Source)) {
    throw "Package source folder not found: $Source. Extract the complete ZIP before running the installer."
}

$Stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$BackupRoot = Join-Path $RepoRoot "_RiftWorldAiBotLauncherBackups\$Stamp"

if (Test-Path -LiteralPath $Destination) {
    New-Item -ItemType Directory -Path $BackupRoot -Force | Out-Null
    Copy-Item -LiteralPath $Destination -Destination (Join-Path $BackupRoot 'RiftWorldAiBotLauncher') -Recurse -Force
    Write-Host "Existing launcher backed up: $BackupRoot"
}

New-Item -ItemType Directory -Path (Split-Path $Destination -Parent) -Force | Out-Null
if (Test-Path -LiteralPath $Destination) {
    Remove-Item -LiteralPath $Destination -Recurse -Force
}
Copy-Item -LiteralPath $Source -Destination $Destination -Recurse -Force

Write-Host ''
Write-Host 'RIFTWORLD AI TEST BOT LAUNCHER INSTALLED.' -ForegroundColor Green
Write-Host "Launcher: $Destination"
Write-Host 'No Game3D source, backend source, generated bindings, or database files were modified.'
Write-Host ''
Write-Host 'Next command:'
Write-Host "  & '$Destination\Start-RiftWorld-AIBots.ps1' -Count 5 -PlotId 'plot-001' -DurationSeconds 180"
