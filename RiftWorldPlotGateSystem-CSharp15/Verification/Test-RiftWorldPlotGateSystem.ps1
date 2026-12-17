[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$RepoRoot,
    [string]$Game3DRoot = ''
)

$ErrorActionPreference = 'Stop'
$RepoRoot = [System.IO.Path]::GetFullPath($RepoRoot)
if ([string]::IsNullOrWhiteSpace($Game3DRoot)) {
    $Game3DRoot = Join-Path $RepoRoot 'Ny mappe (49)\samples\Game3D'
}
$Game3DRoot = [System.IO.Path]::GetFullPath($Game3DRoot)
$busPath = Join-Path $Game3DRoot 'RiftWorldCommandBus.cs'
$unionPath = Join-Path $Game3DRoot 'RiftWorldPlotGateCommand.cs'
$hubPath = Join-Path $Game3DRoot 'RiftWorldConnectionHub.cs'
$permissionPath = Join-Path $Game3DRoot 'WorldPlotGatePermissionAdmin.cs'

foreach ($path in @($busPath, $unionPath, $hubPath, $permissionPath)) {
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing expected file: $path" }
}

$bus = [System.IO.File]::ReadAllText($busPath)
$union = [System.IO.File]::ReadAllText($unionPath)
$hub = [System.IO.File]::ReadAllText($hubPath)
$permissionUi = [System.IO.File]::ReadAllText($permissionPath)

$checks = [ordered]@{
    'Unified C# 15 union source' = $union.Contains('public union RiftWorldPlotGateCommand(')
    'Aggregate operation wrapper' = $union.Contains('RiftWorldPlotGateOperationCommand')
    'Top-level command union includes wrapper' = $bus.Contains('RiftWorldPlotGateOperationCommand,')
    'Single canonical dispatcher exists' = $bus.Contains('private static RiftWorldCommandResult DispatchPlotGate(RiftWorldPlotGateCommand command)')
    'Legacy routes forward through dispatcher' = $bus.Contains('RIFTWORLD_PLOT_GATE_CSHARP15_COMPAT_ROUTES_V1')
    'New aggregate wrapper route exists' = $bus.Contains('RIFTWORLD_PLOT_GATE_CSHARP15_UNIFIED_WRAPPER_ROUTE_V1')
    'Shared connection hub still uses existing admission bridge' = $hub.Contains('RiftWorldPlotPermissionGateAdmissionBridge')
    'Owner permission UI remains present' = $permissionUi.Contains('World Plot Access') -or $permissionUi.Contains('WORLD PLOT ACCESS')
}

$expectedReducers = @(
    'EnsureWorldPlotGateMonitorForOwner',
    'MigrateWorldPlotGateMonitors',
    'OwnerConfigureWorldPlotGateMonitor',
    'OwnerUpsertWorldPlotGateRule',
    'OwnerDeleteWorldPlotGateRule',
    'RequestWorldPlotGateEntry',
    'OwnerSaveWorldPlotGatePolicy',
    'OwnerSetWorldPlotGateMember',
    'OwnerRemoveWorldPlotGateMember',
    'OwnerCreateWorldPlotGateInvitation',
    'OwnerRevokeWorldPlotGateInvitation',
    'RequestWorldPlotGateAdmission',
    'RefreshMyWorldPlotGatePresence',
    'OwnerBlockWorldPlotGatePlayer',
    'OwnerUnblockWorldPlotGatePlayer'
)
foreach ($reducer in $expectedReducers) {
    $checks["Reducer route: $reducer"] = $bus.Contains('"' + $reducer + '"')
}

$failed = @($checks.GetEnumerator() | Where-Object { -not $_.Value })
foreach ($entry in $checks.GetEnumerator()) {
    if ($entry.Value) { Write-Host "[PASS] $($entry.Key)" -ForegroundColor Green }
    else { Write-Host "[FAIL] $($entry.Key)" -ForegroundColor Red }
}
if ($failed.Count -gt 0) { throw "$($failed.Count) verification checks failed." }
Write-Host "All $($checks.Count) source checks passed. This is a source inspection only; run a real Game3D build and live multiplayer test next." -ForegroundColor Green
