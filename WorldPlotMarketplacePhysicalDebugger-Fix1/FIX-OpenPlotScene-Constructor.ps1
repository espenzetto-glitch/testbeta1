[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$RepoRoot
)

$ErrorActionPreference = 'Stop'

function Resolve-ProjectRoot([string]$InputRoot) {
    $candidate = (Resolve-Path -LiteralPath $InputRoot).Path
    if (Test-Path -LiteralPath (Join-Path $candidate 'samples\Game3D\Game3D.csproj')) {
        return $candidate
    }
    $nested = Join-Path $candidate 'Ny mappe (49)'
    if (Test-Path -LiteralPath (Join-Path $nested 'samples\Game3D\Game3D.csproj')) {
        return $nested
    }
    throw "Could not find samples\Game3D\Game3D.csproj under RepoRoot: $InputRoot"
}

function Replace-ExactlyOnce([string]$Text, [string]$Old, [string]$New, [string]$Label) {
    $count = ([regex]::Matches($Text, [regex]::Escape($Old))).Count
    if ($count -eq 0 -and $Text.Contains($New)) { return $Text }
    if ($count -ne 1) {
        throw "Patch anchor '$Label' matched $count times; expected exactly once. No source files were written."
    }
    return $Text.Replace($Old, $New)
}

$ProjectRoot = Resolve-ProjectRoot $RepoRoot
$Game3D = Join-Path $ProjectRoot 'samples\Game3D'
$IntegrationPath = Join-Path $Game3D 'WorldPlotsGame3DIntegration.cs'
$DebuggerPath = Join-Path $Game3D 'WorldPlotPhysicalDebugger.cs'

foreach ($path in @($IntegrationPath, $DebuggerPath)) {
    if (-not (Test-Path -LiteralPath $path)) { throw "Required file not found: $path" }
}

$integration = [System.IO.File]::ReadAllText($IntegrationPath)
$debugger = [System.IO.File]::ReadAllText($DebuggerPath)

# The C# 15 OpenPlotScene union case takes BOTH PlotId and SceneId.
# Forward both values through the debugger callback; no reducer or schema changes.
$integrationNew = Replace-ExactlyOnce $integration `
    'plotId => DispatchCommand(new OpenPlotScene(plotId)))' `
    '(plotId, sceneId) => DispatchCommand(new OpenPlotScene(plotId, sceneId)))' `
    'forward PlotId and SceneId to OpenPlotScene'

$debuggerNew = Replace-ExactlyOnce $debugger `
    'Action<string> openPlotScene)' `
    'Action<string, string> openPlotScene)' `
    'accept PlotId and SceneId in plot-scene callback'

$debuggerNew = Replace-ExactlyOnce $debuggerNew `
    'openPlotScene(plot.PlotId);' `
    'openPlotScene(plot.PlotId, plot.SceneId);' `
    'pass PlotId and SceneId when opening scene'

if (($integrationNew -eq $integration) -and ($debuggerNew -eq $debugger)) {
    Write-Host 'OpenPlotScene constructor fix is already installed. No files changed.' -ForegroundColor Yellow
    exit 0
}

$timestamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$backupRoot = Join-Path $ProjectRoot "Backups\WorldPlotMarketplacePhysicalDebugger-Fix1-$timestamp"
New-Item -ItemType Directory -Path $backupRoot -Force | Out-Null
Copy-Item -LiteralPath $IntegrationPath -Destination (Join-Path $backupRoot 'WorldPlotsGame3DIntegration.cs')
Copy-Item -LiteralPath $DebuggerPath -Destination (Join-Path $backupRoot 'WorldPlotPhysicalDebugger.cs')

$utf8 = New-Object System.Text.UTF8Encoding($true)
[System.IO.File]::WriteAllText($IntegrationPath, $integrationNew, $utf8)
[System.IO.File]::WriteAllText($DebuggerPath, $debuggerNew, $utf8)

Write-Host 'Fixed OpenPlotScene: both PlotId and SceneId are now passed.' -ForegroundColor Green
Write-Host "Backups: $backupRoot"
Write-Host 'No database schema, reducer bindings, player connections, or previous integrations were changed.'
