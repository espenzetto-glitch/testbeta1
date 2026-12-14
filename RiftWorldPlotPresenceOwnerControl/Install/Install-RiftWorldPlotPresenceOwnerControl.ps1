[CmdletBinding()]
param(
    [string]$RepoRoot = (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)),
    [string]$Game3DRoot = "",
    [string]$SpacetimeDbRoot = "",
    [string]$ServerProjectPath = "",
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'
$script:Utf8NoBom = [System.Text.UTF8Encoding]::new($false)

function Read-Text([string]$Path) {
    return ([System.IO.File]::ReadAllText($Path, [System.Text.Encoding]::UTF8)).Replace("`r`n", "`n").Replace("`r", "`n")
}

function Write-Text([string]$Path, [string]$Content) {
    $normalized = $Content.Replace("`r`n", "`n").Replace("`r", "`n").Replace("`n", "`r`n")
    [System.IO.File]::WriteAllText($Path, $normalized, $script:Utf8NoBom)
}

function Assert-File([string]$Path, [string]$Description) {
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        throw "Missing $Description : $Path"
    }
}

function Patch-Exact {
    param(
        [string]$Content,
        [string]$Anchor,
        [string]$Replacement,
        [string]$Marker,
        [string]$Description
    )

    $Anchor = $Anchor.Replace("`r`n", "`n").Replace("`r", "`n")
    $Replacement = $Replacement.Replace("`r`n", "`n").Replace("`r", "`n")
    $markerIndex = $Content.IndexOf($Marker, [System.StringComparison]::Ordinal)
    if ($markerIndex -ge 0) {
        $secondMarker = $Content.IndexOf($Marker, $markerIndex + $Marker.Length, [System.StringComparison]::Ordinal)
        if ($secondMarker -ge 0) { throw "Marker '$Marker' occurs more than once. Refusing an ambiguous state for $Description." }
        Write-Host "Already installed: $Description" -ForegroundColor DarkGray
        return $Content
    }

    $first = $Content.IndexOf($Anchor, [System.StringComparison]::Ordinal)
    if ($first -lt 0) { throw "Could not find the exact anchor for '$Description'. No fuzzy patch was attempted." }
    $second = $Content.IndexOf($Anchor, $first + $Anchor.Length, [System.StringComparison]::Ordinal)
    if ($second -ge 0) { throw "The anchor for '$Description' occurs more than once. Refusing an ambiguous patch." }

    Write-Host "Validated patch: $Description" -ForegroundColor Cyan
    return $Content.Replace($Anchor, $Replacement)
}

function Get-BackupRelativePath([string]$Path, [string]$Root) {
    $fullPath = [System.IO.Path]::GetFullPath($Path)
    $fullRoot = [System.IO.Path]::GetFullPath($Root).TrimEnd([char[]]@('\', '/')) + [System.IO.Path]::DirectorySeparatorChar
    if ($fullPath.StartsWith($fullRoot, [System.StringComparison]::OrdinalIgnoreCase)) {
        return $fullPath.Substring($fullRoot.Length)
    }
    $driveRoot = [System.IO.Path]::GetPathRoot($fullPath)
    $driveLabel = $driveRoot.TrimEnd([char[]]@('\', '/')).Replace(':', '')
    $tail = $fullPath.Substring($driveRoot.Length)
    return Join-Path (Join-Path '_external' $driveLabel) $tail
}

$RepoRoot = [System.IO.Path]::GetFullPath($RepoRoot)
if ([string]::IsNullOrWhiteSpace($Game3DRoot)) {
    $Game3DRoot = Join-Path $RepoRoot 'Ny mappe (49)\samples\Game3D'
}
$Game3DRoot = [System.IO.Path]::GetFullPath($Game3DRoot)
if ([string]::IsNullOrWhiteSpace($SpacetimeDbRoot)) {
    $SpacetimeDbRoot = [Environment]::GetEnvironmentVariable('RIFTWORLD_SPACETIMEDB_ROOT')
}

if (-not [string]::IsNullOrWhiteSpace($ServerProjectPath)) {
    $ServerProjectPath = [System.IO.Path]::GetFullPath($ServerProjectPath)
    Assert-File $ServerProjectPath 'main SpacetimeDB server project'
}
else {
    if ([string]::IsNullOrWhiteSpace($SpacetimeDbRoot)) {
        throw 'Pass -SpacetimeDbRoot or -ServerProjectPath. The installer will not guess which external SpacetimeDB project to modify.'
    }
    $SpacetimeDbRoot = [System.IO.Path]::GetFullPath($SpacetimeDbRoot)
    Assert-File (Join-Path $SpacetimeDbRoot 'StdbModule.csproj') 'SpacetimeDB project (or pass -ServerProjectPath explicitly)'
    $ServerProjectPath = Join-Path $SpacetimeDbRoot 'StdbModule.csproj'
}

Assert-File (Join-Path $Game3DRoot 'RiftWorldCommandBus.cs') 'Game3D RiftWorldCommandBus.cs'
Assert-File (Join-Path $Game3DRoot 'RiftWorldPlotPermissionGateAdmissionBridge.cs') 'Game3D gate admission bridge'
Assert-File (Join-Path $Game3DRoot 'WorldPlotGatePermissionAdmin.cs') 'Game3D plot permission owner panel'

$serverProjectDir = Split-Path -Parent $ServerProjectPath
$permissionServerPath = Join-Path $serverProjectDir 'WorldPlotGatePermissions.Module.partial.cs'
Assert-File $permissionServerPath 'existing WorldPlotGatePermissions.Module.partial.cs (install the existing gate-permission package first)'

$commandBusPath = Join-Path $Game3DRoot 'RiftWorldCommandBus.cs'
$bridgePath = Join-Path $Game3DRoot 'RiftWorldPlotPermissionGateAdmissionBridge.cs'
$permissionUiPath = Join-Path $Game3DRoot 'WorldPlotGatePermissionAdmin.cs'
$presenceServerPath = Join-Path $serverProjectDir 'WorldPlotGatePresence.Module.partial.cs'
$packageServerPath = Join-Path (Split-Path -Parent $PSScriptRoot) 'Server\WorldPlotGatePresence.Module.partial.cs'
Assert-File $packageServerPath 'additive presence server partial bundled in this package'

$contents = @{}
$contents[$commandBusPath] = Read-Text $commandBusPath
$contents[$bridgePath] = Read-Text $bridgePath
$contents[$permissionUiPath] = Read-Text $permissionUiPath
$contents[$permissionServerPath] = Read-Text $permissionServerPath

# RiftWorldCommandBus: declare command cases, add union members, and route each
# operation through its existing player/admin connection selection.
$commandDeclarationAnchor = 'public sealed record WorldPlotGatePolicyAdmissionCommand(string PlotId, string RequestId);'
$commandDeclarationReplacement = @'
public sealed record WorldPlotGatePolicyAdmissionCommand(string PlotId, string RequestId);
// RIFTWORLD_PLOT_PRESENCE_COMMANDS_V1
public sealed record WorldPlotGatePresenceHeartbeatCommand();
public sealed record WorldPlotGateBlockPlayerCommand(string PlotId, string PlayerIdentity, string Reason);
public sealed record WorldPlotGateUnblockPlayerCommand(string PlotId, string PlayerIdentity);
'@
$contents[$commandBusPath] = Patch-Exact $contents[$commandBusPath] $commandDeclarationAnchor $commandDeclarationReplacement `
    'RIFTWORLD_PLOT_PRESENCE_COMMANDS_V1' 'presence command declarations'

$unionAnchor = '    WorldPlotGatePolicyAdmissionCommand,'
$unionReplacement = @'
    WorldPlotGatePolicyAdmissionCommand,
    // RIFTWORLD_PLOT_PRESENCE_UNION_V1
    WorldPlotGatePresenceHeartbeatCommand,
    WorldPlotGateBlockPlayerCommand,
    WorldPlotGateUnblockPlayerCommand,
'@
$contents[$commandBusPath] = Patch-Exact $contents[$commandBusPath] $unionAnchor $unionReplacement `
    'RIFTWORLD_PLOT_PRESENCE_UNION_V1' 'presence command union cases'

$routeAnchor = @'
                WorldPlotGatePolicyAdmissionCommand c => WithPlayer("WorldPlot.Gate.PolicyAdmission", conn =>
                    InvokeGeneratedReducer(conn, "RequestWorldPlotGateAdmission", c.PlotId, c.RequestId)),
'@
$routeReplacement = @'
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
$contents[$commandBusPath] = Patch-Exact $contents[$commandBusPath] $routeAnchor $routeReplacement `
    'RIFTWORLD_PLOT_PRESENCE_ROUTES_V1' 'presence and block reducer routes'

# Keep heartbeat publishing on the existing admission bridge, which is already
# ticked by RiftWorldConnectionHub on the same NetClient connection.
$bridgeStateAnchor = '    private bool _disposed;'
$bridgeStateReplacement = @'
    private bool _disposed;
    // RIFTWORLD_PLOT_PRESENCE_HEARTBEAT_STATE_V1
    private long _lastPresenceHeartbeatAt;
'@
$contents[$bridgePath] = Patch-Exact $contents[$bridgePath] $bridgeStateAnchor $bridgeStateReplacement `
    'RIFTWORLD_PLOT_PRESENCE_HEARTBEAT_STATE_V1' 'presence heartbeat state'

$bridgeTickAnchor = @'
    public void Tick()
    {
        if (_disposed) return;

'@
$bridgeTickReplacement = @'
    public void Tick()
    {
        if (_disposed) return;

        // RIFTWORLD_PLOT_PRESENCE_HEARTBEAT_TICK_V1
        if (_client.Ready && _client.Conn is not null &&
            Environment.TickCount64 - _lastPresenceHeartbeatAt >= 2500)
        {
            _lastPresenceHeartbeatAt = Environment.TickCount64;
            RiftWorldCommandResult heartbeat = RiftWorldCommandBus.Dispatch(new WorldPlotGatePresenceHeartbeatCommand());
            if (!heartbeat.Accepted)
                _log("[PLOT PRESENCE] Heartbeat could not be queued: " + heartbeat.Message);
        }

'@
$contents[$bridgePath] = Patch-Exact $contents[$bridgePath] $bridgeTickAnchor $bridgeTickReplacement `
    'RIFTWORLD_PLOT_PRESENCE_HEARTBEAT_TICK_V1' 'periodic player presence heartbeat'

# Owner/manager UI. Data is refreshed from the current shared subscription cache.
$presenceUi = @'
        // RIFTWORLD_PLOT_PRESENCE_OWNER_PANEL_V1
        ui.Separator();
        ui.Heading("PLAYERS CURRENTLY INSIDE  /  " + plot.PlotId);
        long presenceNow = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 1000L;
        List<object> occupants = ReadRows(connection, "WorldPlotGateOccupant")
            .Where(row => ReadString(row, "PlotId") == plot.PlotId &&
                          presenceNow - ReadLong(row, "LastSeenUnixMicroseconds") <= 12L * 1000L * 1000L)
            .OrderBy(row => ReadString(row, "DisplayName"), StringComparer.OrdinalIgnoreCase)
            .ToList();
        List<object> blocked = ReadRows(connection, "WorldPlotGateBlock")
            .Where(row => ReadString(row, "PlotId") == plot.PlotId)
            .ToList();

        ui.Label("LIVE OCCUPANTS  " + occupants.Count);
        if (occupants.Count == 0)
            ui.Dim("No players are currently reported inside this plot. Presence updates every few seconds.");

        foreach (object occupant in occupants.Take(30))
        {
            string occupantIdentity = ReadString(occupant, "PlayerIdentity");
            string occupantName = ReadString(occupant, "DisplayName", "Player");
            bool isBlocked = blocked.Any(row => string.Equals(
                ReadString(row, "PlayerIdentity"), occupantIdentity, StringComparison.OrdinalIgnoreCase));
            string position = "XYZ " + ReadString(occupant, "X", "0") + ", " +
                ReadString(occupant, "Y", "0") + ", " + ReadString(occupant, "Z", "0");
            ui.Label(occupantName + "  |  " +
                (occupantIdentity.Length <= 14 ? occupantIdentity : occupantIdentity.Substring(0, 7) + "..." + occupantIdentity.Substring(occupantIdentity.Length - 4)) +
                "  |  " + position + (isBlocked ? "  |  BLOCKED" : ""));
            bool isPlotOwnerIdentity = string.Equals(plot.Owner.ToString(), occupantIdentity, StringComparison.OrdinalIgnoreCase);
            if (isPlotOwnerIdentity)
            {
                ui.Dim("This player is the plot owner and cannot be blocked from their own plot.");
            }
            else if (isBlocked)
            {
                if (ui.Button("UNBLOCK " + occupantName))
                    SetStatus(RiftWorldCommandBus.Dispatch(new WorldPlotGateUnblockPlayerCommand(plot.PlotId, occupantIdentity)));
            }
            else
            {
                if (ui.Button("BLOCK FUTURE ENTRY  /  " + occupantName))
                    SetStatus(RiftWorldCommandBus.Dispatch(new WorldPlotGateBlockPlayerCommand(
                        plot.PlotId, occupantIdentity, "Blocked by the plot owner or manager.")));
            }
        }
        if (occupants.Count > 30) ui.Dim("Showing 30 of " + occupants.Count + " current occupants.");

        List<object> plotBlocks = blocked
            .OrderBy(row => ReadString(row, "PlayerIdentity"), StringComparer.OrdinalIgnoreCase)
            .ToList();
        ui.Label("BLOCKED PLAYERS  " + plotBlocks.Count);
        foreach (object block in plotBlocks.Take(20))
        {
            string blockedIdentity = ReadString(block, "PlayerIdentity");
            ui.Dim(blockedIdentity + "  /  " + ReadString(block, "Reason"));
            if (ui.Button("UNBLOCK IDENTITY  " +
                (blockedIdentity.Length <= 14 ? blockedIdentity : blockedIdentity.Substring(0, 7) + "..." + blockedIdentity.Substring(blockedIdentity.Length - 4))) )
                SetStatus(RiftWorldCommandBus.Dispatch(new WorldPlotGateUnblockPlayerCommand(plot.PlotId, blockedIdentity)));
        }
        ui.Dim("Blocking prevents future admission. It does not teleport or instantly eject a player already inside.");
        ui.Dim("WorldStream position is replicated by the existing player movement flow; precise anti-cheat enforcement depends on the server's movement validation.");
'@
$contents[$permissionUiPath] = Patch-Exact $contents[$permissionUiPath] `
    '        ui.Dim(_status);' `
    ($presenceUi + '        ui.Dim(_status);') `
    'RIFTWORLD_PLOT_PRESENCE_OWNER_PANEL_V1' 'live occupants and block controls'

# The existing gate policy evaluator is the server-side enforcement point used
# by both admission and RequireWorldPlotGatePermission.
$blockAnchor = @'
        if (admin || owner)
        {
            role = "manager";
            message = admin ? "RiftWorld administrator access approved." : "Plot owner access approved.";
            return true;
        }

        string identity = ctx.Sender.ToString();
'@
$blockCheck = @'
        if (admin || owner)
        {
            role = "manager";
            message = admin ? "RiftWorld administrator access approved." : "Plot owner access approved.";
            return true;
        }

        // RIFTWORLD_PLOT_GATE_BLOCK_ENFORCEMENT_V1
        string identity = ctx.Sender.ToString();
        var blockedAccess = WorldPlotGatePresenceFindBlock(ctx, plotId, identity);
        if (blockedAccess is not null)
        {
            message = string.IsNullOrWhiteSpace(blockedAccess.Value.Reason)
                ? "You are blocked from entering this plot by its owner or manager."
                : "You are blocked from entering this plot: " + blockedAccess.Value.Reason;
            return false;
        }
'@
$contents[$permissionServerPath] = Patch-Exact $contents[$permissionServerPath] $blockAnchor $blockCheck `
    'RIFTWORLD_PLOT_GATE_BLOCK_ENFORCEMENT_V1' 'server-side plot block enforcement'

$actionBlockAnchor = @'
        // No saved policy means legacy plot behaviour remains unchanged.
        var policy = WorldPlotGateFindPolicy(ctx, plotId);
        if (policy is null || !policy.Value.Enabled) return;
'@
$actionBlockReplacement = @'
        // RIFTWORLD_PLOT_GATE_BLOCK_ACTION_ENFORCEMENT_V1
        if (!WorldPlotGateIsAdmin(ctx))
        {
            var blockedAction = WorldPlotGatePresenceFindBlock(ctx, plotId, ctx.Sender.ToString());
            if (blockedAction is not null)
                throw new Exception(string.IsNullOrWhiteSpace(blockedAction.Value.Reason)
                    ? "You are blocked from performing actions in this plot."
                    : "You are blocked from performing actions in this plot: " + blockedAction.Value.Reason);
        }

        // No saved policy means legacy plot behaviour remains unchanged.
        var policy = WorldPlotGateFindPolicy(ctx, plotId);
        if (policy is null || !policy.Value.Enabled) return;
'@
$contents[$permissionServerPath] = Patch-Exact $contents[$permissionServerPath] $actionBlockAnchor $actionBlockReplacement `
    'RIFTWORLD_PLOT_GATE_BLOCK_ACTION_ENFORCEMENT_V1' 'server-side block enforcement for protected actions'

# The additive server partial is compiled by the SDK project beside StdbModule.csproj.
$serverPartialExists = Test-Path -LiteralPath $presenceServerPath -PathType Leaf
if ($serverPartialExists) {
    $existingPresenceServer = Read-Text $presenceServerPath
    if (-not $existingPresenceServer.Contains('RIFTWORLD_WORLD_PLOT_PRESENCE_OWNER_CONTROL_V1')) {
        throw "Refusing to overwrite an existing different file: $presenceServerPath"
    }
    Write-Host 'Already installed: additive server presence partial' -ForegroundColor DarkGray
}
else {
    Write-Host "Validated new file: $presenceServerPath" -ForegroundColor Cyan
}

if ($DryRun) {
    Write-Host ''
    Write-Host 'DRY RUN PASSED. No files were changed.' -ForegroundColor Green
    Write-Host 'Validated Game3D command bus, shared-connection heartbeat, owner UI, server access evaluator and new server partial.' -ForegroundColor Green
    Write-Host 'Next step after reviewing this output: run the installer again without -DryRun.'
    return
}

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$backupRoot = Join-Path $RepoRoot (Join-Path '_RiftWorldPlotPresenceBackups' $stamp)
$targets = @($commandBusPath, $bridgePath, $permissionUiPath, $permissionServerPath)
foreach ($target in $targets) {
    $relative = Get-BackupRelativePath $target $RepoRoot
    $backup = Join-Path $backupRoot $relative
    $backupDir = Split-Path -Parent $backup
    [System.IO.Directory]::CreateDirectory($backupDir) | Out-Null
    [System.IO.File]::Copy($target, $backup, $true)
}
if ($serverPartialExists) {
    $relative = Get-BackupRelativePath $presenceServerPath $RepoRoot
    $backup = Join-Path $backupRoot $relative
    $backupDir = Split-Path -Parent $backup
    [System.IO.Directory]::CreateDirectory($backupDir) | Out-Null
    [System.IO.File]::Copy($presenceServerPath, $backup, $true)
}

$written = New-Object System.Collections.Generic.List[string]
try {
    foreach ($target in $targets) {
        Write-Text $target $contents[$target]
        $written.Add($target)
    }
    if (-not $serverPartialExists) {
        $source = Read-Text $packageServerPath
        $serverDir = Split-Path -Parent $presenceServerPath
        [System.IO.Directory]::CreateDirectory($serverDir) | Out-Null
        Write-Text $presenceServerPath $source
        $written.Add($presenceServerPath)
    }
}
catch {
    foreach ($target in $targets) {
        $relative = Get-BackupRelativePath $target $RepoRoot
        $backup = Join-Path $backupRoot $relative
        if (Test-Path -LiteralPath $backup -PathType Leaf) {
            [System.IO.File]::Copy($backup, $target, $true)
        }
    }
    if (-not $serverPartialExists -and (Test-Path -LiteralPath $presenceServerPath -PathType Leaf)) {
        Remove-Item -LiteralPath $presenceServerPath -Force
    }
    throw "Installation failed; original source files were restored from $backupRoot. $($_.Exception.Message)"
}

Write-Host ''
Write-Host 'RIFTWORLD PLOT PRESENCE + OWNER CONTROL INSTALLED.' -ForegroundColor Green
Write-Host "Backup: $backupRoot"
Write-Host 'No database was published and no generated bindings were overwritten.'
Write-Host 'Build the backend, deploy to a test database, regenerate WorldStreamCSharpBindings, then build Game3D.'
