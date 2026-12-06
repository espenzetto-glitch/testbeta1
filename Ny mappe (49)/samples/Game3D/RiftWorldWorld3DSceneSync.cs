#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RiftWorld.Net;
using SharpEngine.Graphics3D;
using SharpEngine.Graphics3D.Editor;
using SpacetimeDB;
using SpacetimeDB.Types;

namespace Game3D;

// RIFTWORLD_WORLD3D_ASYNC_IDC_GATE_MONITOR_V1
public static class RiftWorldWorld3DSceneSync
{
    private const int ChunkSize = 9000;
    private static string _status = "Ready to upload the selected plot scene.";

    public static void DrawPanel(PanelBuilder ui, EditorApi? editor, WorldPlotParcel plot)
    {
        ui.Separator();
        ui.Heading("WORLD3D CLOUD  /  ASYNC IDC");
        ui.Label("PLOT SCENE  " + plot.SceneId);
        ui.Label("LOCAL EDITOR SCENE  " + SceneManager.CurrentName);
        ui.Dim(_status);

        if (editor is null)
        {
            ui.Dim("The editor API is not available yet.");
            return;
        }

        if (!string.Equals(SceneManager.CurrentName, plot.SceneId, StringComparison.OrdinalIgnoreCase))
        {
            ui.Dim("Open this plot's scene before uploading it.");
            return;
        }

        if (ui.Button("UPLOAD CURRENT PLOT SCENE TO WORLD3D CLOUD"))
            UploadCurrentScene(editor.World, plot);
    }

    // RIFTWORLD_ADMIN_STUDIO_RUNTIME_UPLOAD_V1
    public static string RuntimeStatus => _status;
    public static void UploadFromRuntime(World world, WorldPlotParcel plot) => UploadCurrentScene(world, plot);

    private static void UploadCurrentScene(World world, WorldPlotParcel plot)
    {
        try
        {
            string json = SerializeScene(world);
            if (string.IsNullOrWhiteSpace(json))
                throw new InvalidOperationException("SharpEngine returned an empty scene document.");

            List<string> chunks = Split(json, ChunkSize);
            if (chunks.Count == 0 || chunks.Count > 4096)
                throw new InvalidOperationException("Scene requires an unsupported number of upload chunks.");

            string sessionId = Guid.NewGuid().ToString("N");
            var begin = RiftWorldCommandBus.Dispatch(
                new World3DSceneBeginUploadCommand(sessionId, plot.SceneId, plot.PlotId, checked((uint)chunks.Count)));
            if (!begin.Accepted)
                throw new InvalidOperationException(begin.Message);

            for (uint index = 0; index < chunks.Count; index++)
            {
                var part = RiftWorldCommandBus.Dispatch(
                    new World3DSceneUploadChunkCommand(sessionId, index, chunks[checked((int)index)]));
                if (!part.Accepted)
                    throw new InvalidOperationException("Chunk " + index + " was not queued: " + part.Message);
            }

            var commit = RiftWorldCommandBus.Dispatch(new World3DSceneCommitUploadCommand(sessionId));
            if (!commit.Accepted)
                throw new InvalidOperationException(commit.Message);

            _status = "Scene upload queued through Async IDC. Session " + sessionId +
                " / " + chunks.Count + " chunks. Check the World3D upload session table for delivery status.";
            RiftWorldAdminSession.LogMessage("[WORLD3D] " + _status);
        }
        catch (Exception ex)
        {
            _status = "World3D upload failed: " + ex.Message;
            RiftWorldAdminSession.LogMessage("[WORLD3D] " + _status);
        }
    }

    private static string SerializeScene(World world)
    {
        // AdminEditor uses SceneSerializer.Save(World) for its native scene format.
        // Resolve it reflectively to preserve SharpEngine's current assembly API.
        Type assemblyType = typeof(SceneManager).Assembly
            .GetTypes()
            .FirstOrDefault(type => string.Equals(type.Name, "SceneSerializer", StringComparison.Ordinal))
            ?? throw new InvalidOperationException("SharpEngine SceneSerializer type was not found.");

        MethodInfo save = assemblyType.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic)
            .FirstOrDefault(method =>
                string.Equals(method.Name, "Save", StringComparison.Ordinal) &&
                method.GetParameters().Length == 1 &&
                method.GetParameters()[0].ParameterType.IsAssignableFrom(world.GetType()))
            ?? throw new InvalidOperationException("SharpEngine SceneSerializer.Save(World) was not found.");

        try
        {
            return save.Invoke(null, new object[] { world }) as string
                ?? throw new InvalidOperationException("SharpEngine SceneSerializer returned no JSON.");
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            throw new InvalidOperationException(ex.InnerException.Message, ex.InnerException);
        }
    }

    private static List<string> Split(string value, int maxChars)
    {
        var chunks = new List<string>();
        int offset = 0;
        while (offset < value.Length)
        {
            int length = Math.Min(maxChars, value.Length - offset);
            if (offset + length < value.Length &&
                char.IsHighSurrogate(value[offset + length - 1]) &&
                char.IsLowSurrogate(value[offset + length]))
                length--;

            if (length <= 0)
                throw new InvalidOperationException("Could not split scene JSON at a valid Unicode boundary.");

            chunks.Add(value.Substring(offset, length));
            offset += length;
        }
        return chunks;
    }
}
