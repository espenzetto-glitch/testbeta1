#nullable enable
// RIFTWORLD_PLOT_AI_SCENE_SYNC_V1
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using RiftWorld.Net;
using RiftWorld.WorldPlots;
using RiftWorld.WorldPlots.Runtime;
using SharpEngine.Graphics3D;
using SpacetimeDB;
using SpacetimeDB.Types;

namespace Game3D;

/// <summary>
/// Draws each enabled plot's server-owned AI cursor as a runtime scene primitive.
/// Every client subscribed to the same plot-agent rows places it at the same cell.
/// Server snapshots are sampled periodically and movement is interpolated locally;
/// this class never decides routes or writes database rows.
/// </summary>
public static class RiftWorldPlotAiSceneSync
{
    private const string CursorKind = "plot_ai_cursor";
    private const string CursorEntityPrefix = "worldplot-ai-cursor-";
    private const long SnapshotRefreshMilliseconds = 100;
    private const long RenderRefreshMilliseconds = 16;
    private const float CursorInterpolationMilliseconds = 330f;

    private sealed class CursorAnimation
    {
        public bool Initialized;
        public ulong StepCounter;
        public long StartedAt;
        public Vector3 From;
        public Vector3 To;
        public Vector3 Current;
    }

    private static readonly Dictionary<string, CursorAnimation> Animations = new(StringComparer.Ordinal);
    private static Dictionary<string, WorldPlotParcel> _plots = new(StringComparer.Ordinal);
    private static Dictionary<string, WorldPlotAiNavmesh> _navmeshes = new(StringComparer.Ordinal);
    private static Dictionary<string, WorldPlotAiAgent> _agents = new(StringComparer.Ordinal);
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
            _agents.Clear();
        }

        // Avoid repeatedly enumerating all subscribed rows at render frequency.
        if (now - _lastSnapshotRefresh >= SnapshotRefreshMilliseconds)
        {
            _plots = connection.Db.WorldPlotParcel.Iter()
                .ToDictionary(row => row.PlotId, StringComparer.Ordinal);
            _navmeshes = connection.Db.WorldPlotAiNavmesh.Iter()
                .ToDictionary(row => row.PlotId, StringComparer.Ordinal);
            _agents = connection.Db.WorldPlotAiAgent.Iter()
                .ToDictionary(row => row.PlotId, StringComparer.Ordinal);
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

        var visibleEntityIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (WorldPlotAiAgent agent in _agents.Values)
        {
            if (!agent.Enabled ||
                !_plots.TryGetValue(agent.PlotId, out WorldPlotParcel plot) ||
                !_navmeshes.TryGetValue(agent.PlotId, out WorldPlotAiNavmesh navmesh) ||
                !plot.Owned || plot.Owner != agent.Owner ||
                !loadedScenes.Contains(plot.SceneId))
                continue;

            int columns = Math.Max(1, (int)navmesh.Columns);
            int rows = Math.Max(1, (int)navmesh.Rows);
            float unitX = (plot.MaxX - plot.MinX) / columns;
            float unitZ = (plot.MaxZ - plot.MinZ) / rows;
            float localX = plot.MinX + (agent.CellX + 0.5f) * unitX;
            float localZ = plot.MinZ + (agent.CellY + 0.5f) * unitZ;

            Vector3 sceneOffset = Vector3.Zero;
            int chunkX = 0;
            int chunkY = 0;
            if (WorldLayout.Of(plot.SceneId) is { } layout)
            {
                chunkX = layout.X;
                chunkY = layout.Y;
                if (world.Streamer.Active) sceneOffset = world.Streamer.CellCenter(layout.X, layout.Y);
            }

            Vector3 serverPosition = new(localX, plot.MinY + 0.45f, localZ);
            serverPosition += sceneOffset;

            // The server increments StepCounter whenever a scheduled update commits.
            // Start a new local interpolation segment on each replicated server step.
            if (!Animations.TryGetValue(agent.PlotId, out CursorAnimation? animation))
            {
                animation = new CursorAnimation
                {
                    Initialized = true,
                    StepCounter = agent.StepCounter,
                    StartedAt = now,
                    From = serverPosition,
                    To = serverPosition,
                    Current = serverPosition
                };
                Animations[agent.PlotId] = animation;
            }
            else if (animation.StepCounter != agent.StepCounter)
            {
                animation.From = animation.Current;
                animation.To = serverPosition;
                animation.StepCounter = agent.StepCounter;
                animation.StartedAt = now;
            }
            else if (Vector3.DistanceSquared(animation.To, serverPosition) > 0.0001f)
            {
                // A streamed plot can move to a different world-map cell without the
                // AI step changing. Re-anchor to its updated scene transform immediately.
                animation.From = serverPosition;
                animation.To = serverPosition;
                animation.Current = serverPosition;
                animation.StartedAt = now;
            }

            float amount = Math.Clamp((now - animation.StartedAt) / CursorInterpolationMilliseconds, 0f, 1f);
            animation.Current = Vector3.Lerp(animation.From, animation.To, amount);

            string entityId = CursorEntityPrefix + agent.PlotId;
            visibleEntityIds.Add(entityId);

            GameObject? go = world.Objects.FirstOrDefault(item =>
                !item.Destroyed && item.GetComponent<WorldStreamEntityLink>() is { } link &&
                string.Equals(link.EntityId, entityId, StringComparison.Ordinal));
            if (go is null)
            {
                go = world.CreatePrimitive("Sphere", new Raylib_cs.Color(73, 204, 255, 255), animation.Current);
                go.Name = "Plot AI Cursor - " + agent.PlotId;
                go.Folder = "WorldPlots/" + plot.SceneId + "/" + agent.PlotId + "/AI";
                go.AddComponent(new WorldStreamEntityLink
                {
                    EntityId = entityId,
                    Scene = plot.SceneId,
                    Kind = CursorKind,
                    Archetype = "Sphere",
                    ChunkX = chunkX,
                    ChunkY = chunkY,
                    OwnerIdentity = agent.Owner.ToString(),
                    IsLocalPlayer = false,
                    LoadedFromDatabase = true
                });
            }

            go.Transform.Position = animation.Current;
            go.Transform.Scale = new Vector3(0.48f, 0.48f, 0.48f);
            go.Transform.EulerAngles = Vector3.Zero;
            if (go.GetComponent<WorldStreamEntityLink>() is { } entityLink)
            {
                entityLink.Scene = plot.SceneId;
                entityLink.Kind = CursorKind;
                entityLink.OwnerIdentity = agent.Owner.ToString();
                entityLink.LoadedFromDatabase = true;
                entityLink.ChunkX = chunkX;
                entityLink.ChunkY = chunkY;
            }
            MarkAsRuntimeChunkObject(go, plot.SceneId);
        }

        // Remove only this package's cursor primitives. Other plot objects, avatars,
        // monsters, and editor objects are left untouched.
        foreach (GameObject go in world.Objects.ToList())
        {
            if (go.Destroyed) continue;
            var link = go.GetComponent<WorldStreamEntityLink>();
            if (link is null || !string.Equals(link.Kind, CursorKind, StringComparison.Ordinal)) continue;
            if (!visibleEntityIds.Contains(link.EntityId))
            {
                world.Destroy(go);
                if (link.EntityId.StartsWith(CursorEntityPrefix, StringComparison.Ordinal))
                    Animations.Remove(link.EntityId.Substring(CursorEntityPrefix.Length));
            }
        }

        foreach (string stale in Animations.Keys.Where(id => !_agents.TryGetValue(id, out WorldPlotAiAgent row) || !row.Enabled).ToList())
            Animations.Remove(stale);
    }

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
            RiftWorldAdminSession.LogMessage("[PLOT AI] Could not mark cursor as streamed: " + ex.GetBaseException().Message);
        }
    }
}
