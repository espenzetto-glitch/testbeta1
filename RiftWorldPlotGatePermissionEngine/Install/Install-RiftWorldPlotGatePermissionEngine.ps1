[CmdletBinding()]
param(
    [string]$RepoRoot = (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)),
    [string]$Game3DRoot = "",
    [string]$SpacetimeDbRoot = "",
    [string]$ServerProjectPath = "",
    [switch]$SkipServer,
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


function Get-BackupRelativePath([string]$Path, [string]$Root) {
    $fullPath = [System.IO.Path]::GetFullPath($Path)
    $fullRoot = [System.IO.Path]::GetFullPath($Root).TrimEnd([char[]]@('\', '/')) + [System.IO.Path]::DirectorySeparatorChar
    if ($fullPath.StartsWith($fullRoot, [System.StringComparison]::OrdinalIgnoreCase)) {
        return $fullPath.Substring($fullRoot.Length)
    }

    # Backend source may live outside the engine checkout (often on another
    # drive). Mirror it under _external instead of deriving a bogus substring
    # from RepoRoot; backup and rollback use the same deterministic mapping.
    $driveRoot = [System.IO.Path]::GetPathRoot($fullPath)
    $driveLabel = $driveRoot.TrimEnd([char[]]@('\', '/')).Replace(':', '')
    $tail = $fullPath.Substring($driveRoot.Length)
    return Join-Path (Join-Path '_external' $driveLabel) $tail
}

function Assert-File([string]$Path, [string]$Description) {
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        throw "Missing $Description : $Path"
    }
}

function Add-ExactPatch {
    param(
        [string]$Path,
        [string]$Anchor,
        [string]$Replacement,
        [string]$Marker,
        [string]$Description
    )

    $content = Read-Text $Path
    $Anchor = $Anchor.Replace("`r`n", "`n").Replace("`r", "`n")
    $Replacement = $Replacement.Replace("`r`n", "`n").Replace("`r", "`n")
    if ($content.Contains($Marker)) {
        Write-Host "Already installed: $Description" -ForegroundColor DarkGray
        return
    }

    $first = $content.IndexOf($Anchor, [System.StringComparison]::Ordinal)
    if ($first -lt 0) {
        throw "Could not find the exact anchor for '$Description' in $Path. No fuzzy patch was attempted."
    }
    $second = $content.IndexOf($Anchor, $first + $Anchor.Length, [System.StringComparison]::Ordinal)
    if ($second -ge 0) {
        throw "The anchor for '$Description' occurs more than once in $Path. Refusing an ambiguous patch."
    }

    if ($DryRun) {
        Write-Host "Validated patch: $Description" -ForegroundColor Cyan
        return
    }

    Write-Text $Path ($content.Replace($Anchor, $Replacement))
    Write-Host "Patched: $Description" -ForegroundColor Green
}

function Add-FileSafely {
    param([string]$Source, [string]$Destination, [string]$Description)
    Assert-File $Source "package source $Description"
    if (Test-Path -LiteralPath $Destination -PathType Leaf) {
        $existing = [System.IO.File]::ReadAllBytes($Destination)
        $incoming = [System.IO.File]::ReadAllBytes($Source)
        if ([Convert]::ToBase64String($existing) -ceq [Convert]::ToBase64String($incoming)) {
            Write-Host "Already present: $Description" -ForegroundColor DarkGray
            return $false
        }
        throw "Destination already exists with different content: $Destination. Nothing was overwritten."
    }
    if (-not $DryRun) {
        Copy-Item -LiteralPath $Source -Destination $Destination
    }
    Write-Host "$(if ($DryRun) { 'Would add' } else { 'Added' }): $Description" -ForegroundColor Green
    return $true
}

if (-not (Test-Path -LiteralPath $RepoRoot -PathType Container)) {
    throw "RepoRoot does not exist: $RepoRoot"
}
if ([string]::IsNullOrWhiteSpace($Game3DRoot)) {
    $Game3DRoot = Join-Path $RepoRoot 'Ny mappe (49)\samples\Game3D'
}
if (-not (Test-Path -LiteralPath $Game3DRoot -PathType Container)) {
    throw "Game3DRoot does not exist: $Game3DRoot"
}

$GameProject = Join-Path $Game3DRoot 'Game3D.csproj'
$CommandBus = Join-Path $Game3DRoot 'RiftWorldCommandBus.cs'
$ConnectionHub = Join-Path $Game3DRoot 'RiftWorldConnectionHub.cs'
$GateMonitor = Join-Path $Game3DRoot 'WorldPlotGateMonitorGame3DIntegration.cs'
Assert-File $GameProject 'Game3D project'
Assert-File $CommandBus 'existing RiftWorld command bus'
Assert-File $ConnectionHub 'existing shared connection hub'
Assert-File $GateMonitor 'existing Gate Monitor UI integration'

$ServerProject = $null
if (-not $SkipServer) {
    if ([string]::IsNullOrWhiteSpace($SpacetimeDbRoot)) {
        $SpacetimeDbRoot = $env:RIFTWORLD_SPACETIMEDB_ROOT
    }
    if ([string]::IsNullOrWhiteSpace($SpacetimeDbRoot)) {
        $SpacetimeDbRoot = 'E:\Ny mappe (65)\my-spacetime-app\spacetimedb'
    }
    if (-not (Test-Path -LiteralPath $SpacetimeDbRoot -PathType Container)) {
        throw "SpacetimeDbRoot does not exist: $SpacetimeDbRoot. Supply -SpacetimeDbRoot or use -SkipServer for a client-only dry integration."
    }
    if (-not [string]::IsNullOrWhiteSpace($ServerProjectPath)) {
        Assert-File $ServerProjectPath 'main SpacetimeDB module project'
        if ([System.IO.Path]::GetFileName($ServerProjectPath) -ne 'StdbModule.csproj') {
            throw 'ServerProjectPath must point to the main StdbModule.csproj.'
        }
        $ServerProject = [System.IO.Path]::GetFullPath($ServerProjectPath)
    } else {
        $directProject = Join-Path $SpacetimeDbRoot 'StdbModule.csproj'
        if (Test-Path -LiteralPath $directProject -PathType Leaf) {
            $ServerProject = $directProject
        } else {
            $serverProjects = @(Get-ChildItem -LiteralPath $SpacetimeDbRoot -Filter 'StdbModule.csproj' -File -Recurse |
                Where-Object { $_.FullName -notmatch '[\\/](Backups|_backups|bin|obj)[\\/]' })
            if ($serverProjects.Count -eq 0) {
                throw "Could not locate StdbModule.csproj under $SpacetimeDbRoot. Supply -ServerProjectPath or the directory containing the main RiftWorld module project."
            }
            if ($serverProjects.Count -gt 1) {
                $projectList = ($serverProjects | ForEach-Object { $_.FullName }) -join [Environment]::NewLine
                throw "Found more than one StdbModule.csproj. Supply -ServerProjectPath to select the main module explicitly:`n$projectList"
            }
            $ServerProject = $serverProjects[0].FullName
        }
    }
}

$PackageRoot = Split-Path -Parent $PSScriptRoot
$AdminSource = Join-Path $PackageRoot 'Game3D\WorldPlotGatePermissionAdmin.cs'
$BridgeSource = Join-Path $PackageRoot 'Game3D\RiftWorldPlotPermissionGateAdmissionBridge.cs'
$ServerSource = Join-Path $PackageRoot 'Server\WorldPlotGatePermissions.Module.partial.cs'
Assert-File $AdminSource 'gate permission editor source'
Assert-File $BridgeSource 'gate admission bridge source'
if (-not $SkipServer) { Assert-File $ServerSource 'server module source' }

$AdminTarget = Join-Path $Game3DRoot 'WorldPlotGatePermissionAdmin.cs'
$BridgeTarget = Join-Path $Game3DRoot 'RiftWorldPlotPermissionGateAdmissionBridge.cs'
$ServerTarget = if ($ServerProject) { Join-Path (Split-Path -Parent $ServerProject) 'WorldPlotGatePermissions.Module.partial.cs' } else { $null }

$patchTargets = @($CommandBus, $ConnectionHub, $GateMonitor)
if ($ServerTarget) { $patchTargets += $ServerTarget }
$backupRoot = Join-Path $RepoRoot ('_RiftWorldGatePermissionBackups\' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
$createdTargets = New-Object System.Collections.Generic.List[string]

# Exact anchors are checked before any files are changed.
$cmdText = Read-Text $CommandBus
$hubText = Read-Text $ConnectionHub
$gateText = Read-Text $GateMonitor
if (-not $cmdText.Contains('WorldPlotGateAdmissionCommand(string PlotId);')) { throw 'The expected existing WorldPlotGateAdmissionCommand record was not found.' }
if (-not $cmdText.Contains("WorldPlotGateAdmissionCommand,`n")) { throw 'The expected WorldPlotGateAdmissionCommand union case was not found.' }
if (-not $hubText.Contains('new RiftWorldGateAdmissionBridge(_client, _log);') -and -not $hubText.Contains('// RIFTWORLD_PLOT_GATE_PERMISSION_BRIDGE_CREATE_V1')) { throw 'The expected existing gate bridge construction point was not found.' }
if (-not $gateText.Contains('A ScenePortal with GatePlotId requests server admission on E; the target plot scene loads only after the committed server result.') -and -not $gateText.Contains('// RIFTWORLD_PLOT_GATE_PERMISSION_PANEL_V1')) {
    throw 'The expected Gate Monitor panel insertion point was not found.'
}
if (-not $gateText.Contains('bool isAdministrator = RiftWorldAdminSession.CanAdmin;') -and -not $gateText.Contains('// RIFTWORLD_PLOT_GATE_PERMISSION_MANAGER_CHECK_V1')) {
    throw 'The expected Gate Monitor owner/admin authorization point was not found.'
}
if (-not $gateText.Contains('        if (_gateEnsureRequested.Add(plot.PlotId))') -and -not $gateText.Contains('// RIFTWORLD_PLOT_GATE_MANAGER_PANEL_ONLY_V1')) {
    throw 'The expected Gate Monitor manager-only panel insertion point was not found.'
}

if ($DryRun) {
    Write-Host 'DRY RUN: validating exact source anchors and package targets only.' -ForegroundColor Cyan
} else {
    New-Item -ItemType Directory -Path $backupRoot -Force | Out-Null
    foreach ($path in $patchTargets) {
        if (Test-Path -LiteralPath $path -PathType Leaf) {
            $relative = Get-BackupRelativePath $path $RepoRoot
            $destination = Join-Path $backupRoot $relative
            New-Item -ItemType Directory -Path (Split-Path -Parent $destination) -Force | Out-Null
            Copy-Item -LiteralPath $path -Destination $destination -Force
        }
    }
}

try {
    # 1) Add new client command records without replacing any existing union cases.
    $recordAnchor = 'public sealed record WorldPlotGateAdmissionCommand(string PlotId);'
    $recordInsert = @'
public sealed record WorldPlotGateAdmissionCommand(string PlotId);
// RIFTWORLD_PLOT_GATE_PERMISSION_COMMANDS_V1
public sealed record WorldPlotGateSavePolicyCommand(string PlotId, bool Enabled, string AccessMode, uint MinimumPlayerLevel, bool AllowVisitorsToBuild, bool AllowVisitorsToUseStations, bool AllowVisitorsToOpenStorage);
public sealed record WorldPlotGateSetMemberCommand(string PlotId, string MemberIdentity, string Role);
public sealed record WorldPlotGateRemoveMemberCommand(string PlotId, string MemberIdentity);
public sealed record WorldPlotGateCreateInvitationCommand(string PlotId, string InvitationId, string TargetIdentity, uint DurationMinutes, string Role);
public sealed record WorldPlotGateRevokeInvitationCommand(string PlotId, string InvitationId);
public sealed record WorldPlotGatePolicyAdmissionCommand(string PlotId, string RequestId);
'@
    Add-ExactPatch $CommandBus $recordAnchor $recordInsert '// RIFTWORLD_PLOT_GATE_PERMISSION_COMMANDS_V1' 'Gate permission command records'

    # 2) Add cases to the existing C# 15 union, keeping all previous cases intact.
    $unionAnchor = "    WorldPlotGateAdmissionCommand,`n    World3DSceneBeginUploadCommand,"
    $unionReplacement = @'
    WorldPlotGateAdmissionCommand,
    // RIFTWORLD_PLOT_GATE_PERMISSION_UNION_V1
    WorldPlotGateSavePolicyCommand,
    WorldPlotGateSetMemberCommand,
    WorldPlotGateRemoveMemberCommand,
    WorldPlotGateCreateInvitationCommand,
    WorldPlotGateRevokeInvitationCommand,
    WorldPlotGatePolicyAdmissionCommand,
    World3DSceneBeginUploadCommand,
'@
    Add-ExactPatch $CommandBus $unionAnchor $unionReplacement '// RIFTWORLD_PLOT_GATE_PERMISSION_UNION_V1' 'Gate permission union cases'

    # 3) Route the new scalar server reducers through the existing command bus.
    $routeAnchor = @'
                WorldPlotGateAdmissionCommand c => WithPlayer("WorldPlot.Gate.Admission", conn =>
                    InvokeGeneratedReducer(conn, "RequestWorldPlotGateEntry", c.PlotId)),
'@
    $routeReplacement = @'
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
'@
    Add-ExactPatch $CommandBus $routeAnchor $routeReplacement '// RIFTWORLD_PLOT_GATE_PERMISSION_ROUTES_V1' 'Gate permission command routes'

    # 4) Keep the old bridge source in place but make the connection hub use the
    # new bridge that waits for both old Gate Monitor rules and explicit policy.
    Add-ExactPatch $ConnectionHub 'private readonly RiftWorldGateAdmissionBridge _gateBridge;' 'private readonly RiftWorldPlotPermissionGateAdmissionBridge _gateBridge; // RIFTWORLD_PLOT_GATE_PERMISSION_BRIDGE_FIELD_V1' '// RIFTWORLD_PLOT_GATE_PERMISSION_BRIDGE_FIELD_V1' 'Connection hub gate bridge field'
    Add-ExactPatch $ConnectionHub 'new RiftWorldGateAdmissionBridge(_client, _log);' "// RIFTWORLD_PLOT_GATE_PERMISSION_BRIDGE_CREATE_V1`n        new RiftWorldPlotPermissionGateAdmissionBridge(_client, _log);" '// RIFTWORLD_PLOT_GATE_PERMISSION_BRIDGE_CREATE_V1' 'Connection hub gate bridge construction'

    # 5) Extend the existing Gate Monitor visibility check to include an
    # explicitly assigned manager. Its server reducers still validate each action.
    $managerAnchor = '        bool isAdministrator = RiftWorldAdminSession.CanAdmin;'
    $managerReplacement = @'
        bool isAdministrator = RiftWorldAdminSession.CanAdmin;
        string currentIdentity = currentPlayer?.Identity ?? string.Empty;
        // RIFTWORLD_PLOT_GATE_PERMISSION_MANAGER_CHECK_V1
        long managerCheckNow = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 1000L;
        bool isPlotManager = currentPlayer is { Ready: true } &&
            (ReadRows(connection, "WorldPlotGateMember").Any(row =>
                string.Equals(GetValue<string>(row, "PlotId"), plot.PlotId, StringComparison.Ordinal) &&
                string.Equals(GetValue<string>(row, "MemberIdentity"), currentIdentity, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(GetValue<string>(row, "Role"), "manager", StringComparison.OrdinalIgnoreCase)) ||
             ReadRows(connection, "WorldPlotGateInvitation").Any(row =>
                string.Equals(GetValue<string>(row, "PlotId"), plot.PlotId, StringComparison.Ordinal) &&
                string.Equals(GetValue<string>(row, "TargetIdentity"), currentIdentity, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(GetValue<string>(row, "Role"), "manager", StringComparison.OrdinalIgnoreCase) &&
                !GetValue<bool>(row, "Revoked") && GetValue<long>(row, "ExpiresUnixMicroseconds") > managerCheckNow));
'@
    Add-ExactPatch $GateMonitor $managerAnchor $managerReplacement '// RIFTWORLD_PLOT_GATE_PERMISSION_MANAGER_CHECK_V1' 'Gate Monitor manager visibility check'

    $ownerConditionAnchor = '        if (!isPlotOwner && !isAdministrator)'
    $ownerConditionReplacement = @'
        if (!isPlotOwner && !isPlotManager && !isAdministrator)
'@
    Add-ExactPatch $GateMonitor $ownerConditionAnchor $ownerConditionReplacement 'if (!isPlotOwner && !isPlotManager && !isAdministrator)' 'Gate Monitor manager authorization condition'

    $ownerMessageAnchor = '            ui.Dim("Only this plot''s owner or a RiftWorld administrator can manage its Gate Monitor.");'
    $ownerMessageReplacement = '            ui.Dim("Only this plot''s owner, an assigned plot manager or a RiftWorld administrator can manage its Gate Monitor.");'
    Add-ExactPatch $GateMonitor $ownerMessageAnchor $ownerMessageReplacement $ownerMessageReplacement 'Gate Monitor manager access message'

    $managerPanelAnchor = '        if (_gateEnsureRequested.Add(plot.PlotId))'
    $managerPanelReplacement = @'
        // RIFTWORLD_PLOT_GATE_MANAGER_PANEL_ONLY_V1
        if (isPlotManager && !isPlotOwner && !isAdministrator)
        {
            WorldPlotGatePermissionAdmin.DrawPanel(ui, plot, connection);
            return;
        }

        if (_gateEnsureRequested.Add(plot.PlotId))
'@
    Add-ExactPatch $GateMonitor $managerPanelAnchor $managerPanelReplacement '// RIFTWORLD_PLOT_GATE_MANAGER_PANEL_ONLY_V1' 'Manager-only plot permission panel'

    # 6) Attach the owner editor to the existing Gate Monitor panel.
    $gateAnchor = '        ui.Dim("A ScenePortal with GatePlotId requests server admission on E; the target plot scene loads only after the committed server result.");'
    $gateReplacement = @'
        ui.Dim("A ScenePortal with GatePlotId requests server admission on E; both existing Gate Monitor rules and the new explicit plot policy must approve entry.");
        // RIFTWORLD_PLOT_GATE_PERMISSION_PANEL_V1
        WorldPlotGatePermissionAdmin.DrawPanel(ui, plot, connection);
'@
    Add-ExactPatch $GateMonitor $gateAnchor $gateReplacement '// RIFTWORLD_PLOT_GATE_PERMISSION_PANEL_V1' 'Gate permission owner panel'

    # 6) Copy the additive source files. Existing files with different content
    # are never overwritten; backups are retained under the repository root.
    if (Add-FileSafely $AdminSource $AdminTarget 'WorldPlotGatePermissionAdmin.cs') { $createdTargets.Add($AdminTarget) }
    if (Add-FileSafely $BridgeSource $BridgeTarget 'RiftWorldPlotPermissionGateAdmissionBridge.cs') { $createdTargets.Add($BridgeTarget) }
    if (-not $SkipServer) {
        if (Add-FileSafely $ServerSource $ServerTarget 'WorldPlotGatePermissions.Module.partial.cs') { $createdTargets.Add($ServerTarget) }
    }

    if ($DryRun) {
        Write-Host ''
        Write-Host 'DRY RUN PASSED. No files were changed.' -ForegroundColor Green
        return
    }

    Write-Host ''
    Write-Host 'RIFTWORLD WORLD PLOT GATE PERMISSION ENGINE INSTALLED.' -ForegroundColor Green
    Write-Host "Game3D: $Game3DRoot"
    if ($ServerProject) { Write-Host "Server module: $ServerProject" }
    Write-Host "Backups: $backupRoot"
    Write-Host 'Existing NetClient, command routes, Gate Monitor rules and other integrations were retained.'
    Write-Host ''
    Write-Host 'NEXT STEPS:' -ForegroundColor Yellow
    Write-Host '1. Build the existing StdbModule.csproj. Resolve any schema/API mismatch before publishing.'
    Write-Host '2. Publish only to the intended test database after reviewing the build.'
    Write-Host '3. Regenerate the existing WorldStreamCSharpBindings from that schema.'
    Write-Host '4. Build Game3D with -p:SharpTfm=net11.0.'
    Write-Host '5. In play mode, open the existing Gate Monitor for an owned plot and configure Access & Roles.'
    Write-Host ''
    Write-Host 'IMPORTANT: build/use/storage flags are stored and exposed through RequireWorldPlotGatePermission.' -ForegroundColor Yellow
    Write-Host 'Wire that helper into the server reducers that actually build, use stations or open storage before treating those actions as secured.' -ForegroundColor Yellow
} catch {
    Write-Warning ('Installation failed: ' + $_.Exception.Message)
    if (-not $DryRun -and (Test-Path -LiteralPath $backupRoot -PathType Container)) {
        Write-Warning 'Restoring existing files from the timestamped backup and removing only files this run added.'
        foreach ($path in $patchTargets) {
            $relative = Get-BackupRelativePath $path $RepoRoot
            $source = Join-Path $backupRoot $relative
            if (Test-Path -LiteralPath $source -PathType Leaf) {
                Copy-Item -LiteralPath $source -Destination $path -Force
            }
        }
        foreach ($path in $createdTargets) {
            if (Test-Path -LiteralPath $path -PathType Leaf) { Remove-Item -LiteralPath $path -Force }
        }
    }
    throw
}
