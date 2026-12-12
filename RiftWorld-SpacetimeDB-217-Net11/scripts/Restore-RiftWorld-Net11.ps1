[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$ServerRoot,
    [string]$BackupRoot,
    [switch]$RemoveUnionProbe
)
$ErrorActionPreference = 'Stop'
$BackupBase = Join-Path $ServerRoot '_RiftWorldNet11Backups'
if ([string]::IsNullOrWhiteSpace($BackupRoot)) {
    if (!(Test-Path -LiteralPath $BackupBase)) { throw "No RiftWorld net11 backups found at $BackupBase" }
    $BackupRoot = Get-ChildItem -LiteralPath $BackupBase -Directory | Sort-Object Name -Descending | Select-Object -First 1 -ExpandProperty FullName
}
$ManifestPath = Join-Path $BackupRoot 'riftworld-net11-config-manifest.json'
if (!(Test-Path -LiteralPath $ManifestPath)) { throw "RiftWorld backup manifest not found: $ManifestPath" }
$Manifest = Get-Content -LiteralPath $ManifestPath -Raw | ConvertFrom-Json
$ProjectBackup = Join-Path $BackupRoot 'StdbModule.csproj'
$ProjectTarget = Join-Path $ServerRoot 'StdbModule.csproj'
if (!(Test-Path -LiteralPath $ProjectBackup) -or !(Test-Path -LiteralPath $ProjectTarget)) { throw 'Project backup or target is missing.' }
Copy-Item -LiteralPath $ProjectBackup -Destination $ProjectTarget -Force
$NugetBackup = Join-Path $BackupRoot 'NuGet.Config'
$NugetTarget = Join-Path $ServerRoot 'NuGet.Config'
if (Test-Path -LiteralPath $NugetBackup) {
    Copy-Item -LiteralPath $NugetBackup -Destination $NugetTarget -Force
} elseif (Test-Path -LiteralPath $NugetTarget) {
    Remove-Item -LiteralPath $NugetTarget -Force
}
if ($RemoveUnionProbe) {
    $Probe = Join-Path $ServerRoot 'RiftWorldNet11\Net11UnionProbe.Module.cs'
    if (Test-Path -LiteralPath $Probe) { Remove-Item -LiteralPath $Probe -Force }
}
Write-Host "Restored RiftWorld module project configuration from $BackupRoot" -ForegroundColor Green
if (!$RemoveUnionProbe) { Write-Host 'The C# 15 union probe source was left in place. Use -RemoveUnionProbe to remove it.' }
