#nullable enable
// RIFTWORLD_PLOT_AI_NPC_SCENE_SYNC_V1
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using RiftWorld.WorldPlots;
using RiftWorld.WorldPlots.Runtime;
using SharpEngine.Graphics3D;
using SpacetimeDB;
using SpacetimeDB.Types;

namespace Game3D;

/// <summary>
/// Renders replicated plot NPCs as simple native SharpEngine character placeholders.
/// All authoritative NPC positions/decisions come from SpacetimeDB; this class only
/// interpolates snapshots and creates/removes client-side visual primitives.
/// It reuses the existing WorldPlotsGame3DIntegration tick and shared DbConnection.
/// </summary>
public static class RiftWorldPlotAiNpcSceneSync
{
    private const string BodyKind = "plot_ai_npc_body";
    private const string HeadKind = "plot_ai_npc_head";
    private const long SnapshotRefreshMilliseconds = 100;
    private const long RenderRefreshMilliseconds = 16;
    private const float InterpolationMilliseconds = 330f;

    private sealed class NpcAnimation
    {
        public bool Initialized;
        public ulong StepCounter;
        public long StartedAt;
        public Vector3 From;
        public Vector3 To;
        public Vector3 Current;
        public float Yaw;
    }

    private static readonly Dictionary<string, NpcAnimation> Animations = new(StringComparer.Ordinal);
    private static Dictionary<string, WorldPlotParcel> _plots = new(StringComparer.Ordinal);
    private static Dictionary<string, WorldPlotAiNavmesh> _navmeshes = new(StringComparer.Ordinal);
    private static Dictionary<string, WorldPlotAiNpc> _npcs = new(StringComparer.Ordinal);
    private static long _lastSnapshotRefresh;
    private static long _lastRenderRefresh;
    private static World? _lastWorld;
    private static DbConnection? _lastConnection;

    public static void Tick(World world, DbConnection connection, string? activeScene = null)
    {
        if (world is null || connection is null) return;
        long now = Environment.TickCount64;

        if (!ReferenceEquals(_lastWorld, world) || !ReferenceEquals(_lastConnection, connection))
        {
            _lastWorld = world;
            _lastConnection = connection;
            _lastSnapshotRefresh = 0;
            _lastRenderRefresh = 0;
            Animations.Clear();
            _plots.Clear();
            _navmeshes.Clear();
            _npcs.Clear();
        }

        if (now - _lastSnapshotRefresh >= SnapshotRefreshMilliseconds)
        {
            _plots = connection.Db.WorldPlotParcel.Iter().ToDictionary(row => row.PlotId, StringComparer.Ordinal);
            _navmeshes = connection.Db.WorldPlotAiNavmesh.Iter().ToDictionary(row => row.PlotId, StringComparer.Ordinal);
            _npcs = connection.Db.WorldPlotAiNpc.Iter().ToDictionary(row => row.NpcId, StringComparer.Ordinal);
            _lastSnapshotRefresh = now;
        }

        if (now - _lastRenderRefresh < RenderRefreshMilliseconds) return;
        _lastRenderRefresh = now;

        var loadedScenes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(world.Streamer.AnchorScene)) loadedScenes.Add(world.Streamer.AnchorScene);
        if (!string.IsNullOrWhiteSpace(world.Streamer.CurrentChunk)) loadedScenes.Add(world.Streamer.CurrentChunk);
        if (!string.IsNullOrWhiteSpace(activeScene)) loadedScenes.Add(activeScene.Trim());
        foreach (string scene in world.Streamer.LoadedScenes)
            if (!string.IsNullOrWhiteSpace(scene)) loadedScenes.Add(scene);

        var visibleParts = new HashSet<string>(StringComparer.Ordinal);
        foreach (WorldPlotAiNpc npc in _npcs.Values)
        {
            if (!_plots.TryGetValue(npc.PlotId, out WorldPlotParcel plot) ||
                !_navmeshes.TryGetValue(npc.PlotId, out WorldPlotAiNavmesh navmesh) ||
                !plot.Owned || plot.Owner != npc.Owner ||
                !loadedScenes.Contains(plot.SceneId))
                continue;

            Vector3 sceneOffset = Vector3.Zero;
            int chunkX = 0;
            int chunkY = 0;
            if (WorldLayout.Of(plot.SceneId) is { } layout)
            {
                chunkX = layout.X;
                chunkY = layout.Y;
                if (world.Streamer.Active) sceneOffset = world.Streamer.CellCenter(layout.X, layout.Y);
            }

            // The NPC uses the exact same grid-to-plot transform as the AI cursor.
            int columns = Math.Max(1, (int)navmesh.Columns);
            int rows = Math.Max(1, (int)navmesh.Rows);
            float unitX = (plot.MaxX - plot.MinX) / columns;
            float unitZ = (plot.MaxZ - plot.MinZ) / rows;
            float localX = plot.MinX + (npc.CellX + 0.5f) * unitX;
            float localZ = plot.MinZ + (npc.CellY + 0.5f) * unitZ;
            Vector3 ground = new(localX, plot.MinY, localZ);
            ground += sceneOffset;

            if (!Animations.TryGetValue(npc.NpcId, out NpcAnimation? animation))
            {
                animation = new NpcAnimation
                {
                    Initialized = true,
                    StepCounter = npc.StepCounter,
                    StartedAt = now,
                    From = ground,
                    To = ground,
                    Current = ground,
                    Yaw = 0f
                };
                Animations[npc.NpcId] = animation;
            }
            else if (animation.StepCounter != npc.StepCounter)
            {
                animation.From = animation.Current;
                animation.To = ground;
                animation.StepCounter = npc.StepCounter;
                animation.StartedAt = now;
                Vector3 direction = animation.To - animation.From;
                direction.Y = 0f;
                if (direction.LengthSquared() > 0.0001f)
                    animation.Yaw = MathF.Atan2(direction.X, -direction.Z) * 180f / MathF.PI;
            }
            else if (Vector3.DistanceSquared(animation.To, ground) > 0.0001f)
            {
                animation.From = ground;
                animation.To = ground;
                animation.Current = ground;
                animation.StartedAt = now;
            }

            float lerp = Math.Clamp((now - animation.StartedAt) / InterpolationMilliseconds, 0f, 1f);
            animation.Current = Vector3.Lerp(animation.From, animation.To, lerp);

            string bodyId = "worldplot-ai-npc-body-" + npc.NpcId;
            string headId = "worldplot-ai-npc-head-" + npc.NpcId;
            visibleParts.Add(bodyId);
            visibleParts.Add(headId);

            var bodyColor = BodyColor(npc.NpcType);
            var headColor = HeadColor(npc.NpcType);
            GameObject body = EnsurePart(world, bodyId, plot, npc, "Cylinder", BodyKind, bodyColor,
                "NPC - " + npc.DisplayName, chunkX, chunkY);
            body.Transform.Position = animation.Current + new Vector3(0f, 0.72f, 0f);
            body.Transform.Scale = new Vector3(0.43f, 0.82f, 0.43f);
            body.Transform.EulerAngles = new Vector3(0f, animation.Yaw, 0f);
            MarkAsRuntimeChunkObject(body, plot.SceneId);

            GameObject head = EnsurePart(world, headId, plot, npc, "Sphere", HeadKind, headColor,
                "NPC Head - " + npc.DisplayName, chunkX, chunkY);
            head.Transform.Position = animation.Current + new Vector3(0f, 1.48f, 0f);
            head.Transform.Scale = new Vector3(0.29f, 0.29f, 0.29f);
            head.Transform.EulerAngles = Vector3.Zero;
            MarkAsRuntimeChunkObject(head, plot.SceneId);
        }

        // Destroy only this integration's body/head primitives. Never touch players,
        // cursor markers, persisted plot objects, monsters or other runtime entities.
        foreach (GameObject go in world.Objects.ToList())
        {
            if (go.Destroyed) continue;
            var link = go.GetComponent<WorldStreamEntityLink>();
            if (link is null) continue;
            if ((string.Equals(link.Kind, BodyKind, StringComparison.Ordinal) ||
                 string.Equals(link.Kind, HeadKind, StringComparison.Ordinal)) &&
                !visibleParts.Contains(link.EntityId))
                world.Destroy(go);
        }

        foreach (string stale in Animations.Keys.Where(id => !_npcs.ContainsKey(id)).ToList())
            Animations.Remove(stale);
    }

    private static GameObject EnsurePart(World world, string entityId, WorldPlotParcel plot,
        WorldPlotAiNpc npc, string primitive, string kind, Raylib_cs.Color color,
        string objectName, int chunkX, int chunkY)
    {
        GameObject? go = world.Objects.FirstOrDefault(item =>
            !item.Destroyed && item.GetComponent<WorldStreamEntityLink>() is { } link &&
            string.Equals(link.EntityId, entityId, StringComparison.Ordinal));

        if (go is null)
        {
            go = world.CreatePrimitive(primitive, color, Vector3.Zero);
            go.Name = objectName;
            go.Folder = "WorldPlots/" + plot.SceneId + "/" + plot.PlotId + "/NPCs";
            go.AddComponent(new WorldStreamEntityLink
            {
                EntityId = entityId,
                Scene = plot.SceneId,
                Kind = kind,
                Archetype = primitive,
                ChunkX = chunkX,
                ChunkY = chunkY,
                OwnerIdentity = npc.Owner.ToString(),
                IsLocalPlayer = false,
                LoadedFromDatabase = true
            });
        }

        if (go.GetComponent<WorldStreamEntityLink>() is { } entityLink)
        {
            entityLink.Scene = plot.SceneId;
            entityLink.Kind = kind;
            entityLink.Archetype = primitive;
            entityLink.OwnerIdentity = npc.Owner.ToString();
            entityLink.LoadedFromDatabase = true;
            entityLink.ChunkX = chunkX;
            entityLink.ChunkY = chunkY;
        }
        return go;
    }

    private static Raylib_cs.Color BodyColor(string type) => type switch
    {
        "guard" => new Raylib_cs.Color(77, 112, 162, 255),
        "worker" => new Raylib_cs.Color(62, 143, 103, 255),
        _ => new Raylib_cs.Color(171, 111, 62, 255)
    };

    private static Raylib_cs.Color HeadColor(string type) => type switch
    {
        "guard" => new Raylib_cs.Color(164, 180, 201, 255),
        "worker" => new Raylib_cs.Color(205, 181, 139, 255),
        _ => new Raylib_cs.Color(222, 183, 146, 255)
    };

    private static void MarkAsRuntimeChunkObject(GameObject go, string scene)
    {
        try
        {
            typeof(GameObject)
                .GetProperty("Chunk", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)?
                .SetValue(go, scene);
        }
        catch (Exception ex)
        {
            RiftWorldAdminSession.LogMessage("[PLOT AI NPC] Could not mark NPC as streamed: " + ex.GetBaseException().Message);
        }
    }
}
