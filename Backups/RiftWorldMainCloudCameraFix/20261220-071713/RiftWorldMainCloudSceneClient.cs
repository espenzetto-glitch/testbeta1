// RIFTWORLD_MAINCLOUD_PLOT_SCENES_V1
#nullable enable
using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using RiftWorld.Net;
using SharpEngine.Graphics3D;
using SharpEngine.Graphics3D.Editor;
using SpacetimeDB;
using SpacetimeDB.Types;

namespace Game3D;

/// <summary>
/// Additive Game3D client for the Maincloud plot-scene store. It reuses the caller's
/// existing DbConnection, generated reducers and SubscribeToAllTables cache.
/// No second database, socket, or Async IDC destination is created.
/// </summary>
public static class RiftWorldMainCloudSceneClient
{
    private sealed record LayoutRow(string PlotId, string SceneId, int WorldX, int WorldY,
        float SizeX, float SizeZ, ulong Revision, string Sha256, string PreviewJson);

    private static readonly object Sync = new();
    private static Dictionary<string, LayoutRow> _layoutsByPlot = new(StringComparer.Ordinal);
    private static Dictionary<string, LayoutRow> _layoutsByScene = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, string> FullSceneJson = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<string, string> PreviewSceneJson = new(StringComparer.OrdinalIgnoreCase);
    private static long _lastRefreshMilliseconds;
    private static long _lastLayoutSyncMilliseconds;
    private static long _lastCacheRefreshMilliseconds;
    private static long _lastEditorGrantMilliseconds;
    private static DbConnection? _lastConnection;
    private static string _lastIdentity = string.Empty;
    private static string _status = "Waiting for Maincloud scene subscription.";
    private sealed record PendingUpload(string Sha256, long StartedAtMilliseconds);
    private static readonly ConcurrentDictionary<string, PendingUpload> PendingUploads = new(StringComparer.Ordinal);
    private static long _lastMissingSceneMigrationMilliseconds;
    private static bool _providersInstalled;
    private static readonly HashSet<string> PreviewOpenedPlotIds = new(StringComparer.Ordinal);

    private const int ChunkBytes = 24000; // Base64 payload remains below server's 32 KB string cap.

    public static string Status => _status;
    public static bool LegacyAsyncIdcEnabled =>
        string.Equals(Environment.GetEnvironmentVariable("RIFTWORLD_ENABLE_ASYNC_IDC_SCENE_UPLOAD"), "1", StringComparison.Ordinal);

    public static bool HasCloudScene(string plotId)
    {
        lock (Sync) return _layoutsByPlot.ContainsKey(plotId);
    }

    public static bool HasFullScene(string plotId) => FullSceneJson.ContainsKey(plotId);

    public static bool HasFullSceneForScene(string sceneId)
    {
        lock (Sync)
            return _layoutsByScene.TryGetValue(SceneManager.NameOf(sceneId), out LayoutRow? layout)
                && FullSceneJson.ContainsKey(layout.PlotId);
    }

    public static void Tick(World world, DbConnection connection, string activeScene)
    {
        if (world is null || connection is null) return;
        InstallSceneProviders();
        if (!IsConnectionReady(connection))
        {
            FullSceneJson.Clear();
            CachedRevisions.Clear();
            _status = "Waiting for the existing RiftWorld Maincloud subscription.";
            return;
        }
        string identity = GetConnectionIdentity(connection);
        long now = Environment.TickCount64;
        if (!ReferenceEquals(_lastConnection, connection) || !string.Equals(_lastIdentity, identity, StringComparison.Ordinal))
        {
            _lastConnection = connection;
            _lastIdentity = identity;
            _lastRefreshMilliseconds = 0;
            _lastEditorGrantMilliseconds = 0;
            FullSceneJson.Clear();
            CachedRevisions.Clear();
        }

        // Presence is the existing server-side proof that an entrant is in the
        // plot. Scene access is renewed only after that presence and gate policy
        // have been checked by server reducers.
        if (now - _lastRefreshMilliseconds >= 1500)
        {
            _lastRefreshMilliseconds = now;
            TryInvokeReducer(connection, "RefreshMyWorldPlotGatePresence");
            TryInvokeReducer(connection, "RefreshMyRiftWorldCloudPlotSceneAccess");
        }

        if (now - _lastCacheRefreshMilliseconds >= 500)
        {
            _lastCacheRefreshMilliseconds = now;
            RefreshPublicLayoutCache(connection);
            RefreshPrivateSceneCache(connection);
        }

        if (now - _lastPendingSaveFlushMilliseconds >= 2500)
        {
            _lastPendingSaveFlushMilliseconds = now;
            FlushPendingSceneSaves(connection);
        }

        if (now - _lastLayoutSyncMilliseconds >= 2500)
        {
            _lastLayoutSyncMilliseconds = now;
            SyncLocalWorldMap();
        }

        // Initial migration: upload one local plot scene per interval only when
        // the Maincloud manifest has no revision yet. Never overwrite a cloud
        // revision with a possibly stale local working copy.
        if (now - _lastMissingSceneMigrationMilliseconds >= 3000)
        {
            _lastMissingSceneMigrationMilliseconds = now;
            UploadOneMissingLocalPlotScene(connection);
        }

        // Owners/admins can open their own plot scene directly in the editor.
        // Visitors obtain a grant through the existing dual Gate Monitor bridge.
        if (now - _lastEditorGrantMilliseconds >= 2500 && !string.IsNullOrWhiteSpace(activeScene))
        {
            _lastEditorGrantMilliseconds = now;
            LayoutRow? layout = FindLayoutByScene(activeScene);
            if (layout is not null && IsOwnerOrAdminOrBuilder(connection, layout.PlotId))
                TryInvokeReducer(connection, "GrantRiftWorldCloudPlotSceneAccess", layout.PlotId);
        }

        ApplyCloudRevisionToOpenSceneIfNeeded(world);
    }

    private static void InstallSceneProviders()
    {
        if (_providersInstalled) return;
        SceneManager.CloudSceneExistsProvider = scene => FindLayoutByScene(scene) is not null;
        SceneManager.CloudSceneJsonProvider = GetCloudSceneJson;
        SceneManager.CloudSceneOpenedProvider = OnCloudSceneOpened;
        SceneManager.SceneSaved += OnLocalSceneSaved;
        WorldLayout.CloudSizeResolver = scene =>
        {
            LayoutRow? layout = FindLayoutByScene(scene);
            return layout is null ? (false, 0f, 0f) : (true, layout.SizeX, layout.SizeZ);
        };
        _providersInstalled = true;
    }

    private static string? GetCloudSceneJson(string sceneName)
    {
        LayoutRow? layout = FindLayoutByScene(sceneName);
        if (layout is null) return null;
        if (IsConnectionReady(_lastConnection) && FullSceneJson.TryGetValue(layout.PlotId, out string? full)) return full;
        return PreviewSceneJson.TryGetValue(layout.PlotId, out string? preview) ? preview : layout.PreviewJson;
    }

    private static void OnCloudSceneOpened(string sceneName, string json)
    {
        LayoutRow? layout = FindLayoutByScene(sceneName);
        if (layout is null) return;
        if (FullSceneJson.TryGetValue(layout.PlotId, out string? full) && string.Equals(full, json, StringComparison.Ordinal))
        {
            lock (Sync) PreviewOpenedPlotIds.Remove(layout.PlotId);
        }
        else
        {
            lock (Sync) PreviewOpenedPlotIds.Add(layout.PlotId);
        }
    }

    private static LayoutRow? FindLayoutByScene(string sceneName)
    {
        string normalized = SceneManager.NameOf(sceneName);
        lock (Sync) return _layoutsByScene.TryGetValue(normalized, out LayoutRow? value) ? value : null;
    }

    private static void RefreshPublicLayoutCache(DbConnection connection)
    {
        List<object> rows = ReadRows(connection, "RiftWorldCloudPlotSceneLayout");
        var byPlot = new Dictionary<string, LayoutRow>(StringComparer.Ordinal);
        var byScene = new Dictionary<string, LayoutRow>(StringComparer.OrdinalIgnoreCase);
        foreach (object row in rows)
        {
            string plotId = ReadString(row, "PlotId");
            string sceneId = SceneManager.NameOf(ReadString(row, "SceneId"));
            if (plotId.Length == 0 || sceneId.Length == 0) continue;
            var layout = new LayoutRow(plotId, sceneId,
                ReadInt(row, "WorldX"), ReadInt(row, "WorldY"),
                ReadFloat(row, "SizeX", 60f), ReadFloat(row, "SizeZ", 60f),
                ReadUlong(row, "Revision"), ReadString(row, "Sha256"), ReadString(row, "PublicPreviewJson"));
            byPlot[plotId] = layout;
            byScene[sceneId] = layout;
            if (!string.IsNullOrWhiteSpace(layout.PreviewJson)) PreviewSceneJson[plotId] = layout.PreviewJson;
        }

        lock (Sync)
        {
            _layoutsByPlot = byPlot;
            _layoutsByScene = byScene;
        }

        foreach (var pending in PendingUploads.ToArray())
        {
            if (byPlot.TryGetValue(pending.Key, out LayoutRow? committed) &&
                string.Equals(committed.Sha256, pending.Value.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                _status = "Maincloud confirmed plot scene " + committed.PlotId + " at revision " + committed.Revision + ".";
                Log(_status);
                PendingUploads.TryRemove(pending.Key, out _);
            }
            else if (Environment.TickCount64 - pending.Value.StartedAtMilliseconds > 180000)
            {
                PendingUploads.TryRemove(pending.Key, out _);
                Log("Upload confirmation timed out for " + pending.Key + "; check the server reducer status and try again if needed.");
            }
        }

        foreach (string oldPlotId in PreviewSceneJson.Keys.ToArray())
            if (!byPlot.ContainsKey(oldPlotId)) PreviewSceneJson.TryRemove(oldPlotId, out _);
        foreach (string oldPlotId in FullSceneJson.Keys.ToArray())
        {
            if (!byPlot.TryGetValue(oldPlotId, out LayoutRow? layout) ||
                !TryReadCachedRevision(oldPlotId, out ulong cachedRevision) || cachedRevision != layout.Revision)
                FullSceneJson.TryRemove(oldPlotId, out _);
        }
    }

    private static readonly ConcurrentDictionary<string, ulong> CachedRevisions = new(StringComparer.Ordinal);
    private sealed record PendingSceneSave(string Json, float SizeX, float SizeZ);
    private static readonly ConcurrentDictionary<string, PendingSceneSave> PendingSceneSaves = new(StringComparer.OrdinalIgnoreCase);
    private static long _lastPendingSaveFlushMilliseconds;

    private static bool TryReadCachedRevision(string plotId, out ulong revision) => CachedRevisions.TryGetValue(plotId, out revision);

    private static void RefreshPrivateSceneCache(DbConnection connection)
    {
        List<object> rows = ReadRows(connection, "RiftWorldCloudMyPlotSceneChunks");
        var currentlyAuthorized = new HashSet<string>(rows.Select(row => ReadString(row, "PlotId")), StringComparer.Ordinal);
        foreach (string cachedPlotId in FullSceneJson.Keys.ToArray())
        {
            if (!currentlyAuthorized.Contains(cachedPlotId))
            {
                FullSceneJson.TryRemove(cachedPlotId, out _);
                CachedRevisions.TryRemove(cachedPlotId, out _);
            }
        }
        if (rows.Count == 0) return;

        foreach (var group in rows.GroupBy(row => ReadString(row, "PlotId"), StringComparer.Ordinal))
        {
            string plotId = group.Key;
            if (plotId.Length == 0) continue;
            var first = group.First();
            ulong revision = ReadUlong(first, "Revision");
            uint chunkCount = ReadUInt(first, "ChunkCount");
            string expectedHash = ReadString(first, "Sha256");
            if (chunkCount == 0 || group.Count() != chunkCount) continue;

            var ordered = group.OrderBy(row => ReadUInt(row, "ChunkIndex")).ToList();
            var bytes = new List<byte>();
            bool valid = true;
            for (int index = 0; index < ordered.Count; index++)
            {
                if (ReadUInt(ordered[index], "ChunkIndex") != checked((uint)index)) { valid = false; break; }
                try { bytes.AddRange(Convert.FromBase64String(ReadString(ordered[index], "PayloadBase64"))); }
                catch (FormatException) { valid = false; break; }
                if (bytes.Count > 12 * 1024 * 1024) { valid = false; break; }
            }
            if (!valid) continue;
            byte[] raw = bytes.ToArray();
            string hash = Convert.ToHexString(SHA256.HashData(raw));
            if (!string.Equals(hash, expectedHash, StringComparison.OrdinalIgnoreCase)) continue;
            string json;
            try { json = new UTF8Encoding(false, true).GetString(raw); }
            catch (DecoderFallbackException) { continue; }
            try { _ = JsonNode.Parse(json); }
            catch { continue; }

            LayoutRow? layout = FindLayoutByPlot(plotId);
            if (layout is not null && layout.Revision != revision) continue;
            FullSceneJson[plotId] = json;
            CachedRevisions[plotId] = revision;
        }
    }

    private static LayoutRow? FindLayoutByPlot(string plotId)
    {
        lock (Sync) return _layoutsByPlot.TryGetValue(plotId, out LayoutRow? value) ? value : null;
    }

    private static void SyncLocalWorldMap()
    {
        LayoutRow[] layouts;
        lock (Sync) layouts = _layoutsByPlot.Values.ToArray();
        foreach (LayoutRow layout in layouts)
        {
            Chunk? current = WorldLayout.Of(layout.SceneId);
            if (current is null || current.X != layout.WorldX || current.Y != layout.WorldY)
                WorldLayout.Place(layout.SceneId, layout.WorldX, layout.WorldY);
            var buildScene = SceneManager.Config.Scenes.FirstOrDefault(s =>
                string.Equals(SceneManager.NameOf(s.Path), layout.SceneId, StringComparison.OrdinalIgnoreCase));
            bool changed = false;
            if (buildScene is null)
            {
                SceneManager.Config.Scenes.Add(new BuildScene { Path = SceneManager.BuildPathFor(layout.SceneId), Enabled = true });
                changed = true;
            }
            else if (!buildScene.Enabled)
            {
                // A cloud-backed plot must be in Build Settings so the same plot
                // scene is included in every player's WorldStreamer candidate set.
                buildScene.Enabled = true;
                changed = true;
            }
            if (changed)
            {
                try { SceneManager.SaveConfig(); }
                catch (IOException ex) { Log("Could not sync BuildSettings.json: " + ex.Message); }
            }
        }
    }

    private static void ApplyCloudRevisionToOpenSceneIfNeeded(World world)
    {
        if (world.PlayMode || !world.TryGetCamera(out _)) return;
        LayoutRow? layout = FindLayoutByScene(SceneManager.CurrentName);
        if (layout is null || !FullSceneJson.TryGetValue(layout.PlotId, out string? full)) return;
        // Only auto-replace a scene that was opened from its safe preview. Do not
        // overwrite an editor's later unsaved changes when a remote revision arrives.
        bool wasPreview;
        lock (Sync) wasPreview = PreviewOpenedPlotIds.Contains(layout.PlotId);
        if (!wasPreview) return;
        string marker = layout.PlotId + ":" + layout.Revision.ToString(CultureInfo.InvariantCulture);
        if (string.Equals(_lastAppliedEditorScene, marker, StringComparison.Ordinal)) return;
        try
        {
            Vector3 oldPosition = Vector3.Zero;
            Vector3 oldRotation = Vector3.Zero;
            bool hadCamera = world.TryGetCamera(out var oldCamera);
            if (hadCamera) { oldPosition = oldCamera.Transform.Position; oldRotation = oldCamera.Transform.EulerAngles; }
            SceneManager.Open(world, layout.SceneId);
            if (hadCamera && world.TryGetCamera(out var newCamera))
            {
                newCamera.Transform.Position = oldPosition;
                newCamera.Transform.EulerAngles = oldRotation;
            }
            _lastAppliedEditorScene = marker;
        }
        catch (Exception ex) { Log("Cloud scene refresh failed: " + ex.GetBaseException().Message); }
    }
    private static string _lastAppliedEditorScene = string.Empty;

    public static void DrawPanel(PanelBuilder ui, EditorApi? editor, WorldPlotParcel plot, DbConnection connection)
    {
        ui.Separator();
        ui.Heading("RIFTWORLD MAIN CLOUD  /  PLOT SCENE");
        ui.Dim("The main RiftWorld database owns the complete scene revision. Other clients load the same cloud scene after gate admission.");
        LayoutRow? layout = FindLayoutByPlot(plot.PlotId);
        if (layout is null)
            ui.Label("CLOUD STATUS  NOT UPLOADED YET");
        else
            ui.Label("CLOUD STATUS  REVISION " + layout.Revision.ToString(CultureInfo.InvariantCulture) + "  /  " + layout.SceneId);
        bool activeSceneMatches = string.Equals(SceneManager.CurrentName, plot.SceneId, StringComparison.OrdinalIgnoreCase);
        ui.Dim(activeSceneMatches ? "Selected plot scene is open." : "Open this plot's scene before saving the current editor world.");
        bool canWrite = CanWriteScene(connection, plot);
        if (ui.Button("SAVE CURRENT PLOT SCENE TO MAIN CLOUD"))
        {
            try
            {
                if (!activeSceneMatches) _status = "Open the selected plot scene first.";
                else if (!canWrite) _status = "The connected identity is not the plot owner, an authorized builder, or a RiftWorld administrator.";
                else if (editor is null) _status = "The SharpEngine editor world is unavailable.";
                else UploadSceneJson(connection, plot.PlotId, plot.SceneId, SceneSerializer.Save(editor.World), editor.World.SizeX, editor.World.SizeZ);
            }
            catch (Exception ex) { _status = "Maincloud scene save failed: " + ex.GetBaseException().Message; Log(_status); }
        }
        if (RiftWorldAdminSession.CanAdmin && ui.Button("OVERWRITE CLOUD FROM ALL LOCAL PLOT SCENES"))
            UploadAllLocalPlotScenes(connection);
        ui.Dim(_status);
        ui.Dim("Private chunks are visible only through the sender-scoped scene view after server-validated gate access. The public preview contains the main camera, Ground, public-folder objects and gate markers.");
        ui.Dim("WARNING: the all-local upload intentionally replaces existing cloud revisions. Use only when every local plot file is the version you want to publish.");
        if (LegacyAsyncIdcEnabled)
            ui.Dim("Legacy Async IDC scene delivery is explicitly enabled by RIFTWORLD_ENABLE_ASYNC_IDC_SCENE_UPLOAD=1.");
    }

    private static void OnLocalSceneSaved(string sceneName, string json, float sizeX, float sizeZ)
    {
        string normalized = SceneManager.NameOf(sceneName);
        if (normalized.Length == 0 || string.IsNullOrWhiteSpace(json)) return;
        PendingSceneSaves[normalized] = new PendingSceneSave(json, sizeX, sizeZ);
    }

    private static void FlushPendingSceneSaves(DbConnection connection)
    {
        foreach (var pending in PendingSceneSaves.ToArray())
        {
            try
            {
                WorldPlotParcel? plot = connection.Db.WorldPlotParcel.Iter()
                    .FirstOrDefault(row => string.Equals(row.SceneId, pending.Key, StringComparison.OrdinalIgnoreCase));
                if (plot is null) continue; // CreateWorldPlot may still be queued on this connection.
                if (!CanWriteScene(connection, plot))
                {
                    PendingSceneSaves.TryRemove(pending.Key, out _);
                    continue;
                }

                string contentHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(pending.Value.Json)));
                LayoutRow? existing = FindLayoutByPlot(plot.PlotId);
                if (existing is not null && string.Equals(existing.Sha256, contentHash, StringComparison.OrdinalIgnoreCase))
                {
                    PendingSceneSaves.TryRemove(pending.Key, out _);
                    continue;
                }

                UploadSceneJson(connection, plot.PlotId, plot.SceneId, pending.Value.Json,
                    pending.Value.SizeX, pending.Value.SizeZ);
                PendingSceneSaves.TryRemove(pending.Key, out _);
            }
            catch (Exception ex)
            {
                _status = "Automatic Maincloud scene save is queued for retry: " + ex.GetBaseException().Message;
                Log(_status);
            }
        }
    }

    public static void UploadCurrentScene(DbConnection connection, World world, WorldPlotParcel plot)
    {
        try
        {
            if (!string.Equals(SceneManager.CurrentName, plot.SceneId, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Open the selected plot's scene before uploading it.");
            UploadSceneJson(connection, plot.PlotId, plot.SceneId, SceneSerializer.Save(world), world.SizeX, world.SizeZ);
        }
        catch (Exception ex)
        {
            _status = "Maincloud scene upload failed: " + ex.GetBaseException().Message;
            Log(_status);
        }
    }

    public static void UploadSceneFile(DbConnection connection, string plotId, string sceneId)
    {
        try
        {
            string file = SceneManager.FileFor(sceneId);
            if (!File.Exists(file)) throw new FileNotFoundException("Local plot scene file was not found.", file);
            var (sizeX, sizeZ) = WorldLayout.SizeOf(sceneId);
            UploadSceneJson(connection, plotId, sceneId, File.ReadAllText(file), sizeX, sizeZ);
        }
        catch (Exception ex) { _status = "Maincloud scene upload failed: " + ex.GetBaseException().Message; Log(_status); }
    }

    private static void UploadOneMissingLocalPlotScene(DbConnection connection)
    {
        foreach (WorldPlotParcel plot in connection.Db.WorldPlotParcel.Iter().OrderBy(row => row.PlotId, StringComparer.Ordinal))
        {
            if (string.IsNullOrWhiteSpace(plot.SceneId) || FindLayoutByPlot(plot.PlotId) is not null || PendingUploads.ContainsKey(plot.PlotId))
                continue;
            if (!CanWriteScene(connection, plot)) continue;
            string file = SceneManager.FileFor(plot.SceneId);
            if (!File.Exists(file)) continue;
            try
            {
                string json = File.ReadAllText(file);
                var (sizeX, sizeZ) = WorldLayout.SizeOf(plot.SceneId);
                UploadSceneJson(connection, plot.PlotId, plot.SceneId, json, sizeX, sizeZ);
                _status = "Initial Maincloud migration queued for " + plot.PlotId + ".";
            }
            catch (Exception ex)
            {
                _status = "Initial Maincloud migration paused for " + plot.PlotId + ": " + ex.GetBaseException().Message;
                Log(_status);
            }
            break;
        }
    }

    private static void UploadAllLocalPlotScenes(DbConnection connection)
    {
        int uploaded = 0;
        int skipped = 0;
        foreach (WorldPlotParcel plot in connection.Db.WorldPlotParcel.Iter())
        {
            if (string.IsNullOrWhiteSpace(plot.SceneId)) { skipped++; continue; }
            string file = SceneManager.FileFor(plot.SceneId);
            if (!File.Exists(file) || PendingUploads.ContainsKey(plot.PlotId)) { skipped++; continue; }
            try
            {
                var (sizeX, sizeZ) = WorldLayout.SizeOf(plot.SceneId);
                UploadSceneJson(connection, plot.PlotId, plot.SceneId, File.ReadAllText(file), sizeX, sizeZ);
                uploaded++;
            }
            catch (Exception ex)
            {
                skipped++;
                Log("Could not queue " + plot.PlotId + ": " + ex.GetBaseException().Message);
            }
        }
        _status = "Maincloud upload requests queued for " + uploaded + " local plot scene(s); skipped " + skipped + ". Verify each public layout revision after the database applies the reducers.";
        Log(_status);
    }

    private static void UploadSceneJson(DbConnection connection, string plotId, string sceneId, string json, float sizeX, float sizeZ)
    {
        string sessionId = Guid.NewGuid().ToString("N");
        byte[] bytes = Encoding.UTF8.GetBytes(json);
        if (bytes.Length == 0 || bytes.Length > 12 * 1024 * 1024)
            throw new InvalidOperationException("Scene JSON must be between 1 byte and 12 MB.");
        string hash = Convert.ToHexString(SHA256.HashData(bytes));
        if (!PendingUploads.TryAdd(plotId, new PendingUpload(hash, Environment.TickCount64)))
            throw new InvalidOperationException("A Maincloud scene upload is already pending for this plot.");
        try
        {
            var layout = WorldLayout.Of(sceneId) ?? WorldLayout.Ensure(sceneId);
            uint chunkCount = checked((uint)((bytes.Length + ChunkBytes - 1) / ChunkBytes));
            InvokeReducer(connection, "BeginRiftWorldCloudPlotSceneSave", sessionId, plotId, sceneId,
                chunkCount, hash, layout.X, layout.Y, sizeX, sizeZ);
            for (uint index = 0; index < chunkCount; index++)
            {
                int offset = checked((int)index * ChunkBytes);
                int length = Math.Min(ChunkBytes, bytes.Length - offset);
                string payload = Convert.ToBase64String(bytes, offset, length);
                InvokeReducer(connection, "PutRiftWorldCloudPlotSceneChunk", sessionId, index, payload);
            }
            InvokeReducer(connection, "CommitRiftWorldCloudPlotSceneSave", sessionId);
            _status = "Upload transaction queued: " + plotId + " / " + chunkCount + " chunk(s). Waiting for the Maincloud layout revision to update.";
            Log(_status);
        }
        catch
        {
            PendingUploads.TryRemove(plotId, out _);
            try { InvokeReducer(connection, "AbortRiftWorldCloudPlotSceneSave", sessionId); } catch { }
            throw;
        }
    }

    public static bool RequestPlotSceneAccess(DbConnection connection, string plotId, out string error)
    {
        try
        {
            InvokeReducer(connection, "GrantRiftWorldCloudPlotSceneAccess", plotId);
            error = string.Empty;
            return true;
        }
        catch (Exception ex)
        {
            error = ex.GetBaseException().Message;
            return false;
        }
    }

    private static bool CanWriteScene(DbConnection connection, WorldPlotParcel plot)
    {
        try
        {
            string identity = GetConnectionIdentity(connection);
            if (plot.Owned && string.Equals(plot.Owner.ToString(), identity, StringComparison.OrdinalIgnoreCase)) return true;
            if (RiftWorldAdminSession.CanAdmin && ReferenceEquals(RiftWorldAdminSession.Connection, connection)) return true;
            if (connection.Db.WorldPlotCollaborator.Iter().Any(row =>
                string.Equals(row.PlotId, plot.PlotId, StringComparison.Ordinal) &&
                string.Equals(row.Collaborator.ToString(), identity, StringComparison.OrdinalIgnoreCase) && row.CanBuild)) return true;
            string memberKey = plot.PlotId.Length.ToString(CultureInfo.InvariantCulture) + ":" + plot.PlotId + identity;
            if (connection.Db.WorldPlotGateMember.MemberId.Find(memberKey) is WorldPlotGateMember member &&
                (string.Equals(member.Role, "builder", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(member.Role, "manager", StringComparison.OrdinalIgnoreCase))) return true;
            long now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 1000L;
            return connection.Db.WorldPlotGateInvitation.Iter().Any(invitation =>
                string.Equals(invitation.PlotId, plot.PlotId, StringComparison.Ordinal) &&
                string.Equals(invitation.TargetIdentity, identity, StringComparison.OrdinalIgnoreCase) &&
                (string.Equals(invitation.Role, "builder", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(invitation.Role, "manager", StringComparison.OrdinalIgnoreCase)) &&
                !invitation.Revoked && invitation.ExpiresUnixMicroseconds > now);
        }
        catch { return false; }
    }

    private static bool IsOwnerOrAdminOrBuilder(DbConnection connection, string plotId)
    {
        try
        {
            WorldPlotParcel? plot = connection.Db.WorldPlotParcel.Iter().FirstOrDefault(p => p.PlotId == plotId);
            if (plot is null) return false;
            return CanWriteScene(connection, plot);
        }
        catch { return false; }
    }

    private static bool IsConnectionReady(DbConnection? connection)
    {
        if (connection is null) return false;
        if (NetClient.Current is { Ready: true, Conn: not null } player && ReferenceEquals(player.Conn, connection))
            return true;
        return RiftWorldAdminSession.IsSubscribed && ReferenceEquals(RiftWorldAdminSession.Connection, connection);
    }

    private static string GetConnectionIdentity(DbConnection connection)
    {
        try
        {
            if (NetClient.Current is { Conn: not null } player && ReferenceEquals(player.Conn, connection))
                return player.Identity;
            if (ReferenceEquals(RiftWorldAdminSession.Connection, connection))
                return RiftWorldAdminSession.Identity;
            object? client = connection.GetType().GetProperty("Identity", BindingFlags.Instance | BindingFlags.Public)?.GetValue(connection);
            return Convert.ToString(client, CultureInfo.InvariantCulture) ?? string.Empty;
        }
        catch { return string.Empty; }
    }

    private static void InvokeReducer(DbConnection connection, string reducerName, params object?[] arguments)
    {
        object reducers = connection.Reducers;
        MethodInfo? method = reducers.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .FirstOrDefault(candidate => string.Equals(candidate.Name, reducerName, StringComparison.Ordinal)
                && candidate.GetParameters().Length == arguments.Length);
        if (method is null)
            throw new InvalidOperationException("Generated Maincloud bindings do not contain reducer '" + reducerName + "'. Regenerate WorldStreamCSharpBindings from the main module, then rebuild Game3D.");
        try { method.Invoke(reducers, arguments); }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        { throw new InvalidOperationException(ex.InnerException.GetBaseException().Message, ex.InnerException); }
    }

    private static bool TryInvokeReducer(DbConnection connection, string reducerName, params object?[] arguments)
    {
        try { InvokeReducer(connection, reducerName, arguments); return true; }
        catch (Exception ex) { Log("Reducer " + reducerName + " not ready: " + ex.GetBaseException().Message); return false; }
    }

    private static List<object> ReadRows(DbConnection connection, string accessor)
    {
        try
        {
            object? handle = FindMember(connection.Db, accessor);
            if (handle is null) handle = FindMember(FindMember(connection.Db, "Views"), accessor);
            if (handle is null) handle = FindMember(connection, accessor);
            if (handle is null) handle = FindMember(FindMember(connection, "Views"), accessor);
            if (handle is null) return new List<object>();
            MethodInfo? iter = handle.GetType().GetMethod("Iter", BindingFlags.Instance | BindingFlags.Public,
                binder: null, types: Type.EmptyTypes, modifiers: null);
            if (iter?.Invoke(handle, null) is not IEnumerable rows) return new List<object>();
            var output = new List<object>();
            foreach (object? row in rows) if (row is not null) output.Add(row);
            return output;
        }
        catch (Exception ex) { Log("Could not read " + accessor + ": " + ex.GetBaseException().Message); return new List<object>(); }
    }

    private static object? FindMember(object? target, string name)
    {
        if (target is null) return null;
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public;
        return target.GetType().GetProperty(name, flags)?.GetValue(target)
            ?? target.GetType().GetField(name, flags)?.GetValue(target);
    }

    private static object? GetMember(object row, string name) => FindMember(row, name);
    private static string ReadString(object row, string name) => Convert.ToString(GetMember(row, name), CultureInfo.InvariantCulture) ?? string.Empty;
    private static int ReadInt(object row, string name) => Convert.ToInt32(GetMember(row, name) ?? 0, CultureInfo.InvariantCulture);
    private static uint ReadUInt(object row, string name) => Convert.ToUInt32(GetMember(row, name) ?? 0, CultureInfo.InvariantCulture);
    private static ulong ReadUlong(object row, string name) => Convert.ToUInt64(GetMember(row, name) ?? 0, CultureInfo.InvariantCulture);
    private static float ReadFloat(object row, string name, float fallback) =>
        Convert.ToSingle(GetMember(row, name) ?? fallback, CultureInfo.InvariantCulture);

    private static void Log(string message)
    {
        try { RiftWorldAdminSession.LogMessage("[MAIN CLOUD SCENES] " + message); }
        catch { Console.WriteLine("[MAIN CLOUD SCENES] " + message); }
    }
}
