using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;
using SharpEngine.Graphics3D;
using SpacetimeDB;
using SpacetimeDB.Types;

namespace RiftWorld.Net;

/// <summary>
/// Connects RiftWorld characters to the dedicated WorldStream.WorldPlayer table.
/// Uses identity as the stable player key, recovers after automatic reconnects,
/// and ignores old presence rows so disconnected players do not remain visible.
/// The older WorldEntity upsert remains enabled for backwards compatibility.
/// </summary>
public sealed class WorldStreamMultiplayerBridge
{
    private const float PlayerHeight = 0.9f;
    private const float PlayerScaleX = 0.6f;
    private const float PlayerScaleY = 1.8f;
    private const float PlayerScaleZ = 0.6f;
    private const long PublishIntervalMs = 500;

    // Presence rows are refreshed every PublishIntervalMs. A 45-second lease
    // tolerates reconnect/backoff delays while bounding stale remote avatars.
    private const long PresenceTimeoutMs = 45_000;
    private const long MaximumFutureClockSkewMs = 5_000;

    private string _lastIdentity = "";
    private string _lastScene = "";
    private int _lastChunkX = int.MinValue;
    private int _lastChunkY = int.MinValue;
    private float _lastX = float.NaN;
    private float _lastZ = float.NaN;
    private long _lastPublishAt;

    private string _joinedIdentity = "";
    // RIFTWORLD_PERSISTED_WORLDPLAYER_RESTORE_V1
    private string _restoredIdentity = "";
    private ulong _positionSequence;
    private int _lastConnectionEpoch = int.MinValue;
    private int _lastReportedRemoteCount = -1;
    private string _presenceError = "";

    // WORLDSTREAM_REMOTE_PRESENCE_GRACE: retain a known remote proxy briefly
    // across transient empty reads while streamed scenes/subscriptions settle.
    private const long RemoteMissingGraceMs = 8_000;
    private readonly Dictionary<string, long> _remoteLastSeenAt = new(StringComparer.Ordinal);

    public int RemotePlayerCount { get; private set; }
    public string Status { get; private set; } = "WAITING FOR MULTIPLAYER";

    public void Tick(World world, NetClient net, string scene)
    {
        if (world == null || net == null || !net.Ready || net.Conn == null)
        {
            // The next successful session must issue JoinWorld again. This matters
            // when SpacetimeDB reconnects with the same Identity after a row was
            // removed by server lifecycle cleanup.
            ResetPresenceSession();
            Status = "WAITING FOR CONNECTION";
            RemotePlayerCount = 0;
            if (net != null) net.SetWorldStreamOverview(Status, 0);
            return;
        }

        if (_lastConnectionEpoch != net.ConnectionEpoch)
        {
            ResetPresenceSession();
            _lastConnectionEpoch = net.ConnectionEpoch;
            Console.WriteLine("[WORLD PLAYER] Session changed; rejoining world presence.");
        }

        PlayerCharacter? me = net.Me();
        if (me == null)
        {
            Status = "WAITING FOR CHARACTER";
            RemotePlayerCount = 0;
            net.SetWorldStreamOverview(Status, 0);
            return;
        }

        string anchorScene = string.IsNullOrWhiteSpace(scene) ? "MainScene" : scene;
        string entityId = net.WorldStreamPlayerEntityId;

        // Use the actual locally controlled Player object when the project's
        // PlayerController script has created it. The script is compiled at
        // runtime, so detect it by component type name rather than a compile-time
        // PlayerController reference. Falling back to the saved RPG coordinates
        // preserves compatibility with scenes that do not have that controller.
        GameObject? controlledPlayer = world.Objects.FirstOrDefault(go =>
            !go.Destroyed &&
            string.Equals(go.Name, "Player", StringComparison.OrdinalIgnoreCase) &&
            go.Components.Any(component =>
                string.Equals(component.GetType().Name, "PlayerController", StringComparison.Ordinal)));

        // RIFTWORLD_PERSISTED_WORLDPLAYER_RESTORE_V1
        // Read the durable row BEFORE JoinWorld. The old code joined with the
        // scene-authored spawn transform and could overwrite the last saved position.
        var savedPlayer = net.Conn.Db.@WorldStream.WorldPlayer.Iter()
            .FirstOrDefault(row => string.Equals(row.Identity.ToString(), net.Identity, StringComparison.OrdinalIgnoreCase));
        bool hasSavedPlayerPosition = savedPlayer is not null &&
            IsValidSavedPosition(savedPlayer.X, savedPlayer.Y, savedPlayer.Z, savedPlayer.Yaw);

        if (!string.Equals(_restoredIdentity, net.Identity, StringComparison.OrdinalIgnoreCase))
        {
            if (hasSavedPlayerPosition)
            {
                // Resume after the last server-accepted sequence so the next update
                // is newer than the row already stored by SpacetimeDB.
                _positionSequence = savedPlayer!.Sequence;
                if (controlledPlayer is not null)
                {
                    RestoreControlledPlayer(controlledPlayer,
                        new Vector3(savedPlayer.X, savedPlayer.Y, savedPlayer.Z), savedPlayer.Yaw);
                    _restoredIdentity = net.Identity;
                    Console.WriteLine($"[WORLD PLAYER] Restored saved position for {me.Name}: scene={savedPlayer.Scene} pos=({savedPlayer.X:0.00},{savedPlayer.Y:0.00},{savedPlayer.Z:0.00}) sequence={savedPlayer.Sequence}");
                }
                // If PlayerController has not spawned yet, keep the saved transform
                // for the bridge proxy and retry the real controller restore next tick.
            }
            else
            {
                // No saved row means this is a first-time/new player (or a legacy
                // record that has no 3D position). Keep the authored/shared spawn.
                _restoredIdentity = net.Identity;
                Console.WriteLine("[WORLD PLAYER] No saved 3D position found; using the configured spawn.");
            }
        }

        Vector3 localPosition = controlledPlayer?.Transform.Position
            ?? (hasSavedPlayerPosition
                ? new Vector3(savedPlayer!.X, savedPlayer.Y, savedPlayer.Z)
                : (IsSharedSpawnEnabled()
                    ? GetSharedSpawnPosition()
                    : new Vector3(me.X, PlayerHeight, me.Y)));
        float localYaw = controlledPlayer?.Transform.EulerAngles.Y
            ?? (hasSavedPlayerPosition ? savedPlayer!.Yaw : 0f);

        // Use the same coordinate grid as WorldStreamer. When streaming is not
        // active yet, resolve the open scene's stored WorldMap cell instead.
        (int X, int Y) localCell = world.Streamer.Active
            ? world.Streamer.CellAt(localPosition)
            : WorldLayout.Of(anchorScene) is { } anchorChunk
                ? (anchorChunk.X, anchorChunk.Y)
                : (0, 0);

        string playerScene = WorldLayout.At(localCell.X, localCell.Y)?.Scene
            ?? world.Streamer.CurrentChunk
            ?? anchorScene;

        GameObject? oldLocalProxy = FindLinkedObject(world, entityId);
        GameObject? localObject = controlledPlayer ?? oldLocalProxy;
        bool usingControllerObject = controlledPlayer != null;

        if (localObject is null)
        {
            localObject = world.CreatePrimitive(
                "Cylinder",
                new Color(70, 155, 245, 255),
                localPosition);
            localObject.Name = "Local Player - " + me.Name;
            localObject.Transform.Scale = new Vector3(PlayerScaleX, PlayerScaleY, PlayerScaleZ);
        }

        // When the real PlayerController object becomes available, retire only
        // the bridge-created proxy for this same local identity. This avoids two
        // local avatars and attaches networking to the object the user moves.
        if (usingControllerObject && oldLocalProxy != null && !ReferenceEquals(oldLocalProxy, localObject))
            world.Destroy(oldLocalProxy);

        if (localObject.GetComponent<WorldStreamEntityLink>() == null)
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
        }

        WorldStreamEntityLink? localLink = localObject.GetComponent<WorldStreamEntityLink>();
        if (localLink != null)
        {
            localLink.EntityId = entityId;
            localLink.Scene = playerScene;
            localLink.Kind = "player";
            localLink.Archetype = "Cylinder";
            localLink.ChunkX = localCell.X;
            localLink.ChunkY = localCell.Y;
            localLink.OwnerIdentity = net.Identity;
            localLink.IsLocalPlayer = true;
        }

        // Do not overwrite the authored PlayerController scale. Only the
        // compatibility proxy created above needs the bridge's cylinder scale.
        localObject.Transform.Position = localPosition;
        if (!usingControllerObject)
        {
            localObject.Transform.Scale = new Vector3(PlayerScaleX, PlayerScaleY, PlayerScaleZ);
            localObject.Transform.EulerAngles = new Vector3(0f, localYaw, 0f);
        }

        long now = Environment.TickCount64;
        bool identityChanged = !string.Equals(_lastIdentity, net.Identity, StringComparison.Ordinal);
        bool sceneChanged = !string.Equals(_lastScene, playerScene, StringComparison.OrdinalIgnoreCase);
        bool chunkChanged = _lastChunkX != localCell.X || _lastChunkY != localCell.Y;
        bool positionChanged = float.IsNaN(_lastX)
            || Math.Abs(localPosition.X - _lastX) > 0.05f
            || Math.Abs(localPosition.Z - _lastZ) > 0.05f;
        bool publishDue = identityChanged || sceneChanged || chunkChanged || positionChanged
            || now - _lastPublishAt >= PublishIntervalMs;

        if (publishDue)
        {
            string displayName = string.IsNullOrWhiteSpace(me.Name) ? NetClient.PlayerName : me.Name;
            bool presenceQueued = false;

            // Canonical player presence: one WorldPlayer row per SpacetimeDB identity.
            try
            {
                if (!string.Equals(_joinedIdentity, net.Identity, StringComparison.OrdinalIgnoreCase))
                {
                    var joinResult = global::Game3D.RiftWorldCommandBus.Dispatch(
                        new global::Game3D.WorldStreamJoinWorldCommand(
                            displayName, playerScene, localCell.X, localCell.Y,
                            localPosition.X, localPosition.Y, localPosition.Z, localYaw));
                    if (!joinResult.Accepted)
                        throw new InvalidOperationException(joinResult.Message);

                    _joinedIdentity = net.Identity;
                    // Sequence was restored from the persisted WorldPlayer row when available; new players start at zero.
                    Console.WriteLine($"[WORLD PLAYER] Join requested: {displayName} | scene={playerScene} | chunk=({localCell.X},{localCell.Y}) | identity={net.Identity}");
                }
                else
                {
                    _positionSequence++;
                    var updateResult = global::Game3D.RiftWorldCommandBus.Dispatch(
                        new global::Game3D.WorldStreamUpdatePositionCommand(
                            playerScene, localCell.X, localCell.Y,
                            localPosition.X, localPosition.Y, localPosition.Z, localYaw, _positionSequence));
                    if (!updateResult.Accepted)
                        throw new InvalidOperationException(updateResult.Message);
                }

                presenceQueued = true;
                _presenceError = "";
            }
            catch (Exception ex)
            {
                _presenceError = ex.Message;
                Console.Error.WriteLine("[WORLD PLAYER] Presence reducer error: " + ex);
                _joinedIdentity = ""; // retry JoinWorld on the next publish interval
            }

            // Preserve the existing WorldEntity upsert path for older clients and
            // generic entity tooling. The chunk coordinates are now real, not 0,0.
            bool legacyQueued = net.SaveMyWorldStreamPlayer(
                entityId,
                playerScene,
                localCell.X,
                localCell.Y,
                localPosition.X,
                localPosition.Y,
                localPosition.Z,
                localYaw,
                BuildPlayerStateJson());

            if (presenceQueued || legacyQueued)
            {
                _lastIdentity = net.Identity;
                _lastScene = playerScene;
                _lastChunkX = localCell.X;
                _lastChunkY = localCell.Y;
                _lastX = localPosition.X;
                _lastZ = localPosition.Z;
                _lastPublishAt = now;
            }
        }

        int visibilityRadius = Math.Max(1, world.Streamer.Radius);
        long nowUnixMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        var visibleRemoteIds = new HashSet<string>(StringComparer.Ordinal);
        var worldPlayerIdentities = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var seenRemoteIdentities = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        RemotePlayerCount = 0;

        // Preferred path: dedicated WorldStream.WorldPlayer records. The primary
        // key is Identity, so count/render each identity at most once.
        foreach (var row in net.Conn.Db.@WorldStream.WorldPlayer.Iter())
        {
            if (!IsFresh(row.UpdatedAt, nowUnixMs))
                continue;

            string ownerIdentity = row.Identity.ToString();
            if (string.IsNullOrWhiteSpace(ownerIdentity))
                continue;

            worldPlayerIdentities.Add(ownerIdentity);

            if (string.Equals(ownerIdentity, net.Identity, StringComparison.OrdinalIgnoreCase))
                continue;
            if (!seenRemoteIdentities.Add(ownerIdentity))
                continue;
            if (!IsVisibleChunk(row.ChunkX, row.ChunkY, row.Scene, localCell.X, localCell.Y, visibilityRadius, world))
                continue;

            string remoteEntityId = EntityIdForIdentity(ownerIdentity);
            if (string.IsNullOrWhiteSpace(remoteEntityId))
                continue;

            visibleRemoteIds.Add(remoteEntityId);
            _remoteLastSeenAt[remoteEntityId] = now;
            UpsertRemotePlayer(
                world,
                remoteEntityId,
                string.IsNullOrWhiteSpace(row.DisplayName) ? "Remote Player" : row.DisplayName,
                row.Scene,
                row.ChunkX,
                row.ChunkY,
                ownerIdentity,
                new Vector3(row.X, row.Y, row.Z),
                row.Yaw);
        }

        // Compatibility fallback for clients that still publish player records
        // only to WorldEntity. Ignore an identity already represented by a fresh
        // WorldPlayer row, and deduplicate legacy rows by owner identity (not name).
        foreach (var row in net.Conn.Db.@WorldStream.WorldEntity.Iter())
        {
            if (!string.Equals(row.Kind, "player", StringComparison.OrdinalIgnoreCase))
                continue;
            if (!IsFresh(row.UpdatedAt, nowUnixMs))
                continue;
            if (string.Equals(row.EntityId, entityId, StringComparison.Ordinal))
                continue;

            string ownerIdentity = row.Owner.ToString();
            if (string.IsNullOrWhiteSpace(ownerIdentity))
                continue;
            if (string.Equals(ownerIdentity, net.Identity, StringComparison.OrdinalIgnoreCase))
                continue;
            if (worldPlayerIdentities.Contains(ownerIdentity))
                continue;
            if (!seenRemoteIdentities.Add(ownerIdentity))
                continue;
            if (!IsVisibleChunk(row.ChunkX, row.ChunkY, row.Scene, localCell.X, localCell.Y, visibilityRadius, world))
                continue;

            visibleRemoteIds.Add(row.EntityId);
            _remoteLastSeenAt[row.EntityId] = now;
            UpsertRemotePlayer(
                world,
                row.EntityId,
                "Remote Player - " + row.EntityId,
                row.Scene,
                row.ChunkX,
                row.ChunkY,
                ownerIdentity,
                new Vector3(row.X, row.Y, row.Z),
                row.Yaw);
        }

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
        // Remove only remote player proxies owned by this bridge. Do not touch
        // local avatars or any other streamed entity type. Expired presence rows
        // naturally disappear from visibleRemoteIds and their old proxies are removed.
        foreach (GameObject go in world.Objects.ToList())
        {
            if (go.Destroyed) continue;
            WorldStreamEntityLink? link = go.GetComponent<WorldStreamEntityLink>();
            if (link == null || link.IsLocalPlayer
                || !string.Equals(link.Kind, "player", StringComparison.OrdinalIgnoreCase))
                continue;
            if (!visibleRemoteIds.Contains(link.EntityId))
                world.Destroy(go);
        }

        if (RemotePlayerCount != _lastReportedRemoteCount)
        {
            Console.WriteLine($"[WORLD PLAYER] Visible remote players: {RemotePlayerCount}");
            _lastReportedRemoteCount = RemotePlayerCount;
        }

        Status = string.IsNullOrWhiteSpace(_presenceError) ? "SYNC ACTIVE" : "SYNC ACTIVE - " + _presenceError;
        net.SetWorldStreamOverview(Status, RemotePlayerCount);
    }

    // RIFTWORLD_PERSISTED_WORLDPLAYER_RESTORE_V1
    private static bool IsValidSavedPosition(float x, float y, float z, float yaw) =>
        float.IsFinite(x) && float.IsFinite(y) && float.IsFinite(z) && float.IsFinite(yaw) &&
        Math.Abs(x) <= 1_000_000f && Math.Abs(y) <= 1_000_000f && Math.Abs(z) <= 1_000_000f;

    private static void RestoreControlledPlayer(GameObject controlledPlayer, Vector3 position, float yaw)
    {
        object? controller = controlledPlayer.Components.FirstOrDefault(component =>
            string.Equals(component.GetType().Name, "PlayerController", StringComparison.Ordinal));

        if (controller is not null)
        {
            var restore = controller.GetType().GetMethod(
                "RestoreSavedWorldPosition",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public,
                binder: null,
                types: new[] { typeof(Vector3), typeof(float) },
                modifiers: null);
            if (restore is not null)
            {
                try
                {
                    restore.Invoke(controller, new object[] { position, yaw });
                    return;
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine("[WORLD PLAYER] Controller restore method failed; applying transform fallback: " + ex.GetBaseException().Message);
                }
            }
        }

        // Compatibility fallback for a player script version without the helper.
        controlledPlayer.Transform.Position = position;
        var angles = controlledPlayer.Transform.EulerAngles;
        angles.Y = yaw;
        controlledPlayer.Transform.EulerAngles = angles;
    }

    private static bool IsSharedSpawnEnabled() =>
        string.Equals(
            Environment.GetEnvironmentVariable("RIFTWORLD_SHARED_SPAWN"),
            "1",
            StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Fallback spawn when a scene has not created its PlayerController object yet.
    /// Client profiles A-E receive stable offsets in the same small spawn area.
    /// </summary>
    private static Vector3 GetSharedSpawnPosition()
    {
        int slot = 0;
        foreach (char character in NetClient.Profile)
            slot = (slot * 31 + char.ToUpperInvariant(character)) % 5;

        return new Vector3(slot * 1.5f, PlayerHeight, -4f);
    }

    private void ResetPresenceSession()
    {
        _joinedIdentity = "";
        _restoredIdentity = "";
        _positionSequence = 0;
        _lastIdentity = "";
        _lastScene = "";
        _lastChunkX = int.MinValue;
        _lastChunkY = int.MinValue;
        _lastX = float.NaN;
        _lastZ = float.NaN;
        _lastPublishAt = 0;
        _presenceError = "";
    }

    private static bool IsFresh(SpacetimeDB.Timestamp updatedAt, long nowUnixMs)
    {
        long updatedAtMs = updatedAt.MicrosecondsSinceUnixEpoch / 1_000L;
        if (updatedAtMs <= 0)
            return false;

        long ageMs = nowUnixMs - updatedAtMs;
        return ageMs <= PresenceTimeoutMs && ageMs >= -MaximumFutureClockSkewMs;
    }

    private static bool IsVisibleChunk(
        int remoteX,
        int remoteY,
        string remoteScene,
        int localX,
        int localY,
        int radius,
        World world)
    {
        int distance = Math.Max(Math.Abs(remoteX - localX), Math.Abs(remoteY - localY));
        bool nearby = distance <= radius;
        bool merged = !string.IsNullOrWhiteSpace(remoteScene) && world.Streamer.IsMerged(remoteScene);
        return nearby || merged;
    }

    private static void UpsertRemotePlayer(
        World world,
        string entityId,
        string displayName,
        string scene,
        int chunkX,
        int chunkY,
        string ownerIdentity,
        Vector3 position,
        float yaw)
    {
        GameObject? remote = FindLinkedObject(world, entityId);
        if (remote is null)
        {
            remote = world.CreatePrimitive(
                "Cylinder",
                new Color(205, 145, 70, 255),
                position);
            remote.Name = displayName;
            remote.Transform.Scale = new Vector3(PlayerScaleX, PlayerScaleY, PlayerScaleZ);
            remote.AddComponent(new WorldStreamEntityLink
            {
                EntityId = entityId,
                Scene = scene,
                Kind = "player",
                Archetype = "Cylinder",
                ChunkX = chunkX,
                ChunkY = chunkY,
                OwnerIdentity = ownerIdentity,
                IsLocalPlayer = false,
                LoadedFromDatabase = true
            });
        }

        if (remote is null)
            throw new InvalidOperationException("Failed to create the remote player proxy.");

        WorldStreamEntityLink? remoteLink = remote.GetComponent<WorldStreamEntityLink>();
        if (remoteLink != null)
        {
            remoteLink.EntityId = entityId;
            remoteLink.Scene = scene;
            remoteLink.Kind = "player";
            remoteLink.Archetype = "Cylinder";
            remoteLink.ChunkX = chunkX;
            remoteLink.ChunkY = chunkY;
            remoteLink.OwnerIdentity = ownerIdentity;
            remoteLink.IsLocalPlayer = false;
            remoteLink.LoadedFromDatabase = true;
        }

        remote.Name = displayName;
        remote.Transform.Position = position;
        remote.Transform.EulerAngles = new Vector3(0f, yaw, 0f);
        remote.Transform.Scale = new Vector3(PlayerScaleX, PlayerScaleY, PlayerScaleZ);
    }

    private static string EntityIdForIdentity(string identity)
    {
        string stableIdentity = identity
            .Replace("0x", "", StringComparison.OrdinalIgnoreCase)
            .ToLowerInvariant();
        return stableIdentity.Length == 0 ? "" : "player-" + stableIdentity;
    }

    private static GameObject? FindLinkedObject(World world, string entityId)
    {
        return world.Objects.FirstOrDefault(go =>
        {
            if (go.Destroyed) return false;
            WorldStreamEntityLink? link = go.GetComponent<WorldStreamEntityLink>();
            return link != null && string.Equals(link.EntityId, entityId, StringComparison.Ordinal);
        });
    }

    private static string BuildPlayerStateJson()
    {
        return "{\"source\":\"riftworld.multiplayer\",\"sharpEngineTransform\":{" +
            "\"rotation\":{\"x\":0,\"y\":0,\"z\":0}," +
            "\"scale\":{\"x\":" + PlayerScaleX.ToString(System.Globalization.CultureInfo.InvariantCulture) +
            ",\"y\":" + PlayerScaleY.ToString(System.Globalization.CultureInfo.InvariantCulture) +
            ",\"z\":" + PlayerScaleZ.ToString(System.Globalization.CultureInfo.InvariantCulture) + "}}}";
    }
}
