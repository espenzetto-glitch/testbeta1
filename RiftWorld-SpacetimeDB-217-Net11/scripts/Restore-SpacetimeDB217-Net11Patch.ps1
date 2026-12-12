[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$SpacetimeDBSourceRoot,
    [string]$BackupRoot
)
$ErrorActionPreference = 'Stop'

$BackupBase = Join-Path $SpacetimeDBSourceRoot '_RiftWorldNet11PatchBackups'
if ([string]::IsNullOrWhiteSpace($BackupRoot)) {
    if (!(Test-Path -LiteralPath $BackupBase)) { throw "No patch backups found at $BackupBase" }
    $BackupRoot = Get-ChildItem -LiteralPath $BackupBase -Directory | Sort-Object Name -Descending | Select-Object -First 1 -ExpandProperty FullName
}
$ManifestPath = Join-Path $BackupRoot 'net11-patch-manifest.json'
if (!(Test-Path -LiteralPath $ManifestPath)) { throw "Patch manifest not found: $ManifestPath" }
$Manifest = Get-Content -LiteralPath $ManifestPath -Raw | ConvertFrom-Json
if ($Manifest.SpacetimeDBTag -ne 'v2.17.0') { throw 'Backup manifest is not for SpacetimeDB v2.17.0.' }

foreach ($Relative in $Manifest.Files) {
    $BackupFile = Join-Path $BackupRoot $Relative
    $TargetFile = Join-Path $SpacetimeDBSourceRoot $Relative
    if (!(Test-Path -LiteralPath $BackupFile) -or !(Test-Path -LiteralPath $TargetFile)) {
        throw "Cannot safely restore missing source/backup file: $Relative"
    }
}
foreach ($Relative in $Manifest.Files) {
    Copy-Item -LiteralPath (Join-Path $BackupRoot $Relative) -Destination (Join-Path $SpacetimeDBSourceRoot $Relative) -Force
}
foreach ($Relative in $Manifest.AddedFiles) {
    $Added = Join-Path $SpacetimeDBSourceRoot $Relative
    if (Test-Path -LiteralPath $Added) { Remove-Item -LiteralPath $Added -Force }
}
Write-Host "Restored SpacetimeDB v2.17.0 source files from $BackupRoot" -ForegroundColor Green
Write-Host 'The built local CLI executable is left in target/release; remove it manually only if desired.'
