$ErrorActionPreference = 'Stop'

# RiftWorld / SharpEngine player lifecycle + remote-presence repair.
# PowerShell 5.1 compatible. Additive/anchor-based: existing integrations are kept.

function Write-Utf8NoBom([string] $Path, [string] $Text) {
    $encoding = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($Path, $Text, $encoding)
}

function Replace-ExactlyOnce {
    param(
        [string] $Text,
        [string] $Old,
        [string] $New,
        [string] $Description
    )
    $count = ([regex]::Matches($Text, [regex]::Escape($Old))).Count
    if ($count -ne 1) {
        throw "Safe patch stopped: expected exactly one match for '$Description', found $count. No files were changed."
    }
    return $Text.Replace($Old, $New)
}

# Find the outer repository root (the folder that contains 'Ny mappe (49)').
$RepoRoot = $PSScriptRoot
while ($RepoRoot -and -not (Test-Path -LiteralPath (Join-Path $RepoRoot 'Ny mappe (49)\samples\Game3D\Game3D.csproj') -PathType Leaf)) {
    $Parent = Split-Path -Parent $RepoRoot
    if ([string]::IsNullOrWhiteSpace($Parent) -or $Parent -eq $RepoRoot) {
        $RepoRoot = $null
        break
    }
    $RepoRoot = $Parent
}
if (-not $RepoRoot) {
    throw "Could not locate the repository root. Extract this package inside E:\mmorpggo\testbeta1 and run the installer there."
}

$GameRoot = Join-Path $RepoRoot 'Ny mappe (49)\samples\Game3D'
$ProjectPath = Join-Path $GameRoot 'Game3D.csproj'
$BridgePath = Join-Path $GameRoot 'WorldStreamMultiplayerBridge.cs'
$PlayerPath = Join-Path $GameRoot 'Scripts\Player\PlayerController.cs'

foreach ($path in @($ProjectPath, $BridgePath, $PlayerPath)) {
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Required file not found: $path. Nothing was changed."
    }
}

$running = @(Get-Process -Name Game3D -ErrorAction SilentlyContinue)
if ($running.Count -gt 0) {
    $ids = ($running | ForEach-Object { $_.Id }) -join ', '
    throw "Close every Game3D window before installing/building. Running PIDs: $ids. No files were changed."
}

# Read and normalise source before any writes. Keep every pre-existing integration.
$BridgeText = [System.IO.File]::ReadAllText($BridgePath).Replace("`r`n", "`n").Replace("`r", "`n")
$PlayerText = [System.IO.File]::ReadAllText($PlayerPath).Replace("`r`n", "`n").Replace("`r", "`n")

if (-not $BridgeText.Contains('public sealed class WorldStreamMultiplayerBridge')) {
    throw 'WorldStreamMultiplayerBridge.cs is not the expected bridge. No files were changed.'
}
if (-not $BridgeText.Contains('WorldPlayer.Iter()') -or -not $BridgeText.Contains('visibleRemoteIds')) {
    throw 'The bridge does not contain the inspected WorldPlayer visibility path. No files were changed; merge the patch against this revision first.'
}
if (-not $PlayerText.Contains('public sealed class PlayerController : Component')) {
    throw 'PlayerController.cs is not the expected component. No files were changed.'
}

$BridgeChanged = $false
$PlayerChanged = $false

# -----------------------------------------------------------------------------
# 1. One local PlayerController per merged World.
# Every merged scene may contain its own saved Player object. The first controller
# in the active World owns local input/camera; later scene copies are removed.
# -----------------------------------------------------------------------------
if (-not $PlayerText.Contains('WORLDSTREAM_SINGLE_LOCAL_PLAYER_GUARD')) {
    $classOpen = 'public sealed class PlayerController : Component' + "`n" + '{'
    $fieldBlock = @'
public sealed class PlayerController : Component
{
    // WORLDSTREAM_SINGLE_LOCAL_PLAYER_GUARD: all merged scenes share one World.
    private static readonly object LocalPlayerClaimGate = new();
    private static SharpEngine.Graphics3D.World? _claimedLocalPlayerWorld;
    private static GameObject? _claimedLocalPlayerObject;
'@
    $PlayerText = Replace-ExactlyOnce $PlayerText $classOpen $fieldBlock 'PlayerController class declaration'

    $startAnchor = '    public override void Start()' + "`n" + '    {'
    $startReplacement = $startAnchor + "`n" + '        if (!TryClaimLocalPlayer()) return;'
    $PlayerText = Replace-ExactlyOnce $PlayerText $startAnchor $startReplacement 'PlayerController.Start()'

    $oldDestroy = @'
    public override void OnDestroy()
    {
        if (_looking)
            Platform.Input.CaptureMouse(false);
    }
'@
    $newDestroy = @'
    public override void OnDestroy()
    {
        if (_looking)
            Platform.Input.CaptureMouse(false);

        lock (LocalPlayerClaimGate)
        {
            if (ReferenceEquals(_claimedLocalPlayerWorld, World) &&
                ReferenceEquals(_claimedLocalPlayerObject, GameObject))
            {
                _claimedLocalPlayerWorld = null;
                _claimedLocalPlayerObject = null;
            }
        }
    }

    // A streamed scene can contain a saved Player object of its own. Do not let
    // those copies acquire input or create competing third-person cameras.
    private bool TryClaimLocalPlayer()
    {
        lock (LocalPlayerClaimGate)
        {
            bool ownerIsAlive =
                ReferenceEquals(_claimedLocalPlayerWorld, World) &&
                _claimedLocalPlayerObject is not null &&
                !_claimedLocalPlayerObject.Destroyed &&
                World.Objects.Any(o => ReferenceEquals(o, _claimedLocalPlayerObject));

            if (!ownerIsAlive)
            {
                _claimedLocalPlayerWorld = World;
                _claimedLocalPlayerObject = GameObject;
                Console.WriteLine("[Player] Claimed the single local-player slot for this merged World");
                return true;
            }

            if (ReferenceEquals(_claimedLocalPlayerObject, GameObject))
                return true;
        }

        Console.WriteLine("[Player] Removing duplicate PlayerController from a streamed scene: " + GameObject.Name);
        World.Destroy(GameObject);
        return false;
    }
'@
    $PlayerText = Replace-ExactlyOnce $PlayerText $oldDestroy $newDestroy 'PlayerController.OnDestroy()'
    $PlayerChanged = $true
}

# -----------------------------------------------------------------------------
# 2. Make the network bridge publish the real controller transform (when the
# local version still uses PlayerCharacter.X/Y) and tag that real object with the
# existing WorldStreamEntityLink. Keep the PlayerCharacter fallback for startup.
# -----------------------------------------------------------------------------
if (-not $BridgeText.Contains('WORLDSTREAM_CONTROLLER_TRANSFORM_LINK')) {
    $oldPosition = '        Vector3 localPosition = new Vector3(me.X, PlayerHeight, me.Y);'
    if ($BridgeText.Contains($oldPosition)) {
        $newPosition = @'
        // WORLDSTREAM_CONTROLLER_TRANSFORM_LINK: PlayerCharacter is persisted RPG state;
        // the live PlayerController transform is authoritative for multiplayer movement.
        GameObject? controlledPlayer = FindControlledPlayer(world);
        Vector3 localPosition = controlledPlayer?.Transform.Position ?? new Vector3(me.X, PlayerHeight, me.Y);
        float localYaw = controlledPlayer?.Transform.EulerAngles.Y ?? 0f;
'@
        $BridgeText = Replace-ExactlyOnce $BridgeText $oldPosition $newPosition.TrimEnd() 'saved PlayerCharacter position source'

        $oldLocalObject = @'
        GameObject localObject = FindLinkedObject(world, entityId);
        if (localObject == null)
'@
        $newLocalObject = @'
        GameObject? linkedLocalObject = FindLinkedObject(world, entityId);
        if (controlledPlayer is not null && linkedLocalObject is not null &&
            !ReferenceEquals(controlledPlayer, linkedLocalObject))
        {
            // Remove only the old bridge-owned local proxy; preserve the actual player.
            world.Destroy(linkedLocalObject);
            linkedLocalObject = null;
        }

        GameObject? localObject = controlledPlayer ?? linkedLocalObject;
        if (localObject == null)
'@
        $BridgeText = Replace-ExactlyOnce $BridgeText $oldLocalObject $newLocalObject.TrimEnd() 'local player proxy selection'

        $oldLink = '        WorldStreamEntityLink localLink = localObject.GetComponent<WorldStreamEntityLink>();'
        $newLink = @'
        WorldStreamEntityLink? localLink = localObject.GetComponent<WorldStreamEntityLink>();
        if (localLink is null)
        {
            localObject.AddComponent(new WorldStreamEntityLink
            {
                EntityId = entityId,
                Scene = playerScene,
                Kind = "player",
                Archetype = "Cylinder",
                ChunkX = localCell.X,
                ChunkY = localCell.Y,
                OwnerIdentity = net.Identity,
                IsLocalPlayer = true,
                LoadedFromDatabase = false
            });
            localLink = localObject.GetComponent<WorldStreamEntityLink>();
        }
'@
        $BridgeText = Replace-ExactlyOnce $BridgeText $oldLink $newLink.TrimEnd() 'local WorldStreamEntityLink attachment'

        $oldTransform = @'
        localObject.Transform.Position = localPosition;
        localObject.Transform.Scale = new Vector3(PlayerScaleX, PlayerScaleY, PlayerScaleZ);
'@
        $newTransform = @'
        if (controlledPlayer is null)
        {
            localObject.Transform.Position = localPosition;
            localObject.Transform.Scale = new Vector3(PlayerScaleX, PlayerScaleY, PlayerScaleZ);
        }
'@
        $BridgeText = Replace-ExactlyOnce $BridgeText $oldTransform $newTransform.TrimEnd() 'fallback local proxy transform update'

        # Reducers and legacy upsert must carry the controller's actual facing.
        $oldJoinYaw = 'localPosition.Z,' + "`n" + '                        0f);'
        $newJoinYaw = 'localPosition.Z,' + "`n" + '                        localYaw);'
        if ($BridgeText.Contains($oldJoinYaw)) {
            $BridgeText = Replace-ExactlyOnce $BridgeText $oldJoinYaw $newJoinYaw 'JoinWorld yaw argument'
        }

        $oldUpdateYaw = 'localPosition.Z,' + "`n" + '                        0f,' + "`n" + '                        _positionSequence);'
        $newUpdateYaw = 'localPosition.Z,' + "`n" + '                        localYaw,' + "`n" + '                        _positionSequence);'
        if ($BridgeText.Contains($oldUpdateYaw)) {
            $BridgeText = Replace-ExactlyOnce $BridgeText $oldUpdateYaw $newUpdateYaw 'UpdateMyPosition yaw argument'
        }

        $oldLegacyYaw = 'localPosition.Z,' + "`n" + '                0f,' + "`n" + '                BuildPlayerStateJson());'
        $newLegacyYaw = 'localPosition.Z,' + "`n" + '                localYaw,' + "`n" + '                BuildPlayerStateJson());'
        if ($BridgeText.Contains($oldLegacyYaw)) {
            $BridgeText = Replace-ExactlyOnce $BridgeText $oldLegacyYaw $newLegacyYaw 'legacy WorldEntity yaw argument'
        }

        $helper = @'

    // Scripts are compiled into a separate runtime assembly, so discover the
    // controller by its type name rather than adding a compile-time dependency.
    private static GameObject? FindControlledPlayer(World world)
    {
        return world.Objects.FirstOrDefault(go =>
            !go.Destroyed && go.Active &&
            go.Components.Any(component => string.Equals(
                component.GetType().Name,
                "PlayerController",
                StringComparison.Ordinal)));
    }
'@
        $lastBrace = $BridgeText.LastIndexOf('}')
        if ($lastBrace -lt 0) { throw 'Could not find end of bridge class. No files were written.' }
        $BridgeText = $BridgeText.Insert($lastBrace, $helper)
        $BridgeChanged = $true
    }
    elseif ($BridgeText.Contains('FindControlledPlayer') -or $BridgeText.Contains('PlayerController') -or $BridgeText.Contains('WORLDSTREAM_CONTROLLER_TRANSFORM_LINK')) {
        # A newer bridge version already has controller-transform integration.
    }
    else {
        throw 'Could not safely locate the local-position assignment in the existing bridge. No files were changed.'
    }
}

# -----------------------------------------------------------------------------
# 3. Preserve remote avatars briefly if a streamed-scene/subscription update
# momentarily returns an empty table snapshot. Real stale rows still expire after
# the bridge's existing 45-second lease.
# -----------------------------------------------------------------------------
if (-not $BridgeText.Contains('WORLDSTREAM_REMOTE_PRESENCE_GRACE')) {
    if (-not $BridgeText.Contains('private string _presenceError = "";')) {
        throw 'Could not locate the bridge presence fields for the remote grace cache. No files were changed.'
    }

    $fieldAnchor = '    private string _presenceError = "";'
    $fieldAddition = @'
    private string _presenceError = "";

    // WORLDSTREAM_REMOTE_PRESENCE_GRACE: retain a known remote proxy briefly
    // across transient empty reads while streamed scenes/subscriptions settle.
    private const long RemoteMissingGraceMs = 8_000;
    private readonly Dictionary<string, long> _remoteLastSeenAt = new(StringComparer.Ordinal);
'@
    $BridgeText = Replace-ExactlyOnce $BridgeText $fieldAnchor $fieldAddition.TrimEnd() 'remote presence cache field'

    $worldPlayerAnchor = '            visibleRemoteIds.Add(remoteEntityId);'
    if (-not $BridgeText.Contains($worldPlayerAnchor)) {
        throw 'Could not locate WorldPlayer remote-ID insertion point. No files were changed.'
    }
    $BridgeText = $BridgeText.Replace($worldPlayerAnchor, $worldPlayerAnchor + "`n            _remoteLastSeenAt[remoteEntityId] = now;")

    $legacyAnchor = '            visibleRemoteIds.Add(row.EntityId);'
    if (-not $BridgeText.Contains($legacyAnchor)) {
        throw 'Could not locate legacy WorldEntity remote-ID insertion point. No files were changed.'
    }
    $BridgeText = $BridgeText.Replace($legacyAnchor, $legacyAnchor + "`n            _remoteLastSeenAt[row.EntityId] = now;")

    # The cached-ID logic must be inserted before the existing destroy sweep.
    $destroyAnchor = '        // Remove only remote player proxies owned by this bridge.'
    if (-not $BridgeText.Contains($destroyAnchor)) {
        throw 'Could not locate the remote-player cleanup block. No files were changed.'
    }

    $graceBlock = @'
        // Keep already-seen remote avatars through a short transient empty read.
        // A missing record is not considered an actual disconnect until the grace expires.
        foreach (KeyValuePair<string, long> cached in _remoteLastSeenAt.ToList())
        {
            if (visibleRemoteIds.Contains(cached.Key))
                continue;

            GameObject? existingRemote = FindLinkedObject(world, cached.Key);
            if (now - cached.Value <= RemoteMissingGraceMs &&
                existingRemote is not null && !existingRemote.Destroyed)
            {
                visibleRemoteIds.Add(cached.Key);
            }
            else
            {
                _remoteLastSeenAt.Remove(cached.Key);
            }
        }

        RemotePlayerCount = visibleRemoteIds.Count;

'@
    $BridgeText = $BridgeText.Replace($destroyAnchor, $graceBlock + $destroyAnchor)

    # The previous implementation increments the count inside each data loop.
    # The count must instead reflect the deduplicated set after grace handling.
    $incrementPattern = '(?m)^\s*RemotePlayerCount\+\+;\s*\r?\n'
    $incrementCount = ([regex]::Matches($BridgeText, $incrementPattern)).Count
    if ($incrementCount -gt 0) {
        $BridgeText = [regex]::Replace($BridgeText, $incrementPattern, '')
    }
    $BridgeChanged = $true
}

# Final structural checks before committing files.
if (-not $PlayerText.Contains('WORLDSTREAM_SINGLE_LOCAL_PLAYER_GUARD') -or
    -not $PlayerText.Contains('TryClaimLocalPlayer()')) {
    throw 'PlayerController singleton guard validation failed. No files were written.'
}
if (-not $BridgeText.Contains('WORLDSTREAM_REMOTE_PRESENCE_GRACE') -or
    -not $BridgeText.Contains('_remoteLastSeenAt') -or
    -not $BridgeText.Contains('RemotePlayerCount = visibleRemoteIds.Count;')) {
    throw 'Remote presence grace validation failed. No files were written.'
}

if (-not $BridgeChanged -and -not $PlayerChanged) {
    Write-Host 'The lifecycle repair is already present in both source files.' -ForegroundColor Green
    exit 0
}

$Stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$BackupDir = Join-Path $RepoRoot "Backups\WorldStreamPlayerLifecycleRepair\$Stamp"
New-Item -ItemType Directory -Path $BackupDir -Force | Out-Null
Copy-Item -LiteralPath $BridgePath -Destination (Join-Path $BackupDir 'WorldStreamMultiplayerBridge.cs') -Force
Copy-Item -LiteralPath $PlayerPath -Destination (Join-Path $BackupDir 'PlayerController.cs') -Force

$Installed = $false
try {
    # From this point forward, restore both backups if any write or build step fails.
    $Installed = $true
    if ($BridgeChanged) { Write-Utf8NoBom $BridgePath $BridgeText }
    if ($PlayerChanged) { Write-Utf8NoBom $PlayerPath $PlayerText }

    Write-Host ''
    Write-Host 'RIFTWORLD PLAYER LIFECYCLE REPAIR APPLIED' -ForegroundColor Green
    Write-Host ' - One PlayerController now owns local movement/input/camera per merged World.'
    Write-Host ' - Duplicate saved Player objects loaded from streamed scenes are removed at runtime.'
    Write-Host ' - Multiplayer presence uses the live PlayerController transform and yaw.'
    Write-Host ' - Where the existing bridge used saved RPG coordinates, it now uses the live controller transform and attaches the existing link; newer controller-aware bridge code is preserved.'
    Write-Host ' - Remote player proxies survive transient empty snapshots for 8 seconds.'
    Write-Host ' - Existing RPG character data, social interactions, abilities, NetClient, and generated bindings are untouched.'
    Write-Host "Backup: $BackupDir"
    Write-Host ''

    Push-Location $RepoRoot
    try {
        & dotnet build $ProjectPath --framework net11.0 -p:SharpTfm=net11.0 -p:UseSdkRoslyn=true
        if ($LASTEXITCODE -ne 0) {
            throw "Game3D net11.0 build failed with exit code $LASTEXITCODE."
        }
    }
    finally {
        Pop-Location
    }

    Write-Host ''
    Write-Host 'BUILD SUCCEEDED for net11.0.' -ForegroundColor Green
    Write-Host 'Note: Game3D.csproj excludes Scripts/** from MSBuild. PlayerController is compiled by SharpEngine at game startup, so verify that runtime script compilation succeeds.' -ForegroundColor Yellow
    Write-Host "Backup retained at: $BackupDir"
    Write-Host 'Next: run .\Start-TwoClients.ps1 from your existing WorldStreamSharedSpawnFix folder.'
}
catch {
    if ($Installed) {
        Copy-Item -LiteralPath (Join-Path $BackupDir 'WorldStreamMultiplayerBridge.cs') -Destination $BridgePath -Force
        Copy-Item -LiteralPath (Join-Path $BackupDir 'PlayerController.cs') -Destination $PlayerPath -Force
        Write-Host 'Both source files were restored from backup because installation/build failed.' -ForegroundColor Yellow
    }
    throw
}
