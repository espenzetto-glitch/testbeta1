[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$RepoRoot
)

$ErrorActionPreference = 'Stop'
$RepoRoot = [System.IO.Path]::GetFullPath($RepoRoot)
$GameRoot = Join-Path $RepoRoot 'Ny mappe (49)\samples\Game3D'
$ProjectPath = Join-Path $GameRoot 'Game3D.csproj'

if (-not (Test-Path -LiteralPath $ProjectPath -PathType Leaf)) {
    throw "Game3D.csproj was not found: $ProjectPath"
}

$utf8Bom = New-Object System.Text.UTF8Encoding($true)
$original = [System.IO.File]::ReadAllText($ProjectPath)
$line = '<Compile Remove="Backups/**/*.cs" />'

if ($original.Contains($line)) {
    Write-Host 'Backup source exclusion already exists. No project change needed.' -ForegroundColor Yellow
    Write-Host "Project: $ProjectPath"
    exit 0
}

$anchor = '<Compile Remove="Scripts/**" />'
$anchorCount = ([regex]::Matches($original, [regex]::Escape($anchor))).Count
if ($anchorCount -ne 1) {
    throw "Safe patch stopped: expected exactly one '$anchor' anchor, found $anchorCount. No files were changed."
}

$backupRoot = Join-Path $GameRoot 'Backups'
$timestamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$backupDir = Join-Path $backupRoot ("WorldPlotBackupCompileExclusion-" + $timestamp)
New-Item -ItemType Directory -Path $backupDir -Force | Out-Null
$backupPath = Join-Path $backupDir 'Game3D.csproj'
[System.IO.File]::WriteAllText($backupPath, $original, $utf8Bom)

$replacement = $anchor + "`r`n    <!-- Keep timestamped source backups on disk, but never compile backup copies. -->`r`n    " + $line
$updated = $original.Replace($anchor, $replacement)
[System.IO.File]::WriteAllText($ProjectPath, $updated, $utf8Bom)

# Verify the patch and the source files are still present.
$verified = [System.IO.File]::ReadAllText($ProjectPath)
if (-not $verified.Contains($line)) {
    [System.IO.File]::WriteAllText($ProjectPath, $original, $utf8Bom)
    throw 'Verification failed; original Game3D.csproj was restored.'
}

Write-Host ''
Write-Host 'WORLD PLOT BACKUP-SOURCE COMPILE FIX COMPLETE' -ForegroundColor Green
Write-Host "Project: $ProjectPath"
Write-Host "Backup:  $backupPath"
Write-Host 'Backup .cs files remain on disk but are excluded from Game3D compilation.'
Write-Host 'No game source, debugger, HUD, database tables, reducers, connections or subscriptions were removed.'
