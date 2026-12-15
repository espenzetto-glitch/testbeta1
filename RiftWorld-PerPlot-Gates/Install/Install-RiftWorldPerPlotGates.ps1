[CmdletBinding()]
param(
    [string]$RepoRoot = "E:\mmorpggo\testbeta1",
    [string]$Game3DRoot = "E:\mmorpggo\testbeta1\Ny mappe (49)\samples\Game3D",
    [string]$SpacetimeDbRoot = "E:\Ny mappe (65)\my-spacetime-app\spacetimedb",
    [string]$ServerProjectPath = "",
    [switch]$DryRun
)
$ErrorActionPreference = "Stop"
$PackageRoot = Split-Path -Parent $PSScriptRoot
$ServerSource = Join-Path $PackageRoot "Server\WorldPlotGateOwnerAccess.Module.partial.cs"
if (-not $ServerProjectPath) { $ServerProjectPath = Join-Path $SpacetimeDbRoot "StdbModule.csproj" }
$ServerProjectPath = [IO.Path]::GetFullPath($ServerProjectPath)
$ServerRoot = Split-Path -Parent $ServerProjectPath
$Target = Join-Path $ServerRoot "WorldPlotGateOwnerAccess.Module.partial.cs"

foreach ($p in @($RepoRoot,$Game3DRoot,$SpacetimeDbRoot,$ServerProjectPath,$ServerSource)) {
    if (-not (Test-Path -LiteralPath $p)) { throw "Required path not found: $p" }
}
if (-not (Test-Path -LiteralPath (Join-Path $Game3DRoot "RiftWorldCommandBus.cs"))) {
    throw "RiftWorldCommandBus.cs not found. This package targets the beta1a integration."
}
$bus = Get-Content -LiteralPath (Join-Path $Game3DRoot "RiftWorldCommandBus.cs") -Raw
$monitorUi = Get-Content -LiteralPath (Join-Path $Game3DRoot "WorldPlotGateMonitorGame3DIntegration.cs") -Raw
$requiredBus = @(
    'WorldPlotGateEnsureCommand',
    'EnsureWorldPlotGateMonitorForOwner',
    'MigrateWorldPlotGateMonitors',
    'OwnerConfigureWorldPlotGateMonitor',
    'OwnerUpsertWorldPlotGateRule',
    'OwnerDeleteWorldPlotGateRule'
)
foreach ($needle in $requiredBus) {
    if (-not $bus.Contains($needle)) { throw "Existing command bus is missing required route: $needle. No files changed." }
}
if (-not $monitorUi.Contains('new WorldPlotGateEnsureCommand(plot.PlotId)')) {
    throw "Gate Monitor UI does not request per-plot initialization. No files changed."
}

$allBackend = Get-ChildItem -LiteralPath $ServerRoot -Filter "*.cs" -File |
    Where-Object { $_.FullName -ne $Target } |
    ForEach-Object { Get-Content -LiteralPath $_.FullName -Raw }
$existingReducer = $allBackend | Where-Object {
    $_.Contains("EnsureWorldPlotGateMonitorForOwner") -or $_.Contains("MigrateWorldPlotGateMonitors")
}
if ($existingReducer) {
    throw "A gate-owner reducer implementation already exists in another backend source file. Review it instead of installing a duplicate."
}

$backendText = $allBackend -join "`n"
if (-not $backendText.Contains('Accessor = "WorldPlotGateMonitor"') -or
    -not $backendText.Contains('Accessor = "WorldPlotGateRule"') -or
    -not $backendText.Contains('WorldPlotParcel') -or
    -not $backendText.Contains('WorldPlotAdmin')) {
    throw "Backend does not expose the expected existing plot/gate tables. No files changed."
}

$source = Get-Content -LiteralPath $ServerSource -Raw
if (Test-Path -LiteralPath $Target) {
    $existing = Get-Content -LiteralPath $Target -Raw
    if ($existing.Contains("RIFTWORLD_PLOT_GATE_OWNER_ACCESS_CSHARP15_V1")) {
        Write-Host "[OK] Per-plot gate owner reducers are already installed."
        exit 0
    }
    throw "Target exists with different content: $Target. It was not overwritten."
}
if ($DryRun) {
    Write-Host "[DRY RUN] All exact integration checks passed."
    Write-Host "[DRY RUN] Would add: $Target"
    Write-Host "[DRY RUN] No files changed."
    exit 0
}
Set-Content -LiteralPath $Target -Value $source -Encoding UTF8
if (-not (Test-Path -LiteralPath $Target)) { throw "Installer could not verify the new server partial." }
$written = Get-Content -LiteralPath $Target -Raw
if (-not $written.Contains("RIFTWORLD_PLOT_GATE_OWNER_ACCESS_CSHARP15_V1")) {
    Remove-Item -LiteralPath $Target -Force
    throw "Post-write marker check failed; the newly created file was removed."
}
Write-Host "[OK] Added per-plot owner gate reducers: $Target"
Write-Host "[OK] Existing Game3D integrations and command bus were not modified."
Write-Host "NEXT: build/publish the main module, regenerate current bindings, build Game3D, then run MigrateWorldPlotGateMonitors as an administrator."
