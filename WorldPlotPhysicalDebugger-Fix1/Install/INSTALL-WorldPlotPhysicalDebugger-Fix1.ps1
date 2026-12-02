[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$RepoRoot
)

$ErrorActionPreference = 'Stop'
$RepoRoot = [IO.Path]::GetFullPath($RepoRoot)
$GameRoot = Join-Path $RepoRoot 'Ny mappe (49)'
$Game3D = Join-Path $GameRoot 'samples\Game3D'
$ProgramPath = Join-Path $Game3D 'Program.cs'
$ProjectPath = Join-Path $Game3D 'Game3D.csproj'
$DebuggerPath = Join-Path $Game3D 'WorldPlotPhysicalDebuggerOverlay.cs'
$SourcePath = Join-Path $PSScriptRoot '..\Source\WorldPlotPhysicalDebuggerOverlay.cs'

foreach ($required in @($ProgramPath, $ProjectPath, $SourcePath)) {
    if (-not (Test-Path -LiteralPath $required -PathType Leaf)) {
        throw "Required file not found: $required"
    }
}

$program = [IO.File]::ReadAllText($ProgramPath)
$source = [IO.File]::ReadAllText([IO.Path]::GetFullPath($SourcePath))
$hook = 'world.Render3D += (renderWorld, camera) => global::Game3D.WorldPlotPhysicalDebuggerOverlay.Draw3D(renderWorld, net, camera);'
$overlay = 'global::Game3D.WorldPlotPhysicalDebuggerOverlay.DrawOverlay();'
$netAnchor = 'net.Connect();'
$probeCandidates = @(
    'global::Game3D.WorldPlotMultiplayerProbe.Draw(net);',
    'WorldPlotMultiplayerProbe.Draw(net);'
)
$probeLine = $null
foreach ($candidate in $probeCandidates) {
    if ($program.Contains($candidate)) { $probeLine = $candidate; break }
}
if ($null -eq $probeLine) {
    throw 'Safe patch stopped: neither known WorldPlotMultiplayerProbe.Draw(net) call was found in Program.cs. No files were changed.'
}

if (Test-Path -LiteralPath $DebuggerPath -PathType Leaf) {
    $existing = [IO.File]::ReadAllText($DebuggerPath)
    if ($existing -ne $source) {
        throw "Safe patch stopped: the separate additive file $DebuggerPath already exists with different content. It was not overwritten. No files were changed."
    }
}

$programChanged = $false
if (-not $program.Contains($hook)) {
    $netCount = ([regex]::Matches($program, [regex]::Escape($netAnchor))).Count
    if ($netCount -ne 1) {
        throw "Safe patch stopped: expected exactly one '$netAnchor' anchor; found $netCount. No files were changed."
    }
}
if (-not $program.Contains($overlay)) {
    $probeCount = ([regex]::Matches($program, [regex]::Escape($probeLine))).Count
    if ($probeCount -ne 1) {
        throw "Safe patch stopped: expected exactly one probe call; found $probeCount. No files were changed."
    }
}

if (-not $program.Contains($hook)) {
    $program = $program.Replace($netAnchor, $netAnchor + "`r`n" + $hook)
    $programChanged = $true
}
if (-not $program.Contains($overlay)) {
    $program = $program.Replace($probeLine, $probeLine + "`r`n    " + $overlay)
    $programChanged = $true
}

$timestamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$backup = Join-Path $GameRoot "Backups\WorldPlotPhysicalDebugger-Fix1-$timestamp"
if ($programChanged) {
    New-Item -ItemType Directory -Path $backup -Force | Out-Null
    Copy-Item -LiteralPath $ProgramPath -Destination (Join-Path $backup 'Program.cs')
}

if (-not (Test-Path -LiteralPath $DebuggerPath -PathType Leaf)) {
    Copy-Item -LiteralPath ([IO.Path]::GetFullPath($SourcePath)) -Destination $DebuggerPath
}
if ($programChanged) {
    $utf8 = New-Object System.Text.UTF8Encoding($false)
    [IO.File]::WriteAllText($ProgramPath, $program, $utf8)
}

Write-Host ''
Write-Host 'WORLD PLOT PHYSICAL DEBUGGER FIX 1 INSTALLED' -ForegroundColor Green
Write-Host "New additive source: $DebuggerPath"
Write-Host "Program:             $ProgramPath"
if ($programChanged) { Write-Host "Backup:              $backup" }
Write-Host 'The pre-existing WorldPlotPhysicalDebugger.cs was not read, overwritten, renamed, or removed.'
Write-Host 'F7 toggles the physical 3D parcel bounds and owner labels; F8 remains the sync probe.'
Write-Host 'No database tables, reducers, connections, or subscriptions were changed.'
