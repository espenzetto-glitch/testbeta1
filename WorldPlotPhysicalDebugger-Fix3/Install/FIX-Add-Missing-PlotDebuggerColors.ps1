[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$RepoRoot
)

$ErrorActionPreference = 'Stop'
$RepoRoot = [IO.Path]::GetFullPath($RepoRoot)
$Game3D = Join-Path $RepoRoot 'Ny mappe (49)\samples\Game3D'
$Source = Join-Path $Game3D 'WorldPlotPhysicalDebuggerOverlay.cs'

if (-not (Test-Path -LiteralPath $Source -PathType Leaf)) {
    throw "Required overlay source not found: $Source. No files were changed."
}

$content = [IO.File]::ReadAllText($Source)
$marker = 'WORLD_PLOT_DEBUGGER_COLOR_ALIASES_V1'
if ($content.Contains($marker)) {
    Write-Host 'WorldPlot debugger color aliases are already installed. No files changed.' -ForegroundColor Yellow
    exit 0
}

$anchor = '    private static readonly Color PanelColor = new(8, 12, 22, 225);'
$anchorCount = ([regex]::Matches($content, [regex]::Escape($anchor))).Count
if ($anchorCount -ne 1) {
    throw "Safe patch stopped: expected exactly one PanelColor anchor, found $anchorCount. No files were changed."
}

foreach ($name in @('CGold', 'CGoldDim', 'CGreen')) {
    if ([regex]::IsMatch($content, "(?m)^\s*private\s+static\s+(?:readonly\s+)?Color\s+$name\s*=")) {
        throw "Safe patch stopped: a $name color declaration already exists without the repair marker. No files were changed."
    }
}

$add = @'
    private static readonly Color PanelColor = new(8, 12, 22, 225);

    // WORLD_PLOT_DEBUGGER_COLOR_ALIASES_V1
    // Palette aliases used by the movable/scalable HUD panel. The plot-state
    // colors above remain authoritative for actual plot boundaries and labels.
    private static readonly Color CGold = new(201, 169, 97, 255);
    private static readonly Color CGoldDim = new(110, 92, 58, 255);
    private static readonly Color CGreen = OwnColor;
'@

$updated = $content.Replace($anchor, $add.TrimEnd())
if ($updated -eq $content) {
    throw 'Safe patch stopped: no source changes were produced. No files were changed.'
}

$backupDir = Join-Path $Game3D ('Backups\WorldPlotPhysicalDebugger-ColorAliases-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $backupDir -Force | Out-Null
Copy-Item -LiteralPath $Source -Destination (Join-Path $backupDir 'WorldPlotPhysicalDebuggerOverlay.cs')

$utf8Bom = New-Object System.Text.UTF8Encoding($true)
[IO.File]::WriteAllText($Source, $updated, $utf8Bom)

$verify = [IO.File]::ReadAllText($Source)
foreach ($name in @('CGold', 'CGoldDim', 'CGreen')) {
    $count = ([regex]::Matches($verify, "(?m)^\s*private\s+static\s+readonly\s+Color\s+$name\s*=")).Count
    if ($count -ne 1) {
        [IO.File]::WriteAllText($Source, $content, $utf8Bom)
        throw "Verification failed for $name; original debugger source was restored. Backup: $backupDir"
    }
}

Write-Host ''
Write-Host 'WORLD PLOT DEBUGGER COLOR-ALIAS FIX COMPLETE' -ForegroundColor Green
Write-Host "Source:  $Source"
Write-Host "Backup:  $backupDir"
Write-Host 'Added only CGold, CGoldDim and CGreen palette aliases used by the editable HUD.'
Write-Host 'Existing plot colors, 3D line rendering, F7, F9, C, F8, database access and integrations are preserved.'
