using System;
using System.Linq;
using System.Numerics;
using Raylib_cs;
using SharpEngine.Graphics3D;
using SpacetimeDB.Types;

namespace RiftWorld.Net;

/// <summary>
/// Connects the existing PlayerCharacter rows to persistent WorldStream player
/// entities. The local character's 2D X/Y coordinates are represented in 3D as
/// X/height/Z. Other WorldStream player entities are displayed as simple cylinder
/// proxies until a project-specific character renderer is connected.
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
    private float _lastX = float.NaN;
    private float _lastZ = float.NaN;
    private long _lastPublishAt;

    public int RemotePlayerCount { get; private set; }
    public string Status { get; private set; } = "WAITING FOR MULTIPLAYER";

    public void Tick(World world, NetClient net, string scene)
    {
        if (world == null || net == null || !net.Ready || net.Conn == null)
        {
            Status = "WAITING FOR CONNECTION";
            if (net != null) net.SetWorldStreamOverview(Status, 0);
            return;
        }

        PlayerCharacter? me = net.Me();
        if (me == null)
        {
            Status = "WAITING FOR CHARACTER";
            net.SetWorldStreamOverview(Status, 0);
            return;
        }

        if (string.IsNullOrWhiteSpace(scene))
            scene = "MainScene";

        string entityId = net.WorldStreamPlayerEntityId;
        Vector3 localPosition = new Vector3(me.X, PlayerHeight, me.Y);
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
                Scene = scene,
                Kind = "player",
                Archetype = "Cylinder",
                OwnerIdentity = net.Identity,
                IsLocalPlayer = true,
                LoadedFromDatabase = false
            });
        }

        WorldStreamEntityLink localLink = localObject.GetComponent<WorldStreamEntityLink>();
        if (localLink != null)
        {
            localLink.EntityId = entityId;
            localLink.Scene = scene;
            localLink.Kind = "player";
            localLink.Archetype = "Cylinder";
            localLink.OwnerIdentity = net.Identity;
            localLink.IsLocalPlayer = true;
        }

        localObject.Transform.Position = localPosition;
        localObject.Transform.Scale = new Vector3(PlayerScaleX, PlayerScaleY, PlayerScaleZ);

        long now = Environment.TickCount64;
        bool identityChanged = !string.Equals(_lastIdentity, net.Identity, StringComparison.Ordinal);
        bool sceneChanged = !string.Equals(_lastScene, scene, StringComparison.Ordinal);
        bool positionChanged = float.IsNaN(_lastX) ||
            Math.Abs(localPosition.X - _lastX) > 0.01f ||
            Math.Abs(localPosition.Z - _lastZ) > 0.01f;

        if (identityChanged || sceneChanged || positionChanged || now - _lastPublishAt >= PublishIntervalMs)
        {
            string stateJson = BuildPlayerStateJson();
            bool queued = net.SaveMyWorldStreamPlayer(
                entityId,
                scene,
                0,
                0,
                localPosition.X,
                localPosition.Y,
                localPosition.Z,
                0f,
                stateJson);

            if (queued)
            {
                _lastIdentity = net.Identity;
                _lastScene = scene;
                _lastX = localPosition.X;
                _lastZ = localPosition.Z;
                _lastPublishAt = now;
            }
        }

        RemotePlayerCount = 0;
        foreach (var row in net.Conn.Db.@WorldStream.WorldEntity.Iter())
        {
            if (!string.Equals(row.Kind, "player", StringComparison.OrdinalIgnoreCase))
                continue;
            if (!string.Equals(row.Scene, scene, StringComparison.OrdinalIgnoreCase))
                continue;
            if (string.Equals(row.EntityId, entityId, StringComparison.Ordinal))
                continue;

            GameObject remote = FindLinkedObject(world, row.EntityId);
            if (remote == null)
            {
                remote = world.CreatePrimitive(
                    "Cylinder",
                    new Color(205, 145, 70, 255),
                    new Vector3(row.X, row.Y, row.Z));
                remote.Name = "Remote Player - " + row.EntityId;
                remote.Transform.Scale = new Vector3(PlayerScaleX, PlayerScaleY, PlayerScaleZ);
                remote.AddComponent(new WorldStreamEntityLink
                {
                    EntityId = row.EntityId,
                    Scene = row.Scene,
                    Kind = row.Kind,
                    Archetype = row.Archetype,
                    ChunkX = row.ChunkX,
                    ChunkY = row.ChunkY,
                    OwnerIdentity = row.Owner.ToString(),
                    IsLocalPlayer = false,
                    LoadedFromDatabase = true
                });
            }

            WorldStreamEntityLink remoteLink = remote.GetComponent<WorldStreamEntityLink>();
            if (remoteLink != null)
            {
                remoteLink.EntityId = row.EntityId;
                remoteLink.Scene = row.Scene;
                remoteLink.Kind = row.Kind;
                remoteLink.Archetype = row.Archetype;
                remoteLink.ChunkX = row.ChunkX;
                remoteLink.ChunkY = row.ChunkY;
                remoteLink.OwnerIdentity = row.Owner.ToString();
                remoteLink.IsLocalPlayer = false;
                remoteLink.LoadedFromDatabase = true;
            }

            remote.Transform.Position = new Vector3(row.X, row.Y, row.Z);
            remote.Transform.EulerAngles = new Vector3(0f, row.Yaw, 0f);
            remote.Transform.Scale = new Vector3(PlayerScaleX, PlayerScaleY, PlayerScaleZ);
            RemotePlayerCount++;
        }

        Status = "SYNC ACTIVE";
        net.SetWorldStreamOverview(Status, RemotePlayerCount);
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
