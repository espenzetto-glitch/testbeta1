#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using SharpEngine.Graphics3D;
using SpacetimeDB.Types;

namespace Game3D;

/// <summary>
/// Additively installs a durable 3D gate into each plot's own SharpEngine scene JSON.
/// The existing WorldStreamer reads these same scene files, so the gate is also streamed
/// as part of its source plot scene. The gate leaf carries the built-in ScenePortal and
/// reuses the existing RiftWorld gate-admission bridge.
/// </summary>
public static class WorldPlotGateSceneBuilder
{
    public const string Marker = "RIFTWORLD_PLOT_GATE_SCENE_BUILDER_V1";

    private static readonly HashSet<string> Completed = new(StringComparer.Ordinal);
    private static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true };
    private static string _lastStatus = "Physical plot gates have not been checked yet.";

    public static string Status => _lastStatus;

    /// <summary>Idempotently ensure physical gates for all database plot rows.</summary>
    public static string EnsureForPlots(
        IEnumerable<WorldPlotParcel> plots,
        string preferredReturnScene,
        bool force = false)
    {
        if (plots is null)
            return _lastStatus = "Physical gates: plot table was unavailable.";

        int created = 0;
        int present = 0;
        int failed = 0;
        int cached = 0;

        foreach (WorldPlotParcel plot in plots.OrderBy(p => p.PlotId, StringComparer.Ordinal))
        {
            string key = plot.PlotId + "|" + plot.SceneId;
            if (!force && Completed.Contains(key))
            {
                cached++;
                continue;
            }

            string result;
            bool success = EnsureGateForSceneFile(
                plot.SceneId,
                plot.PlotId,
                plot.MinX, plot.MinY, plot.MinZ,
                plot.MaxX, plot.MaxY, plot.MaxZ,
                preferredReturnScene,
                out result,
                out bool wasCreated);

            if (success)
            {
                Completed.Add(key);
                if (wasCreated) created++;
                else present++;
            }
            else
            {
                failed++;
                Console.Error.WriteLine("[PLOT GATES] " + result);
            }
        }

        _lastStatus = $"Physical plot gates: {created} created/repaired, {present} already present, {failed} errors" +
                      (cached > 0 && created == 0 && present == 0 && failed == 0 ? $", {cached} previously verified" : "") + ".";
        Console.WriteLine("[PLOT GATES] " + _lastStatus);
        return _lastStatus;
    }

    /// <summary>
    /// Ensure one plot scene contains its own entrance portal, visible gate frame and
    /// an unguarded return portal to the shared world scene. Existing gates are preserved.
    /// </summary>
    public static bool EnsureGateForSceneFile(
        string sceneId,
        string plotId,
        float minX, float minY, float minZ,
        float maxX, float maxY, float maxZ,
        string preferredReturnScene,
        out string message,
        out bool wasCreated)
    {
        message = string.Empty;
        wasCreated = false;

        if (string.IsNullOrWhiteSpace(sceneId) || string.IsNullOrWhiteSpace(plotId))
        {
            message = "A plot ID and scene ID are required.";
            return false;
        }

        if (!AllFinite(minX, minY, minZ, maxX, maxY, maxZ) ||
            minX >= maxX || minY >= maxY || minZ >= maxZ)
        {
            message = "Plot '" + plotId + "' has invalid or non-finite bounds; its scene was not changed.";
            return false;
        }

        string sceneName = SceneManager.NameOf(sceneId);
        string scenePath = SceneManager.FileFor(sceneName);
        if (sceneName.Length == 0 || !File.Exists(scenePath))
        {
            message = "Plot '" + plotId + "' scene file was not found: " + scenePath;
            return false;
        }

        try
        {
            JsonObject root = JsonNode.Parse(File.ReadAllText(scenePath)) as JsonObject
                ?? throw new InvalidDataException("Scene JSON root is not an object.");
            JsonArray objects;
            if (root["objects"] is JsonArray existingObjects)
                objects = existingObjects;
            else
            {
                objects = new JsonArray();
                root["objects"] = objects;
            }

            // Existing scenes created before plot streaming registration are repaired additively.
            EnsureSceneRegisteredForWorldStreaming(sceneName);

            string markerPrefix = ObjectMarker(plotId);
            string returnScene = ResolveReturnScene(preferredReturnScene, sceneName);

            // Preserve owner-edited geometry and gate rules, but repair the builder-owned return target.
            if (HasPlotPortal(objects, plotId))
            {
                bool repaired = RepairExistingGateConfiguration(objects, markerPrefix, plotId, sceneName, returnScene);
                if (repaired) WriteSceneWithBackup(scenePath, root, sceneName);
                wasCreated = repaired;
                message = repaired
                    ? "Plot '" + plotId + "' existing gate configuration repaired; owner-edited geometry and rules were preserved."
                    : "Plot '" + plotId + "' already has a verified entrance and return portal; its geometry and gate rules were preserved.";
                return true;
            }

            bool hasOurVisuals = objects.OfType<JsonObject>()
                .Any(o => ReadString(o["name"]).StartsWith(markerPrefix, StringComparison.Ordinal));
            float spanX = maxX - minX;
            float spanZ = maxZ - minZ;
            float spanY = maxY - minY;
            float frameWidth = MathF.Min(6.4f, MathF.Min(spanX, MathF.Max(1.8f, spanX * 0.86f)));
            float gateHeight = MathF.Min(3.5f, MathF.Max(2.2f, spanY));
            float openingWidth = MathF.Max(0.6f, frameWidth - 0.72f);
            float groundY = MathF.Max(0f, minY);
            float centerX = (minX + maxX) * 0.5f;
            float gateZ = maxZ - MathF.Min(1.0f, MathF.Max(0.35f, spanZ * 0.08f));
            float postOffset = MathF.Max(0.18f, frameWidth * 0.5f - 0.32f);
            float postWidth = MathF.Min(0.64f, frameWidth * 0.28f);
            float doorHeight = MathF.Max(1.6f, gateHeight - 0.72f);
            string folder = "WorldPlots/Gates/" + SafeFolder(plotId);

            if (hasOurVisuals)
            {
                // Recover an interrupted earlier install by attaching the portal to the named door leaf.
                JsonObject? leaf = objects.OfType<JsonObject>().FirstOrDefault(o =>
                    string.Equals(ReadString(o["name"]), markerPrefix + "Door Leaf", StringComparison.Ordinal));
                if (leaf is null)
                {
                    message = "Plot '" + plotId + "' has partial gate marker objects but no door leaf. No duplicate geometry was added.";
                    return false;
                }

                JsonArray components;
                if (leaf["components"] is JsonArray existingComponents)
                    components = existingComponents;
                else
                {
                    components = new JsonArray();
                    leaf["components"] = components;
                }
                components.Add(CreatePortalComponent(sceneName, plotId, "Press E to request entry to this plot.", true));
                EnsureExitPortal(objects, markerPrefix, centerX, groundY, gateZ, returnScene, folder);
                WriteSceneWithBackup(scenePath, root, sceneName);
                wasCreated = true;
                message = "Plot '" + plotId + "' gate portal repaired without replacing its existing geometry.";
                return true;
            }

            // Stone uprights, lintel and threshold are independent editable scene objects.
            AddBox(objects, markerPrefix + "Left Stone Post",
                centerX - postOffset, groundY + gateHeight * 0.5f, gateZ,
                postWidth, gateHeight, 0.92f, 112, 116, 124, folder);
            AddBox(objects, markerPrefix + "Right Stone Post",
                centerX + postOffset, groundY + gateHeight * 0.5f, gateZ,
                postWidth, gateHeight, 0.92f, 112, 116, 124, folder);
            AddBox(objects, markerPrefix + "Stone Lintel",
                centerX, groundY + gateHeight - 0.20f, gateZ,
                frameWidth, 0.55f, 1.02f, 132, 137, 145, folder);
            AddBox(objects, markerPrefix + "Left Capital",
                centerX - postOffset, groundY + gateHeight + 0.14f, gateZ,
                postWidth + 0.18f, 0.28f, 1.12f, 151, 155, 160, folder);
            AddBox(objects, markerPrefix + "Right Capital",
                centerX + postOffset, groundY + gateHeight + 0.14f, gateZ,
                postWidth + 0.18f, 0.28f, 1.12f, 151, 155, 160, folder);
            AddBox(objects, markerPrefix + "Stone Threshold",
                centerX, groundY + 0.06f, gateZ - 0.05f,
                openingWidth + 0.20f, 0.12f, 1.02f, 91, 96, 105, folder);

            // One animated door leaf carries the existing server-authorized ScenePortal.
            JsonObject door = CreateBoxObject(
                markerPrefix + "Door Leaf",
                centerX, groundY + doorHeight * 0.5f, gateZ - 0.18f,
                openingWidth, doorHeight, 0.28f,
                91, 54, 32, folder);
            (door["components"] as JsonArray)!.Add(
                CreatePortalComponent(sceneName, plotId, "Press E to request entry to this plot.", true));
            objects.Add(door);

            EnsureExitPortal(objects, markerPrefix, centerX, groundY, gateZ, returnScene, folder);
            WriteSceneWithBackup(scenePath, root, sceneName);

            wasCreated = true;
            message = returnScene.Length == 0
                ? "Plot '" + plotId + "' gate installed. No other build scene was available for an automatic return portal."
                : "Plot '" + plotId + "' physical gate and return portal installed in '" + sceneName + "'.";
            return true;
        }
        catch (Exception ex)
        {
            message = "Could not install the physical gate for plot '" + plotId + "': " + ex.Message;
            return false;
        }
    }

    // RIFTWORLD_PLOT_GATE_STABLE_RETURN_REPAIR_V1
    private static bool RepairExistingGateConfiguration(
        JsonArray objects,
        string markerPrefix,
        string plotId,
        string sceneName,
        string returnScene)
    {
        bool changed = false;

        foreach (JsonObject go in objects.OfType<JsonObject>())
        {
            if (go["components"] is not JsonArray components) continue;
            foreach (JsonObject component in components.OfType<JsonObject>())
            {
                if (!string.Equals(ReadString(component["type"]), "ScenePortal", StringComparison.Ordinal))
                    continue;
                if (component["properties"] is not JsonObject properties ||
                    !string.Equals(ReadString(properties["GatePlotId"]), plotId, StringComparison.Ordinal))
                    continue;

                if (!string.Equals(ReadString(properties["TargetScene"]), sceneName, StringComparison.Ordinal))
                {
                    properties["TargetScene"] = sceneName;
                    changed = true;
                }
            }
        }

        string exitName = markerPrefix + "Return Portal";
        JsonObject? exit = objects.OfType<JsonObject>().FirstOrDefault(o =>
            string.Equals(ReadString(o["name"]), exitName, StringComparison.Ordinal));
        if (exit is not null)
            changed |= ConfigureExitPortalObject(exit, returnScene);

        return changed;
    }

    private static bool ConfigureExitPortalObject(JsonObject exit, string returnScene)
    {
        bool changed = false;
        if (exit["active"] is null || !string.Equals(exit["active"]!.ToString(), "true", StringComparison.OrdinalIgnoreCase))
        {
            exit["active"] = true;
            changed = true;
        }

        JsonArray components;
        if (exit["components"] is JsonArray existingComponents)
            components = existingComponents;
        else
        {
            components = new JsonArray();
            exit["components"] = components;
            changed = true;
        }

        JsonObject? portal = components.OfType<JsonObject>().FirstOrDefault(c =>
            string.Equals(ReadString(c["type"]), "ScenePortal", StringComparison.Ordinal));
        if (portal is null)
        {
            components.Add(CreateExitPortalComponent(returnScene, "Press E to return to the shared world."));
            return true;
        }

        JsonObject properties;
        if (portal["properties"] is JsonObject existingProperties)
            properties = existingProperties;
        else
        {
            properties = new JsonObject();
            portal["properties"] = properties;
            changed = true;
        }

        if (!string.Equals(ReadString(properties["TargetScene"]), returnScene, StringComparison.Ordinal))
        {
            properties["TargetScene"] = returnScene;
            changed = true;
        }
        if (ReadString(properties["GatePlotId"]).Length != 0)
        {
            properties["GatePlotId"] = "";
            changed = true;
        }
        if (!string.Equals(ReadString(properties["Prompt"]), "Press E to return to the shared world.", StringComparison.Ordinal))
        {
            properties["Prompt"] = "Press E to return to the shared world.";
            changed = true;
        }
        if (properties["RequireInteract"] is null || !string.Equals(properties["RequireInteract"]!.ToString(), "true", StringComparison.OrdinalIgnoreCase))
        {
            properties["RequireInteract"] = true;
            changed = true;
        }
        if (!string.Equals(ReadString(properties["InteractKey"]), "E", StringComparison.Ordinal))
        {
            properties["InteractKey"] = "E";
            changed = true;
        }
        return changed;
    }
    private static void EnsureExitPortal(
        JsonArray objects,
        string markerPrefix,
        float centerX,
        float groundY,
        float gateZ,
        string returnScene,
        string folder)
    {
        if (returnScene.Length == 0)
            return;

        string exitName = markerPrefix + "Return Portal";
        JsonObject? existingExit = objects.OfType<JsonObject>().FirstOrDefault(o =>
            string.Equals(ReadString(o["name"]), exitName, StringComparison.Ordinal));
        if (existingExit is not null)
        {
            ConfigureExitPortalObject(existingExit, returnScene);
            return;
        }

        JsonObject exit = new()
        {
            ["name"] = exitName,
            ["active"] = true,
            ["position"] = Vector(centerX, groundY + 1.05f, gateZ - 0.95f),
            ["rotation"] = Vector(0f, 0f, 0f),
            ["scale"] = Vector(1f, 1f, 1f),
            ["components"] = new JsonArray(
                CreateExitPortalComponent(returnScene, "Press E to return to the shared world.")),
            ["folder"] = folder
        };
        objects.Add(exit);
    }

    private static JsonObject CreateExitPortalComponent(string returnScene, string prompt) => new()
    {
        ["type"] = "ScenePortal",
        ["properties"] = new JsonObject
        {
            ["Enabled"] = true,
            ["TargetScene"] = returnScene,
            ["Mode"] = "Load",
            ["Radius"] = 2.8f,
            ["RequireInteract"] = true,
            ["InteractKey"] = "E",
            ["Prompt"] = prompt,
            ["ShowDebug"] = false,
            ["GatePlotId"] = "",
            ["AnimateGateOnApproval"] = false,
            ["OpenAnimationSeconds"] = 0.45f,
            ["OpenScaleY"] = 0.16f
        }
    };

    private static JsonObject CreatePortalComponent(string targetScene, string plotId, string prompt, bool animate) => new()
    {
        ["type"] = "ScenePortal",
        ["properties"] = new JsonObject
        {
            ["Enabled"] = true,
            ["TargetScene"] = targetScene,
            ["Mode"] = "Load",
            ["Radius"] = 4.0f,
            ["RequireInteract"] = true,
            ["InteractKey"] = "E",
            ["Prompt"] = prompt,
            ["ShowDebug"] = false,
            ["GatePlotId"] = plotId,
            ["AnimateGateOnApproval"] = animate,
            ["OpenAnimationSeconds"] = 0.55f,
            ["OpenScaleY"] = 0.10f
        }
    };

    private static void AddBox(
        JsonArray objects,
        string name,
        float x, float y, float z,
        float sx, float sy, float sz,
        int red, int green, int blue,
        string folder)
    {
        objects.Add(CreateBoxObject(name, x, y, z, sx, sy, sz, red, green, blue, folder));
    }

    private static JsonObject CreateBoxObject(
        string name,
        float x, float y, float z,
        float sx, float sy, float sz,
        int red, int green, int blue,
        string folder) => new()
    {
        ["name"] = name,
        ["active"] = true,
        ["position"] = Vector(x, y, z),
        ["rotation"] = Vector(0f, 0f, 0f),
        ["scale"] = Vector(sx, sy, sz),
        ["components"] = new JsonArray(CreateMeshRendererComponent(red, green, blue)),
        ["folder"] = folder
    };

    private static JsonObject CreateMeshRendererComponent(int red, int green, int blue) => new()
    {
        ["type"] = "MeshRenderer",
        ["properties"] = new JsonObject
        {
            ["Enabled"] = true,
            ["ModelPath"] = "",
            ["ModelPart"] = "",
            ["TexturePath"] = "",
            ["TileU"] = 1f,
            ["TileV"] = 1f,
            ["PrimitiveName"] = "Cube",
            ["Tint"] = new JsonArray(red, green, blue, 255),
            ["Unlit"] = false,
            ["DoubleSided"] = true,
            ["Specular"] = 0.18f,
            ["Shininess"] = 32f
        }
    };

    private static bool HasPlotPortal(JsonArray objects, string plotId)
    {
        foreach (JsonObject go in objects.OfType<JsonObject>())
        {
            if (go["components"] is not JsonArray components)
                continue;
            foreach (JsonObject component in components.OfType<JsonObject>())
            {
                if (!string.Equals(ReadString(component["type"]), "ScenePortal", StringComparison.Ordinal))
                    continue;
                if (component["properties"] is JsonObject properties &&
                    string.Equals(ReadString(properties["GatePlotId"]), plotId, StringComparison.Ordinal))
                    return true;
            }
        }
        return false;
    }

    private static string ResolveReturnScene(string preferred, string plotScene)
    {
        // Build index zero is the game's shared starting world (NewScene1 in the current project).
        // Do not use the currently open editor scene: it changes when an administrator inspects plots.
        foreach (string buildScene in SceneManager.BuildScenes)
        {
            string name = SceneManager.NameOf(buildScene);
            if (name.Length > 0 &&
                !string.Equals(name, plotScene, StringComparison.OrdinalIgnoreCase) &&
                SceneManager.Exists(name))
                return name;
        }

        string candidate = SceneManager.NameOf(preferred ?? string.Empty);
        if (candidate.Length > 0 &&
            !string.Equals(candidate, plotScene, StringComparison.OrdinalIgnoreCase) &&
            SceneManager.Exists(candidate))
            return candidate;

        foreach (string available in SceneManager.AvailableScenes())
        {
            if (!string.Equals(available, plotScene, StringComparison.OrdinalIgnoreCase))
                return available;
        }
        return string.Empty;
    }

    private static void WriteSceneWithBackup(string scenePath, JsonObject root, string sceneName)
    {
        string backupDirectory = NewBackupDirectory();
        string backupName = SafeFolder(sceneName) + ".json";
        string backupPath = Path.Combine(backupDirectory, backupName);
        File.Copy(scenePath, backupPath, false);

        string tempPath = scenePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(tempPath, root.ToJsonString(Pretty), new UTF8Encoding(false));
            File.Move(tempPath, scenePath, true);
        }
        finally
        {
            if (File.Exists(tempPath))
                File.Delete(tempPath);
        }
    }


    private static void EnsureSceneRegisteredForWorldStreaming(string sceneName)
    {
        if (WorldLayout.Of(sceneName) is null)
        {
            BackupExistingProjectFile(WorldLayout.FilePath);
            WorldLayout.Ensure(sceneName);
        }

        BuildScene? buildScene = SceneManager.Config.Scenes.FirstOrDefault(s =>
            string.Equals(SceneManager.NameOf(s.Path), sceneName, StringComparison.OrdinalIgnoreCase));
        if (buildScene is null)
        {
            BackupExistingProjectFile(GameProject.ConfigPath);
            SceneManager.Config.Scenes.Add(new BuildScene
            {
                Path = SceneManager.BuildPathFor(sceneName),
                Enabled = true
            });
            SceneManager.SaveConfig();
        }
        else if (!buildScene.Enabled)
        {
            BackupExistingProjectFile(GameProject.ConfigPath);
            buildScene.Enabled = true;
            SceneManager.SaveConfig();
        }
    }

    private static void BackupExistingProjectFile(string path)
    {
        if (!File.Exists(path))
            return;
        string backupPath = Path.Combine(NewBackupDirectory(), Path.GetFileName(path));
        File.Copy(path, backupPath, false);
    }

    private static string NewBackupDirectory()
    {
        string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", System.Globalization.CultureInfo.InvariantCulture);
        string directory = Path.Combine(GameProject.Root, "Backups", "RiftWorldPhysicalPlotGates", stamp);
        Directory.CreateDirectory(directory);
        return directory;
    }

    private static JsonArray Vector(float x, float y, float z) => new(
        JsonValue.Create(x), JsonValue.Create(y), JsonValue.Create(z));

    private static bool AllFinite(params float[] values) => values.All(float.IsFinite);

    private static string ObjectMarker(string plotId) => "[" + Marker + "] " + plotId + " :: ";

    private static string SafeFolder(string value)
    {
        string safe = new string((value ?? string.Empty)
            .Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_')
            .ToArray());
        return safe.Length == 0 ? "plot" : safe;
    }

    private static string ReadString(JsonNode? node)
    {
        try { return node?.GetValue<string>() ?? string.Empty; }
        catch (InvalidOperationException) { return string.Empty; }
        catch (FormatException) { return string.Empty; }
    }
}
