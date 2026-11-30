using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;
using SharpEngine.Graphics3D;
using SpacetimeDB.Types;

namespace RiftWorld.Net;

/// <summary>
/// Connects RiftWorld characters to the dedicated WorldStream.WorldPlayer table.
/// Player visibility is based on WorldMap chunk coordinates, not exact scene-name
/// equality, so players in adjacent streamed scenes can see one another.
/// The older WorldEntity player upsert remains enabled for backwards compatibility.
/// </summary>
public sealed class WorldStreamMultiplayerBridge
{
    private const float PlayerHeight = 0.9f;
    private const float PlayerScaleX = 0.6f;
    private const float PlayerScaleY = 1.8f;
    private const float PlayerScaleZ = 0.6f;
    private const long PublishIntervalMs = 500;

    private string _lastIdentity = "";
    private string _lastScene = "";
    private int _lastChunkX = int.MinValue;
    private int _lastChunkY = int.MinValue;
    private float _lastX = float.NaN;
    private float _lastZ = float.NaN;
    private long _lastPublishAt;

    private string _joinedIdentity = "";
    private ulong _positionSequence;
    private int _lastReportedRemoteCount = -1;
    private string _presenceError = "";

    public int RemotePlayerCount { get; private set; }
    public string Status { get; private set; } = "WAITING FOR MULTIPLAYER";

    public void Tick(World world, NetClient net, string scene)
    {
        if (world == null || net == null || !net.Ready || net.Conn == null)
        {
            Status = "WAITING FOR CONNECTION";
            RemotePlayerCount = 0;
            if (net != null) net.SetWorldStreamOverview(Status, 0);
            return;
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
        Vector3 localPosition = new Vector3(me.X, PlayerHeight, me.Y);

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

        GameObject localObject = FindLinkedObject(world, entityId);
        if (localObject == null)
        {
            localObject = world.CreatePrimitive(
                "Cylinder",
                new Color(70, 155, 245, 255),
                localPosition);
            localObject.Name = "Local Player - " + me.Name;
            localObject.Transform.Scale = new Vector3(PlayerScaleX, PlayerScaleY, PlayerScaleZ);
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

        WorldStreamEntityLink localLink = localObject.GetComponent<WorldStreamEntityLink>();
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

        localObject.Transform.Position = localPosition;
        localObject.Transform.Scale = new Vector3(PlayerScaleX, PlayerScaleY, PlayerScaleZ);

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
            // These generated bindings already exist locally; this script does not
            // modify or publish the database module.
            try
            {
                if (!string.Equals(_joinedIdentity, net.Identity, StringComparison.OrdinalIgnoreCase))
                {
                    net.Conn.Reducers.@WorldStream.JoinWorld(
                        displayName,
                        playerScene,
                        localCell.X,
                        localCell.Y,
                        localPosition.X,
                        localPosition.Y,
                        localPosition.Z,
                        0f);

                    _joinedIdentity = net.Identity;
                    _positionSequence = 0;
                    Console.WriteLine($"[WORLD PLAYER] Join requested: {displayName} | scene={playerScene} | chunk=({localCell.X},{localCell.Y}) | identity={net.Identity}");
                }
                else
                {
                    _positionSequence++;
                    net.Conn.Reducers.@WorldStream.UpdateMyPosition(
                        playerScene,
                        localCell.X,
                        localCell.Y,
                        localPosition.X,
                        localPosition.Y,
                        localPosition.Z,
                        0f,
                        _positionSequence);
                }

                presenceQueued = true;
                _presenceError = "";
            }
            catch (Exception ex)
            {
                _presenceError = ex.Message;
                Console.Error.WriteLine("[WORLD PLAYER] Presence reducer error: " + ex);
                if (string.Equals(_joinedIdentity, net.Identity, StringComparison.OrdinalIgnoreCase))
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
                0f,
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
        var visibleRemoteIds = new HashSet<string>(StringComparer.Ordinal);
        var worldPlayerEntityIds = new HashSet<string>(StringComparer.Ordinal);
        RemotePlayerCount = 0;

        // Preferred path: dedicated WorldStream.WorldPlayer records.
        // Remember all identities, including far-away ones, so an old WorldEntity
        // row cannot accidentally re-show a player outside the visibility radius.
        foreach (var row in net.Conn.Db.@WorldStream.WorldPlayer.Iter())
        {
            string ownerIdentity = row.Identity.ToString();
            string remoteEntityId = EntityIdForIdentity(ownerIdentity);
            if (!string.IsNullOrWhiteSpace(remoteEntityId))
                worldPlayerEntityIds.Add(remoteEntityId);

            if (string.Equals(ownerIdentity, net.Identity, StringComparison.OrdinalIgnoreCase))
                continue;
            if (!IsVisibleChunk(row.ChunkX, row.ChunkY, row.Scene, localCell.X, localCell.Y, visibilityRadius, world))
                continue;

            visibleRemoteIds.Add(remoteEntityId);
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
            RemotePlayerCount++;
        }

        // Compatibility fallback for clients that still publish player records
        // only to WorldEntity. The dedicated WorldPlayer record wins on duplicates.
        foreach (var row in net.Conn.Db.@WorldStream.WorldEntity.Iter())
        {
            if (!string.Equals(row.Kind, "player", StringComparison.OrdinalIgnoreCase))
                continue;
            if (string.Equals(row.EntityId, entityId, StringComparison.Ordinal))
                continue;
            if (visibleRemoteIds.Contains(row.EntityId) || worldPlayerEntityIds.Contains(row.EntityId))
                continue;
            if (!IsVisibleChunk(row.ChunkX, row.ChunkY, row.Scene, localCell.X, localCell.Y, visibilityRadius, world))
                continue;

            string ownerIdentity = row.Owner.ToString();
            if (string.Equals(ownerIdentity, net.Identity, StringComparison.OrdinalIgnoreCase))
                continue;

            visibleRemoteIds.Add(row.EntityId);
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
            RemotePlayerCount++;
        }

        // Remove only remote player proxies owned by this bridge. Do not touch
        // local avatars or any other streamed entity type.
        foreach (GameObject go in world.Objects.ToList())
        {
            if (go.Destroyed) continue;
            WorldStreamEntityLink link = go.GetComponent<WorldStreamEntityLink>();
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
        GameObject remote = FindLinkedObject(world, entityId);
        if (remote == null)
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

        WorldStreamEntityLink remoteLink = remote.GetComponent<WorldStreamEntityLink>();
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

    private static GameObject FindLinkedObject(World world, string entityId)
    {
        return world.Objects.FirstOrDefault(go =>
        {
            if (go.Destroyed) return false;
            WorldStreamEntityLink link = go.GetComponent<WorldStreamEntityLink>();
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