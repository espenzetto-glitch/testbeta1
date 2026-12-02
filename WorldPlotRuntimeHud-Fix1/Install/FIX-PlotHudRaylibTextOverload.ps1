[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string] $RepoRoot
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$RepoRoot = [System.IO.Path]::GetFullPath($RepoRoot)
$GameRoot = Join-Path $RepoRoot 'Ny mappe (49)'
if (-not (Test-Path -LiteralPath (Join-Path $GameRoot 'samples\Game3D\GameUi.cs'))) {
    if (Test-Path -LiteralPath (Join-Path $RepoRoot 'samples\Game3D\GameUi.cs')) {
        $GameRoot = $RepoRoot
    }
}

$GameUiPath = Join-Path $GameRoot 'samples\Game3D\GameUi.cs'
if (-not (Test-Path -LiteralPath $GameUiPath)) {
    throw "Could not find GameUi.cs: $GameUiPath"
}

$original = [System.IO.File]::ReadAllText($GameUiPath)
$old = 'Rl.DrawText(state, (int)row.X + row.Width - 56, (int)row.Y + 3, 11,'
$new = 'Rl.DrawText(state, (int)(row.X + row.Width - 56), (int)row.Y + 3, 11,'

if ($original.Contains($new)) {
    Write-Host 'Plot HUD Raylib text-coordinate fix is already installed. No files changed.' -ForegroundColor Yellow
    exit 0
}

$count = ([regex]::Matches($original, [regex]::Escape($old))).Count
if ($count -ne 1) {
    throw "Expected exactly one unpatched plot status DrawText call, found $count. No files changed. Check GameUi.cs around the reported build line."
}

$backupRoot = Join-Path $GameRoot ('Backups\WorldPlotRuntimeHud-Fix1-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $backupRoot -Force | Out-Null
Copy-Item -LiteralPath $GameUiPath -Destination (Join-Path $backupRoot 'GameUi.cs') -Force

$output = $original.Replace($old, $new)
$encoding = New-Object System.Text.UTF8Encoding($true)
[System.IO.File]::WriteAllText($GameUiPath, $output, $encoding)

Write-Host 'Fixed the two Raylib DrawText overload errors in the runtime plot HUD.' -ForegroundColor Green
Write-Host 'The row X coordinate is now explicitly converted to int for Raylib-cs.' -ForegroundColor Green
Write-Host "Backup: $backupRoot"
Write-Host 'No existing HUD windows, reducers, connections, or integrations were removed.'
