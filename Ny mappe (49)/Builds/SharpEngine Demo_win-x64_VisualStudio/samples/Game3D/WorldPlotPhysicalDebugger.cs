using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Reflection;
using Raylib_cs;
using SharpEngine.Graphics3D;
using SharpEngine.Graphics3D.Editor;
using SpacetimeDB;
using SpacetimeDB.Types;

namespace Game3D;

/// <summary>
/// Editor-side physical diagnostics for database-backed player plots.
/// Debug geometry is runtime-only and is never intended to be saved into scene files.
/// </summary>
public static class WorldPlotPhysicalDebugger
{
    private static readonly List<GameObject> Visuals = new();
    private static string _visualPlotId = "";
    private static bool _showBounds;
    private static bool _showObjectMarkers;
    private static bool _needsRebuild;
    private static string _status = "Physical debugger is idle.";

    public static void DrawPanel(
        PanelBuilder ui,
        World world,
        DbConnection connection,
        WorldPlotParcel plot,
        Action<string, string> openPlotScene)
    {
        ui.Heading("PHYSICAL WORLD DEBUGGER  /  3D PLOT INSPECTOR");
        ui.Dim("RUNTIME-ONLY DIAGNOSTICS  ·  WORLD-SPACE BOUNDS  ·  DATABASE OBJECT MARKERS");

        if (!string.Equals(_visualPlotId, plot.PlotId, StringComparison.Ordinal))
        {
            ClearVisuals(world);
            _visualPlotId = plot.PlotId;
            _needsRebuild = true;
        }
        else if (Visuals.Any(v => v.Destroyed))
        {
            ClearVisuals(world);
            _needsRebuild = true;
        }

        var objects = connection.Db.WorldPlotObject.Iter()
            .Where(o => string.Equals(o.PlotId, plot.PlotId, StringComparison.Ordinal))
            .OrderBy(o => o.ObjectId, StringComparer.Ordinal)
            .ToList();

        bool loaded = IsSceneLoaded(world, plot.SceneId);
        if (!loaded && Visuals.Count > 0)
            ClearVisuals(world);
        var cell = WorldLayout.Of(plot.SceneId);
        Vector3 offset = GetSceneOffset(world, plot.SceneId);

        ui.Label("PLOT ID  " + plot.PlotId);
        ui.Label("NATIVE SCENE  " + plot.SceneId);
        ui.Label("SCENE STATE  " + (loaded ? "LOADED / OPEN" : "NOT CURRENTLY LOADED"));
        ui.Label("WORLD STREAMER  " + (world.Streamer.Active ? "ACTIVE" : "STOPPED"));
        ui.Label("ANCHOR  " + (string.IsNullOrWhiteSpace(world.Streamer.AnchorScene) ? "--" : world.Streamer.AnchorScene));
        ui.Label("CURRENT CHUNK  " + (string.IsNullOrWhiteSpace(world.Streamer.CurrentChunk) ? "--" : world.Streamer.CurrentChunk));
        ui.Label("LOADED SCENES  " + world.Streamer.LoadedScenes.Count().ToString(CultureInfo.InvariantCulture));
        if (cell is { } c)
            ui.Label($"WORLDMAP CELL  ({c.X}, {c.Y})");
        ui.Label($"LOCAL BOUNDS  X[{F(plot.MinX)}, {F(plot.MaxX)}]  Y[{F(plot.MinY)}, {F(plot.MaxY)}]  Z[{F(plot.MinZ)}, {F(plot.MaxZ)}]");
        ui.Label($"PERSISTED OBJECTS  {objects.Count}  /  LIMIT {plot.MaxObjects}");
        ui.Label("DATABASE REVISION  " + plot.Revision.ToString(CultureInfo.InvariantCulture));
        ui.Label("SCENE WORLD OFFSET  " + F(offset.X) + ", " + F(offset.Y) + ", " + F(offset.Z));

        if (ui.Button("OPEN SELECTED PLOT SCENE"))
            openPlotScene(plot.PlotId, plot.SceneId);

        ui.Separator();
        ui.Heading("PHYSICAL DEBUG OVERLAYS");
        if (ui.Button(_showBounds ? "HIDE 3D PLOT BOUNDARY" : "SHOW 3D PLOT BOUNDARY"))
        {
            _showBounds = !_showBounds;
            _needsRebuild = true;
        }
        if (ui.Button(_showObjectMarkers ? "HIDE DATABASE OBJECT MARKERS" : "SHOW DATABASE OBJECT MARKERS"))
        {
            _showObjectMarkers = !_showObjectMarkers;
            _needsRebuild = true;
        }
        if (ui.Button("CLEAR ALL PHYSICAL DEBUG GEOMETRY"))
        {
            _showBounds = false;
            _showObjectMarkers = false;
            ClearVisuals(world);
            _needsRebuild = false;
            _status = "All plot debug geometry cleared.";
        }

        if (!loaded)
        {
            ui.Dim("Open this plot's native scene before drawing 3D diagnostics. The debugger will not place markers into an unrelated scene.");
            if (_showBounds || _showObjectMarkers)
                _status = "Waiting for the selected plot scene to become loaded.";
        }
        else if (_needsRebuild || (Visuals.Count == 0 && (_showBounds || _showObjectMarkers)))
        {
            RebuildVisuals(world, connection, plot, objects);
            _needsRebuild = false;
        }

        ui.Dim(_status);
        if (objects.Count > 0)
        {
            ui.Separator();
            ui.Heading("DATABASE OBJECT COORDINATES");
            foreach (var item in objects.Take(16))
                ui.Label($"{item.ObjectId}  ·  {item.PrefabId}  ·  ({F(item.X)}, {F(item.Y)}, {F(item.Z)})  ·  rev {item.Revision}");
            if (objects.Count > 16)
                ui.Dim("Showing first 16 of " + objects.Count.ToString(CultureInfo.InvariantCulture) + " objects.");
        }
    }

    private static void RebuildVisuals(
        World world,
        DbConnection connection,
        WorldPlotParcel plot,
        IReadOnlyList<WorldPlotObject> objects)
    {
        ClearVisuals(world);
        if (!IsSceneLoaded(world, plot.SceneId))
        {
            _status = "Scene is not loaded; no debug geometry was created.";
            return;
        }

        Vector3 offset = GetSceneOffset(world, plot.SceneId);
        if (_showBounds)
            AddBounds(world, plot, offset);

        if (_showObjectMarkers)
        {
            foreach (var item in objects.Take(500))
            {
                Vector3 position = new(item.X, item.Y, item.Z);
                position += offset;
                AddBox(world,
                    "Object marker - " + item.ObjectId,
                    position,
                    new Vector3(0.18f, 0.18f, 0.18f),
                    new Color(255, 174, 64, 255),
                    plot.SceneId);
            }
        }

        _status = $"3D diagnostics active for {plot.PlotId}: {_showBounds} bounds, {_showObjectMarkers} object markers, {Visuals.Count} debug objects.";
    }

    private static void AddBounds(World world, WorldPlotParcel plot, Vector3 offset)
    {
        const float thickness = 0.10f;
        float minX = plot.MinX, maxX = plot.MaxX;
        float minY = plot.MinY, maxY = plot.MaxY;
        float minZ = plot.MinZ, maxZ = plot.MaxZ;
        float width = MathF.Max(thickness, maxX - minX);
        float height = MathF.Max(thickness, maxY - minY);
        float depth = MathF.Max(thickness, maxZ - minZ);
        float midX = (minX + maxX) * 0.5f;
        float midY = (minY + maxY) * 0.5f;
        float midZ = (minZ + maxZ) * 0.5f;
        Color boundary = new(45, 220, 255, 255);
        Color top = new(95, 255, 160, 255);

        // Bottom and top: four X-axis and four Z-axis edges.
        foreach (float y in new[] { minY, maxY })
        {
            Color edgeColor = y == maxY ? top : boundary;
            AddBox(world, "Plot boundary X edge", new Vector3(midX, y, minZ) + offset, new Vector3(width, thickness, thickness), edgeColor, plot.SceneId);
            AddBox(world, "Plot boundary X edge", new Vector3(midX, y, maxZ) + offset, new Vector3(width, thickness, thickness), edgeColor, plot.SceneId);
            AddBox(world, "Plot boundary Z edge", new Vector3(minX, y, midZ) + offset, new Vector3(thickness, thickness, depth), edgeColor, plot.SceneId);
            AddBox(world, "Plot boundary Z edge", new Vector3(maxX, y, midZ) + offset, new Vector3(thickness, thickness, depth), edgeColor, plot.SceneId);
        }

        // Four vertical corner posts close the volume.
        AddBox(world, "Plot boundary vertical", new Vector3(minX, midY, minZ) + offset, new Vector3(thickness, height, thickness), boundary, plot.SceneId);
        AddBox(world, "Plot boundary vertical", new Vector3(minX, midY, maxZ) + offset, new Vector3(thickness, height, thickness), boundary, plot.SceneId);
        AddBox(world, "Plot boundary vertical", new Vector3(maxX, midY, minZ) + offset, new Vector3(thickness, height, thickness), boundary, plot.SceneId);
        AddBox(world, "Plot boundary vertical", new Vector3(maxX, midY, maxZ) + offset, new Vector3(thickness, height, thickness), boundary, plot.SceneId);
    }

    private static void AddBox(World world, string name, Vector3 position, Vector3 scale, Color color, string scene)
    {
        GameObject marker = world.CreatePrimitive("Cube", color, position);
        marker.Name = "[PLOT DEBUG] " + name;
        marker.Folder = "WorldPlots/Diagnostics/" + scene;
        marker.Transform.Scale = scale;
        MarkAsRuntimeOnly(marker, scene);
        Visuals.Add(marker);
    }

    private static bool IsSceneLoaded(World world, string scene)
    {
        if (string.Equals(SceneManager.CurrentName, scene, StringComparison.OrdinalIgnoreCase))
            return true;
        if (string.Equals(world.Streamer.AnchorScene, scene, StringComparison.OrdinalIgnoreCase))
            return true;
        if (string.Equals(world.Streamer.CurrentChunk, scene, StringComparison.OrdinalIgnoreCase))
            return true;
        return world.Streamer.LoadedScenes.Any(s => string.Equals(s, scene, StringComparison.OrdinalIgnoreCase));
    }

    private static Vector3 GetSceneOffset(World world, string scene)
    {
        if (!world.Streamer.Active || !IsSceneLoaded(world, scene))
            return Vector3.Zero;
        if (WorldLayout.Of(scene) is { } cell)
            return world.Streamer.CellCenter(cell.X, cell.Y);
        return Vector3.Zero;
    }

    private static void MarkAsRuntimeOnly(GameObject go, string scene)
    {
        // This mirrors the existing plot replication adapter: streamed/runtime objects
        // are excluded from native scene serialization through GameObject.Chunk.
        try
        {
            typeof(GameObject)
                .GetProperty("Chunk", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?
                .SetValue(go, scene);
        }
        catch (Exception ex)
        {
            RiftWorldAdminSession.LogMessage("[PLOT DEBUG] Could not mark debug geometry as runtime-only: " + ex.Message);
        }
    }

    private static void ClearVisuals(World world)
    {
        foreach (GameObject go in Visuals.ToList())
        {
            if (!go.Destroyed)
                world.Destroy(go);
        }
        Visuals.Clear();
    }

    private static string F(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
