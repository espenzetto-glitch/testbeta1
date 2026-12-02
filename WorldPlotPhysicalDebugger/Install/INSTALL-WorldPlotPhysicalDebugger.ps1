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
$DebuggerPath = Join-Path $Game3D 'WorldPlotPhysicalDebugger.cs'
$SourcePath = Join-Path $PSScriptRoot '..\Source\WorldPlotPhysicalDebugger.cs'

foreach ($required in @($ProgramPath, $SourcePath, (Join-Path $Game3D 'Game3D.csproj'))) {
    if (-not (Test-Path -LiteralPath $required -PathType Leaf)) {
        throw "Required file not found: $required"
    }
}

$program = [IO.File]::ReadAllText($ProgramPath)
$hook = 'world.Render3D += (renderWorld, camera) => WorldPlotPhysicalDebugger.Draw3D(renderWorld, net, camera);'
$overlay = 'WorldPlotPhysicalDebugger.DrawOverlay();'
$netAnchor = "net.Connect();"
$uiAnchor = 'WorldPlotMultiplayerProbe.Draw(net);'

# Support both the original call and Fix 3's globally-qualified call.
if (-not $program.Contains($uiAnchor) -and -not $program.Contains('global::Game3D.WorldPlotMultiplayerProbe.Draw(net);')) {
    throw 'Safe patch stopped: the expected WorldPlotMultiplayerProbe.Draw(net) call was not found in Program.cs. No files were changed.'
}

$netCount = ([regex]::Matches($program, [regex]::Escape($netAnchor))).Count
if (-not $program.Contains($hook) -and $netCount -ne 1) {
    throw "Safe patch stopped: expected exactly one '$netAnchor' anchor; found $netCount. No files were changed."
}

$probeLine = if ($program.Contains('global::Game3D.WorldPlotMultiplayerProbe.Draw(net);')) {
    'global::Game3D.WorldPlotMultiplayerProbe.Draw(net);'
} else {
    $uiAnchor
}

if (-not $program.Contains($overlay)) {
    $overlayCount = ([regex]::Matches($program, [regex]::Escape($probeLine))).Count
    if ($overlayCount -ne 1) {
        throw "Safe patch stopped: expected exactly one probe call line; found $overlayCount. No files were changed."
    }
}

$source = [IO.File]::ReadAllText([IO.Path]::GetFullPath($SourcePath))
if (Test-Path -LiteralPath $DebuggerPath -PathType Leaf) {
    $existing = [IO.File]::ReadAllText($DebuggerPath)
    if ($existing -ne $source) {
        throw "Safe patch stopped: $DebuggerPath already exists with different content. It was not overwritten. No files were changed."
    }
}

$programChanged = $false
if (-not $program.Contains($hook)) {
    $program = $program.Replace($netAnchor, $netAnchor + "`r`n" + $hook)
    $programChanged = $true
}
if (-not $program.Contains($overlay)) {
    $program = $program.Replace($probeLine, $probeLine + "`r`n    " + $overlay)
    $programChanged = $true
}

$timestamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$backup = Join-Path $GameRoot "Backups\WorldPlotPhysicalDebugger-$timestamp"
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
Write-Host 'WORLD PLOT PHYSICAL 3D DEBUGGER INSTALLED' -ForegroundColor Green
Write-Host "Source:  $DebuggerPath"
Write-Host "Program: $ProgramPath"
if ($programChanged) { Write-Host "Backup:  $backup" }
Write-Host 'F7 toggles the physical 3D parcel bounds and owner labels.'
Write-Host 'F8 remains the multiplayer database synchronization probe.'
Write-Host 'No existing source files, tables, reducers, connections, or subscriptions were removed or changed.'
