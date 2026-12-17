[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$RepoRoot,

    [string]$Game3DRoot = '',

    [switch]$DryRun,

    [switch]$Build
)

$ErrorActionPreference = 'Stop'
$RepoRoot = [System.IO.Path]::GetFullPath($RepoRoot)
if ([string]::IsNullOrWhiteSpace($Game3DRoot)) {
    $Game3DRoot = Join-Path $RepoRoot 'Ny mappe (49)\samples\Game3D'
}
$Game3DRoot = [System.IO.Path]::GetFullPath($Game3DRoot)

$BusPath = Join-Path $Game3DRoot 'RiftWorldCommandBus.cs'
$UnionTarget = Join-Path $Game3DRoot 'RiftWorldPlotGateCommand.cs'
$UnionSource = Join-Path $PSScriptRoot '..\Core\RiftWorldPlotGateCommand.cs'
$ProjectPath = Join-Path $Game3DRoot 'Game3D.csproj'
$UnionSourceMarker = 'RIFTWORLD_PLOT_GATE_CSHARP15_UNIFIED_COMMAND_V1'
$Utf8NoBom = New-Object System.Text.UTF8Encoding($false)

function Assert-File([string]$Path, [string]$Description) {
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        throw "Required $Description not found: $Path"
    }
}

function Normalize-Newlines([string]$Value) {
    return $Value.Replace("`r`n", "`n").Replace("`r", "`n")
}

function Patch-Exact([string]$Text, [string]$Anchor, [string]$Replacement, [string]$Description) {
    $Text = Normalize-Newlines $Text
    $Anchor = Normalize-Newlines $Anchor
    $Replacement = Normalize-Newlines $Replacement
    $first = $Text.IndexOf($Anchor, [System.StringComparison]::Ordinal)
    if ($first -lt 0) {
        throw "Could not find exact source anchor for '$Description'. No fuzzy patch was attempted."
    }
    $second = $Text.IndexOf($Anchor, $first + $Anchor.Length, [System.StringComparison]::Ordinal)
    if ($second -ge 0) {
        throw "Source anchor for '$Description' occurs more than once. Refusing an ambiguous patch."
    }
    return $Text.Replace($Anchor, $Replacement)
}

function Assert-ContainsOnce([string]$Text, [string]$Needle, [string]$Description) {
    $count = ([regex]::Matches($Text, [regex]::Escape($Needle))).Count
    if ($count -ne 1) {
        throw "Expected exactly one '$Description' marker/text, found $count. No source files were changed."
    }
}

Assert-File $BusPath 'Game3D RiftWorldCommandBus.cs'
Assert-File $UnionSource 'package union source'
Assert-File $ProjectPath 'Game3D project file'

$originalBus = [System.IO.File]::ReadAllText($BusPath)
$lineEnding = if ($originalBus.Contains("`r`n")) { "`r`n" } else { "`n" }
$bus = Normalize-Newlines $originalBus
$unionSourceText = [System.IO.File]::ReadAllText($UnionSource)

$requiredTypes = @(
    'WorldPlotGateEnsureCommand',
    'WorldPlotGateMigrateCommand',
    'WorldPlotGateConfigureCommand',
    'WorldPlotGateUpsertRuleCommand',
    'WorldPlotGateDeleteRuleCommand',
    'WorldPlotGateAdmissionCommand',
    'WorldPlotGateSavePolicyCommand',
    'WorldPlotGateSetMemberCommand',
    'WorldPlotGateRemoveMemberCommand',
    'WorldPlotGateCreateInvitationCommand',
    'WorldPlotGateRevokeInvitationCommand',
    'WorldPlotGatePolicyAdmissionCommand',
    'WorldPlotGatePresenceHeartbeatCommand',
    'WorldPlotGateBlockPlayerCommand',
    'WorldPlotGateUnblockPlayerCommand'
)
foreach ($typeName in $requiredTypes) {
    if (-not $bus.Contains("$typeName(")) {
        throw "Expected existing command declaration '$typeName' was not found in RiftWorldCommandBus.cs. No files were changed."
    }
}

$alreadyInstalled = $bus.Contains('RIFTWORLD_PLOT_GATE_CSHARP15_UNIFIED_BUS_V1') -and
                    (Test-Path -LiteralPath $UnionTarget -PathType Leaf) -and
                    ([System.IO.File]::ReadAllText($UnionTarget).Contains($UnionSourceMarker))
if ($alreadyInstalled) {
    Write-Host '[OK] Unified C# 15 plot-gate command integration is already installed.' -ForegroundColor Green
    if ($Build) {
        Push-Location $Game3DRoot
        try {
            & dotnet build $ProjectPath -c Release -p:SharpTfm=net11.0
            if ($LASTEXITCODE -ne 0) { throw "Game3D build failed with exit code $LASTEXITCODE." }
        }
        finally { Pop-Location }
    }
    return
}

if ($bus.Contains('RIFTWORLD_PLOT_GATE_CSHARP15_UNIFIED_BUS_V1')) {
    throw 'The command-bus marker exists but the unified union file is missing or does not match this package. Restore/inspect the previous install before retrying.'
}
if (Test-Path -LiteralPath $UnionTarget -PathType Leaf) {
    $existingUnion = [System.IO.File]::ReadAllText($UnionTarget)
    if (-not $existingUnion.Contains($UnionSourceMarker)) {
        throw "Refusing to overwrite an existing different file: $UnionTarget"
    }
    throw 'The unified union source exists but the command bus is not integrated. Compare the files and complete the install manually; no changes were made.'
}

# 1. Add one aggregate wrapper case to the existing top-level union.
$unionCaseAnchor = "    WorldPlotOperationCommand,`n    AdminPublishAsyncWorldEventCommand,"
$unionCaseReplacement = @'
    WorldPlotOperationCommand,
    // RIFTWORLD_PLOT_GATE_CSHARP15_UNIFIED_BUS_V1
    RiftWorldPlotGateOperationCommand,
    AdminPublishAsyncWorldEventCommand,
'@
$bus = Patch-Exact $bus $unionCaseAnchor $unionCaseReplacement 'top-level RiftWorldCommand union case'

# 2. Replace the separate gate route implementations with compatibility shims.
# The original command records and all call sites remain valid; every gate command
# now passes through one DispatchPlotGate(RiftWorldPlotGateCommand) method.
$gateRoutesAnchor = @'
                // RIFTWORLD_PLOT_GATE_OWNER_ROUTES_V1
                WorldPlotGateEnsureCommand c => WithPlayerOrAdmin("WorldPlot.Gate.Ensure", conn =>
                    InvokeGeneratedReducer(conn, "EnsureWorldPlotGateMonitorForOwner", c.PlotId)),
                WorldPlotGateMigrateCommand => WithAdmin("WorldPlot.Gate.Migrate", conn =>
                    InvokeGeneratedReducer(conn, "MigrateWorldPlotGateMonitors")),
                WorldPlotGateConfigureCommand c => WithPlayerOrAdmin("WorldPlot.Gate.Configure", conn =>
                    InvokeGeneratedReducer(conn, "OwnerConfigureWorldPlotGateMonitor", c.PlotId, c.Enabled)),
                WorldPlotGateUpsertRuleCommand c => WithPlayerOrAdmin("WorldPlot.Gate.UpsertRule", conn =>
                    InvokeGeneratedReducer(conn, "OwnerUpsertWorldPlotGateRule",
                        c.PlotId, c.RuleId, c.SubjectType, c.MatchValue, c.Effect, c.Message, c.Enabled)),
                WorldPlotGateDeleteRuleCommand c => WithPlayerOrAdmin("WorldPlot.Gate.DeleteRule", conn =>
                    InvokeGeneratedReducer(conn, "OwnerDeleteWorldPlotGateRule", c.PlotId, c.RuleId)),
                WorldPlotGateAdmissionCommand c => WithPlayer("WorldPlot.Gate.Admission", conn =>
                    InvokeGeneratedReducer(conn, "RequestWorldPlotGateEntry", c.PlotId)),
                // RIFTWORLD_PLOT_GATE_PERMISSION_ROUTES_V1
                WorldPlotGateSavePolicyCommand c => WithPlayerOrAdmin("WorldPlot.Gate.SavePolicy", conn =>
                    InvokeGeneratedReducer(conn, "OwnerSaveWorldPlotGatePolicy", c.PlotId, c.Enabled, c.AccessMode, c.MinimumPlayerLevel, c.AllowVisitorsToBuild, c.AllowVisitorsToUseStations, c.AllowVisitorsToOpenStorage)),
                WorldPlotGateSetMemberCommand c => WithPlayerOrAdmin("WorldPlot.Gate.SetMember", conn =>
                    InvokeGeneratedReducer(conn, "OwnerSetWorldPlotGateMember", c.PlotId, c.MemberIdentity, c.Role)),
                WorldPlotGateRemoveMemberCommand c => WithPlayerOrAdmin("WorldPlot.Gate.RemoveMember", conn =>
                    InvokeGeneratedReducer(conn, "OwnerRemoveWorldPlotGateMember", c.PlotId, c.MemberIdentity)),
                WorldPlotGateCreateInvitationCommand c => WithPlayerOrAdmin("WorldPlot.Gate.CreateInvitation", conn =>
                    InvokeGeneratedReducer(conn, "OwnerCreateWorldPlotGateInvitation", c.PlotId, c.InvitationId, c.TargetIdentity, c.DurationMinutes, c.Role)),
                WorldPlotGateRevokeInvitationCommand c => WithPlayerOrAdmin("WorldPlot.Gate.RevokeInvitation", conn =>
                    InvokeGeneratedReducer(conn, "OwnerRevokeWorldPlotGateInvitation", c.PlotId, c.InvitationId)),
                WorldPlotGatePolicyAdmissionCommand c => WithPlayer("WorldPlot.Gate.PolicyAdmission", conn =>
                    InvokeGeneratedReducer(conn, "RequestWorldPlotGateAdmission", c.PlotId, c.RequestId)),
                // RIFTWORLD_PLOT_PRESENCE_ROUTES_V1
                WorldPlotGatePresenceHeartbeatCommand => WithPlayer("WorldPlot.Gate.PresenceHeartbeat", conn =>
                    InvokeGeneratedReducer(conn, "RefreshMyWorldPlotGatePresence")),
                WorldPlotGateBlockPlayerCommand c => WithPlayerOrAdmin("WorldPlot.Gate.BlockPlayer", conn =>
                    InvokeGeneratedReducer(conn, "OwnerBlockWorldPlotGatePlayer", c.PlotId, c.PlayerIdentity, c.Reason)),
                WorldPlotGateUnblockPlayerCommand c => WithPlayerOrAdmin("WorldPlot.Gate.UnblockPlayer", conn =>
                    InvokeGeneratedReducer(conn, "OwnerUnblockWorldPlotGatePlayer", c.PlotId, c.PlayerIdentity)),
'@
$gateRoutesReplacement = @'
                // RIFTWORLD_PLOT_GATE_CSHARP15_COMPAT_ROUTES_V1
                WorldPlotGateEnsureCommand c => DispatchPlotGate(new WorldPlotGateEnsureCommand(c.PlotId)),
                WorldPlotGateMigrateCommand => DispatchPlotGate(new WorldPlotGateMigrateCommand()),
                WorldPlotGateConfigureCommand c => DispatchPlotGate(new WorldPlotGateConfigureCommand(c.PlotId, c.Enabled)),
                WorldPlotGateUpsertRuleCommand c => DispatchPlotGate(new WorldPlotGateUpsertRuleCommand(
                    c.PlotId, c.RuleId, c.SubjectType, c.MatchValue, c.Effect, c.Message, c.Enabled)),
                WorldPlotGateDeleteRuleCommand c => DispatchPlotGate(new WorldPlotGateDeleteRuleCommand(c.PlotId, c.RuleId)),
                WorldPlotGateAdmissionCommand c => DispatchPlotGate(new WorldPlotGateAdmissionCommand(c.PlotId)),
                WorldPlotGateSavePolicyCommand c => DispatchPlotGate(new WorldPlotGateSavePolicyCommand(
                    c.PlotId, c.Enabled, c.AccessMode, c.MinimumPlayerLevel,
                    c.AllowVisitorsToBuild, c.AllowVisitorsToUseStations, c.AllowVisitorsToOpenStorage)),
                WorldPlotGateSetMemberCommand c => DispatchPlotGate(new WorldPlotGateSetMemberCommand(c.PlotId, c.MemberIdentity, c.Role)),
                WorldPlotGateRemoveMemberCommand c => DispatchPlotGate(new WorldPlotGateRemoveMemberCommand(c.PlotId, c.MemberIdentity)),
                WorldPlotGateCreateInvitationCommand c => DispatchPlotGate(new WorldPlotGateCreateInvitationCommand(
                    c.PlotId, c.InvitationId, c.TargetIdentity, c.DurationMinutes, c.Role)),
                WorldPlotGateRevokeInvitationCommand c => DispatchPlotGate(new WorldPlotGateRevokeInvitationCommand(c.PlotId, c.InvitationId)),
                WorldPlotGatePolicyAdmissionCommand c => DispatchPlotGate(new WorldPlotGatePolicyAdmissionCommand(c.PlotId, c.RequestId)),
                WorldPlotGatePresenceHeartbeatCommand => DispatchPlotGate(new WorldPlotGatePresenceHeartbeatCommand()),
                WorldPlotGateBlockPlayerCommand c => DispatchPlotGate(new WorldPlotGateBlockPlayerCommand(c.PlotId, c.PlayerIdentity, c.Reason)),
                WorldPlotGateUnblockPlayerCommand c => DispatchPlotGate(new WorldPlotGateUnblockPlayerCommand(c.PlotId, c.PlayerIdentity)),
'@
$bus = Patch-Exact $bus $gateRoutesAnchor $gateRoutesReplacement 'legacy gate command compatibility routes'

# 3. Add the single aggregate wrapper route near the end of the switch expression.
$wrapperRouteAnchor = @'
                WorldPlotOperationCommand c => DispatchWorldPlot(c.Command),
                _ => RiftWorldCommandResult.Rejected("command", "No route is registered for " + command.GetType().Name + ".")
'@
$wrapperRouteReplacement = @'
                WorldPlotOperationCommand c => DispatchWorldPlot(c.Command),
                // RIFTWORLD_PLOT_GATE_CSHARP15_UNIFIED_WRAPPER_ROUTE_V1
                RiftWorldPlotGateOperationCommand c => DispatchPlotGate(c.Command),
                _ => RiftWorldCommandResult.Rejected("command", "No route is registered for " + command.GetType().Name + ".")
'@
$bus = Patch-Exact $bus $wrapperRouteAnchor $wrapperRouteReplacement 'aggregate gate union route'

# 4. Add one canonical dispatcher. All old and new command forms terminate here.
$dispatcherAnchor = '    private static RiftWorldCommandResult WithPlayer(string route, Action<DbConnection> send)'
$dispatcherMethod = @'
    // RIFTWORLD_PLOT_GATE_CSHARP15_UNIFIED_DISPATCHER_V1
    /// <summary>
    /// Single Game3D routing authority for monitor, policy, invitation,
    /// presence and gate-admission commands. Existing public command records
    /// remain compatibility cases and are forwarded here.
    /// </summary>
    private static RiftWorldCommandResult DispatchPlotGate(RiftWorldPlotGateCommand command)
    {
        return command switch
        {
            WorldPlotGateEnsureCommand c => WithPlayerOrAdmin("WorldPlot.Gate.Ensure", conn =>
                InvokeGeneratedReducer(conn, "EnsureWorldPlotGateMonitorForOwner", c.PlotId)),
            WorldPlotGateMigrateCommand => WithAdmin("WorldPlot.Gate.Migrate", conn =>
                InvokeGeneratedReducer(conn, "MigrateWorldPlotGateMonitors")),
            WorldPlotGateConfigureCommand c => WithPlayerOrAdmin("WorldPlot.Gate.Configure", conn =>
                InvokeGeneratedReducer(conn, "OwnerConfigureWorldPlotGateMonitor", c.PlotId, c.Enabled)),
            WorldPlotGateUpsertRuleCommand c => WithPlayerOrAdmin("WorldPlot.Gate.UpsertRule", conn =>
                InvokeGeneratedReducer(conn, "OwnerUpsertWorldPlotGateRule",
                    c.PlotId, c.RuleId, c.SubjectType, c.MatchValue, c.Effect, c.Message, c.Enabled)),
            WorldPlotGateDeleteRuleCommand c => WithPlayerOrAdmin("WorldPlot.Gate.DeleteRule", conn =>
                InvokeGeneratedReducer(conn, "OwnerDeleteWorldPlotGateRule", c.PlotId, c.RuleId)),
            WorldPlotGateAdmissionCommand c => WithPlayer("WorldPlot.Gate.Admission", conn =>
                InvokeGeneratedReducer(conn, "RequestWorldPlotGateEntry", c.PlotId)),
            WorldPlotGateSavePolicyCommand c => WithPlayerOrAdmin("WorldPlot.Gate.SavePolicy", conn =>
                InvokeGeneratedReducer(conn, "OwnerSaveWorldPlotGatePolicy", c.PlotId, c.Enabled, c.AccessMode,
                    c.MinimumPlayerLevel, c.AllowVisitorsToBuild, c.AllowVisitorsToUseStations, c.AllowVisitorsToOpenStorage)),
            WorldPlotGateSetMemberCommand c => WithPlayerOrAdmin("WorldPlot.Gate.SetMember", conn =>
                InvokeGeneratedReducer(conn, "OwnerSetWorldPlotGateMember", c.PlotId, c.MemberIdentity, c.Role)),
            WorldPlotGateRemoveMemberCommand c => WithPlayerOrAdmin("WorldPlot.Gate.RemoveMember", conn =>
                InvokeGeneratedReducer(conn, "OwnerRemoveWorldPlotGateMember", c.PlotId, c.MemberIdentity)),
            WorldPlotGateCreateInvitationCommand c => WithPlayerOrAdmin("WorldPlot.Gate.CreateInvitation", conn =>
                InvokeGeneratedReducer(conn, "OwnerCreateWorldPlotGateInvitation", c.PlotId,
                    c.InvitationId, c.TargetIdentity, c.DurationMinutes, c.Role)),
            WorldPlotGateRevokeInvitationCommand c => WithPlayerOrAdmin("WorldPlot.Gate.RevokeInvitation", conn =>
                InvokeGeneratedReducer(conn, "OwnerRevokeWorldPlotGateInvitation", c.PlotId, c.InvitationId)),
            WorldPlotGatePolicyAdmissionCommand c => WithPlayer("WorldPlot.Gate.PolicyAdmission", conn =>
                InvokeGeneratedReducer(conn, "RequestWorldPlotGateAdmission", c.PlotId, c.RequestId)),
            WorldPlotGatePresenceHeartbeatCommand => WithPlayer("WorldPlot.Gate.PresenceHeartbeat", conn =>
                InvokeGeneratedReducer(conn, "RefreshMyWorldPlotGatePresence")),
            WorldPlotGateBlockPlayerCommand c => WithPlayerOrAdmin("WorldPlot.Gate.BlockPlayer", conn =>
                InvokeGeneratedReducer(conn, "OwnerBlockWorldPlotGatePlayer", c.PlotId, c.PlayerIdentity, c.Reason)),
            WorldPlotGateUnblockPlayerCommand c => WithPlayerOrAdmin("WorldPlot.Gate.UnblockPlayer", conn =>
                InvokeGeneratedReducer(conn, "OwnerUnblockWorldPlotGatePlayer", c.PlotId, c.PlayerIdentity)),
            _ => RiftWorldCommandResult.Rejected("WorldPlot.Gate", "No route is registered for " + command.GetType().Name + ".")
        };
    }

'@
$bus = Patch-Exact $bus $dispatcherAnchor ($dispatcherMethod + $dispatcherAnchor) 'canonical gate dispatcher'

# Confirm all key markers and routes before changing disk.
foreach ($busMarker in @(
    'RIFTWORLD_PLOT_GATE_CSHARP15_COMPAT_ROUTES_V1',
    'RIFTWORLD_PLOT_GATE_CSHARP15_UNIFIED_WRAPPER_ROUTE_V1',
    'RIFTWORLD_PLOT_GATE_CSHARP15_UNIFIED_DISPATCHER_V1'
)) {
    if (-not $bus.Contains($busMarker)) { throw "Internal preflight failed: missing $busMarker" }
}
if (-not $unionSourceText.Contains($UnionSourceMarker)) { throw 'Package union source marker is missing.' }

if ($DryRun) {
    Write-Host '[DRY RUN] All source anchors and all 15 existing gate commands validated.' -ForegroundColor Cyan
    Write-Host '[DRY RUN] Would add RiftWorldPlotGateCommand.cs and patch only RiftWorldCommandBus.cs.' -ForegroundColor Cyan
    Write-Host '[DRY RUN] No files were created or modified.' -ForegroundColor Green
    return
}

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
$BackupRoot = Join-Path $RepoRoot ("_RiftWorldPlotGateSystemBackups\$stamp")
New-Item -ItemType Directory -Path $BackupRoot -Force | Out-Null
Copy-Item -LiteralPath $BusPath -Destination (Join-Path $BackupRoot 'RiftWorldCommandBus.cs') -Force

$unionCreated = $false
try {
    [System.IO.File]::WriteAllText($UnionTarget, $unionSourceText, $Utf8NoBom)
    $unionCreated = $true
    $busToWrite = $bus.Replace("`n", $lineEnding)
    [System.IO.File]::WriteAllText($BusPath, $busToWrite, $Utf8NoBom)

    Write-Host '[SUCCESS] Unified C# 15 gate command union installed.' -ForegroundColor Green
    Write-Host '[OK] All existing gate command record types and call sites are preserved.' -ForegroundColor Green
    Write-Host '[OK] All legacy gate routes now forward through DispatchPlotGate().' -ForegroundColor Green
    Write-Host '[OK] No database schema, generated bindings, connection, HUD, owner UI or backend files were changed.' -ForegroundColor Green
    Write-Host "Backup: $BackupRoot" -ForegroundColor Yellow
}
catch {
    try {
        Copy-Item -LiteralPath (Join-Path $BackupRoot 'RiftWorldCommandBus.cs') -Destination $BusPath -Force
        if ($unionCreated -and (Test-Path -LiteralPath $UnionTarget)) {
            Remove-Item -LiteralPath $UnionTarget -Force
        }
    }
    catch {
        Write-Warning "Automatic rollback encountered an error. Original backup remains at $BackupRoot"
    }
    throw "Installation failed and rollback was attempted. Backup: $BackupRoot. $($_.Exception.Message)"
}

if ($Build) {
    Push-Location $Game3DRoot
    try {
        & dotnet build $ProjectPath -c Release -p:SharpTfm=net11.0
        if ($LASTEXITCODE -ne 0) { throw "Game3D build failed with exit code $LASTEXITCODE. The source integration and backup remain in place." }
    }
    finally { Pop-Location }
}
else {
    Write-Host 'Next: build Game3D with -p:SharpTfm=net11.0, then run the verification script.' -ForegroundColor Yellow
}
