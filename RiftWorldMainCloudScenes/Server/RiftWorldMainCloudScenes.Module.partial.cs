// RIFTWORLD_MAINCLOUD_PLOT_SCENES_V1
// Additive extension for the existing RiftWorld main SpacetimeDB module.
// Complete scene JSON is stored in PRIVATE tables. Only a filtered public preview
// and world-map metadata are public. Scene chunks are exposed through a per-sender
// View after both the legacy Gate Monitor and the explicit plot policy approve.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using SpacetimeDB;

public static partial class Module
{
    private const int RiftWorldCloudSceneChunkBase64MaxChars = 32768;
    private const int RiftWorldCloudSceneMaxChunks = 600;
    private const int RiftWorldCloudSceneMaxBytes = 12 * 1024 * 1024;
    private const int RiftWorldCloudScenePreviewMaxChars = 65536;
    private const long RiftWorldCloudSceneLegacyTicketLifetimeMicros = 45L * 1_000_000L;
    private const long RiftWorldCloudScenePendingLifetimeMicros = 45L * 1_000_000L;
    private const long RiftWorldCloudSceneReadLeaseMicros = 20L * 1_000_000L;

    // PRIVATE: complete immutable scene revisions.
    [SpacetimeDB.Table(Accessor = "RiftWorldCloudPlotSceneHead", Public = false)]
    public partial struct RiftWorldCloudPlotSceneHead
    {
        [SpacetimeDB.PrimaryKey] public string PlotId;
        public string SceneId;
        public ulong Revision;
        public uint ChunkCount;
        public uint TotalBytes;
        public string Sha256;
        public int WorldX;
        public int WorldY;
        public float SizeX;
        public float SizeZ;
        public long UpdatedUnixMicroseconds;
    }

    [SpacetimeDB.Table(Accessor = "RiftWorldCloudPlotSceneChunk", Public = false)]
    public partial struct RiftWorldCloudPlotSceneChunk
    {
        [SpacetimeDB.PrimaryKey] public string ChunkKey;
        [SpacetimeDB.Index.BTree] public string PlotId;
        [SpacetimeDB.Index.BTree] public string SessionId;
        public string SceneId;
        public ulong Revision;
        public uint ChunkIndex;
        public string PayloadBase64;
    }

    [SpacetimeDB.Table(Accessor = "RiftWorldCloudPlotSceneUploadSession", Public = false)]
    public partial struct RiftWorldCloudPlotSceneUploadSession
    {
        [SpacetimeDB.PrimaryKey] public string SessionId;
        [SpacetimeDB.Index.BTree] public string PlotId;
        public string SceneId;
        public Identity Uploader;
        public ulong Revision;
        public uint ChunkCount;
        public string ExpectedSha256;
        public int WorldX;
        public int WorldY;
        public float SizeX;
        public float SizeZ;
        public long ExpiresUnixMicroseconds;
        public long StartedUnixMicroseconds;
    }

    // PRIVATE scheduled cleanup for disconnected/abandoned uploads.
    [SpacetimeDB.Table(
        Accessor = "RiftWorldCloudPlotSceneUploadSessionExpiry",
        Public = false,
        Scheduled = nameof(ExpireRiftWorldCloudPlotSceneUploadSession),
        ScheduledAt = nameof(ScheduledAt))]
    public partial struct RiftWorldCloudPlotSceneUploadSessionExpiry
    {
        [SpacetimeDB.PrimaryKey, SpacetimeDB.AutoInc] public ulong ScheduledId;
        public string SessionId;
        public ScheduleAt ScheduledAt;
    }

    // PRIVATE: one-time proof emitted only by the existing legacy gate reducer
    // after all its existing item/key/rarity/object checks have passed.
    [SpacetimeDB.Table(Accessor = "RiftWorldCloudSceneLegacyAdmissionTicket", Public = false)]
    public partial struct RiftWorldCloudSceneLegacyAdmissionTicket
    {
        [SpacetimeDB.PrimaryKey] public string TicketKey;
        public string PlotId;
        public Identity PlayerIdentity;
        public ulong GateRevision;
        public long ExpiresUnixMicroseconds;
    }

    // PRIVATE: per-player scene grants. No full scene geometry is placed in a
    // public table. The public View below filters rows by ctx.Sender.
    [SpacetimeDB.Table(Accessor = "RiftWorldCloudPlotSceneAccess", Public = false)]
    public partial struct RiftWorldCloudPlotSceneAccess
    {
        [SpacetimeDB.PrimaryKey] public string AccessKey;
        [SpacetimeDB.Index.BTree] public string PlotId;
        [SpacetimeDB.Index.BTree] public Identity PlayerIdentity;
        public string SceneId;
        public string Role; // owner | admin | builder | visitor | pending
        public ulong SceneRevision;
        public ulong GateRevision;
        public long PolicyStamp;
        public long PendingUntilUnixMicroseconds;
        public long GrantedUnixMicroseconds;
        public long ExpiresUnixMicroseconds;
    }

    // PRIVATE scheduled lease cleanup. The sender-scoped ViewContext has no
    // clock, so this scheduled reducer removes expired grants even when a client
    // disconnects or deliberately stops refreshing its lease.
    [SpacetimeDB.Table(
        Accessor = "RiftWorldCloudPlotSceneAccessLeaseExpiry",
        Public = false,
        Scheduled = nameof(ExpireRiftWorldCloudPlotSceneAccessLease),
        ScheduledAt = nameof(ScheduledAt))]
    public partial struct RiftWorldCloudPlotSceneAccessLeaseExpiry
    {
        [SpacetimeDB.PrimaryKey, SpacetimeDB.AutoInc] public ulong ScheduledId;
        public string AccessKey;
        public ScheduleAt ScheduledAt;
    }

    // PUBLIC: safe map metadata + sanitized preview only. Commit builds this
    // preview on the server from Ground / WorldPlots/Public / gate-marker objects.
    [SpacetimeDB.Table(Accessor = "RiftWorldCloudPlotSceneLayout", Public = true)]
    public partial struct RiftWorldCloudPlotSceneLayout
    {
        [SpacetimeDB.PrimaryKey] public string PlotId;
        public string SceneId;
        public int WorldX;
        public int WorldY;
        public float SizeX;
        public float SizeZ;
        public ulong Revision;
        public string Sha256;
        public string PublicPreviewJson;
        public long UpdatedUnixMicroseconds;
    }

    [SpacetimeDB.Type]
    public partial struct RiftWorldCloudPlotSceneChunkViewRow
    {
        public string PlotId;
        public string SceneId;
        public ulong Revision;
        public uint ChunkIndex;
        public uint ChunkCount;
        public string Sha256;
        public string PayloadBase64;
    }

    private static long RiftWorldCloudNow(ReducerContext ctx) =>
        Convert.ToInt64(ctx.Timestamp.MicrosecondsSinceUnixEpoch, CultureInfo.InvariantCulture);

    private static string RiftWorldCloudAccessKey(string plotId, Identity identity) =>
        plotId.Length.ToString(CultureInfo.InvariantCulture) + ":" + plotId + ":" + identity.ToString();

    private static string RiftWorldCloudTicketKey(string plotId, Identity identity) =>
        RiftWorldCloudAccessKey(plotId, identity);

    private static bool RiftWorldCloudIsAdmin(ReducerContext ctx) =>
        ctx.Db.WorldPlotAdmin.Iter().Any(row => row.Identity == ctx.Sender);

    private static bool RiftWorldCloudIsPlotBuilder(ReducerContext ctx, string plotId)
    {
        string identity = ctx.Sender.ToString();
        string key = plotId + ":" + identity;
        var collaborator = ctx.Db.WorldPlotCollaborator.CollaboratorKey.Find(key);
        if (collaborator is WorldPlotCollaborator row && row.CanBuild) return true;

        // Gate members with builder/manager roles can edit the scene too.
        string memberKey = WorldPlotGateMemberKey(plotId, identity);
        var member = ctx.Db.WorldPlotGateMember.MemberId.Find(memberKey);
        if (member is WorldPlotGateMember memberRow &&
            (string.Equals(memberRow.Role, "builder", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(memberRow.Role, "manager", StringComparison.OrdinalIgnoreCase))) return true;

        // Invitations are rechecked by RefreshMyRiftWorldCloudPlotSceneAccess. The
        // short scene-access lease is scheduled to expire if the client disconnects.
        long now = RiftWorldCloudNow(ctx);
        return ctx.Db.WorldPlotGateInvitation.Iter().Any(invitation =>
            invitation.PlotId == plotId &&
            string.Equals(invitation.TargetIdentity, identity, StringComparison.OrdinalIgnoreCase) &&
            (string.Equals(invitation.Role, "builder", StringComparison.OrdinalIgnoreCase) ||
             string.Equals(invitation.Role, "manager", StringComparison.OrdinalIgnoreCase)) &&
            !invitation.Revoked && invitation.ExpiresUnixMicroseconds > now);
    }

    private static bool RiftWorldCloudIsPlotManager(ReducerContext ctx, string plotId)
    {
        string identity = ctx.Sender.ToString();
        string memberKey = WorldPlotGateMemberKey(plotId, identity);
        var member = ctx.Db.WorldPlotGateMember.MemberId.Find(memberKey);
        if (member is WorldPlotGateMember row &&
            string.Equals(row.Role, "manager", StringComparison.OrdinalIgnoreCase)) return true;
        return ctx.Db.WorldPlotGateInvitation.Iter().Any(row =>
            row.PlotId == plotId &&
            string.Equals(row.TargetIdentity, identity, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(row.Role, "manager", StringComparison.OrdinalIgnoreCase) &&
            !row.Revoked && row.ExpiresUnixMicroseconds > RiftWorldCloudNow(ctx));
    }

    private static WorldPlotParcel RiftWorldCloudFindPlot(ReducerContext ctx, string plotId)
    {
        if (string.IsNullOrWhiteSpace(plotId) || plotId.Length > 64)
            throw new Exception("A valid RiftWorld plot ID is required.");
        if (ctx.Db.WorldPlotParcel.PlotId.Find(plotId) is not WorldPlotParcel plot)
            throw new Exception("RiftWorld plot was not found: " + plotId);
        return plot;
    }

    private static void RiftWorldCloudRequireSceneEditor(ReducerContext ctx, WorldPlotParcel plot)
    {
        bool owner = plot.Owned && plot.Owner == ctx.Sender;
        if (!owner && !RiftWorldCloudIsAdmin(ctx) &&
            !RiftWorldCloudIsPlotBuilder(ctx, plot.PlotId) && !RiftWorldCloudIsPlotManager(ctx, plot.PlotId))
            throw new Exception("Only this plot's owner, an authorized builder/manager or a RiftWorld administrator can publish its scene.");
    }

    private static ulong RiftWorldCloudCurrentGateRevision(ReducerContext ctx, string plotId)
    {
        var row = ctx.Db.WorldPlotGateMonitor.PlotId.Find(plotId);
        return row is WorldPlotGateMonitor monitor ? monitor.Revision : 0UL;
    }

    private static long RiftWorldCloudCurrentPolicyStamp(ReducerContext ctx, string plotId)
    {
        var row = ctx.Db.WorldPlotGatePolicy.PlotId.Find(plotId);
        return row is WorldPlotGatePolicy policy ? policy.UpdatedUnixMicroseconds : 0L;
    }

    private static bool RiftWorldCloudHasBlock(ReducerContext ctx, string plotId, Identity identity) =>
        WorldPlotGatePresenceFindBlock(ctx, plotId, identity.ToString()) is not null;

    private static long RiftWorldCloudSceneAccessExpiry(string role, long pendingUntil, long now)
    {
        long leaseExpiry = checked(now + RiftWorldCloudSceneReadLeaseMicros);
        return string.Equals(role, "pending", StringComparison.Ordinal)
            ? Math.Min(leaseExpiry, pendingUntil)
            : leaseExpiry;
    }

    private static void RiftWorldCloudScheduleSceneAccessExpiry(
        ReducerContext ctx, string accessKey, long expiresUnixMicroseconds, long now)
    {
        long delay = Math.Max(1L, expiresUnixMicroseconds - now);
        ctx.Db.RiftWorldCloudPlotSceneAccessLeaseExpiry.Insert(new RiftWorldCloudPlotSceneAccessLeaseExpiry
        {
            ScheduledId = 0,
            AccessKey = accessKey,
            ScheduledAt = new ScheduleAt.Time(ctx.Timestamp + new TimeDuration(delay))
        });
    }

    [SpacetimeDB.Reducer]
    public static void ExpireRiftWorldCloudPlotSceneAccessLease(
        ReducerContext ctx, RiftWorldCloudPlotSceneAccessLeaseExpiry expiry)
    {
        if (ctx.Sender != ctx.DatabaseIdentity)
            throw new Exception("Maincloud scene access lease expiry is scheduler-only.");
        var access = ctx.Db.RiftWorldCloudPlotSceneAccess.AccessKey.Find(expiry.AccessKey);
        if (access is RiftWorldCloudPlotSceneAccess current &&
            current.ExpiresUnixMicroseconds <= RiftWorldCloudNow(ctx))
            ctx.Db.RiftWorldCloudPlotSceneAccess.Delete(current);
    }

    [SpacetimeDB.Reducer]
    public static void ExpireRiftWorldCloudPlotSceneUploadSession(
        ReducerContext ctx, RiftWorldCloudPlotSceneUploadSessionExpiry expiry)
    {
        if (ctx.Sender != ctx.DatabaseIdentity)
            throw new Exception("Maincloud scene upload-session expiry is scheduler-only.");
        var session = ctx.Db.RiftWorldCloudPlotSceneUploadSession.SessionId.Find(expiry.SessionId);
        if (session is RiftWorldCloudPlotSceneUploadSession current &&
            current.ExpiresUnixMicroseconds <= RiftWorldCloudNow(ctx))
        {
            foreach (var chunk in ctx.Db.RiftWorldCloudPlotSceneChunk.SessionId.Filter(current.SessionId).ToList())
                ctx.Db.RiftWorldCloudPlotSceneChunk.Delete(chunk);
            ctx.Db.RiftWorldCloudPlotSceneUploadSession.Delete(current);
        }
    }

    private static void RiftWorldCloudUpsertAccess(
        ReducerContext ctx, string plotId, string sceneId, string role,
        ulong sceneRevision, ulong gateRevision, long policyStamp, long pendingUntil, long now)
    {
        string key = RiftWorldCloudAccessKey(plotId, ctx.Sender);
        long expires = RiftWorldCloudSceneAccessExpiry(role, pendingUntil, now);
        // One active private plot scene per identity keeps the sender-scoped view
        // bounded; nearby plot scenes still use their sanitized public previews.
        foreach (var old in ctx.Db.RiftWorldCloudPlotSceneAccess.PlayerIdentity.Filter(ctx.Sender).ToList())
            ctx.Db.RiftWorldCloudPlotSceneAccess.Delete(old);
        ctx.Db.RiftWorldCloudPlotSceneAccess.Insert(new RiftWorldCloudPlotSceneAccess
        {
            AccessKey = key,
            PlotId = plotId,
            PlayerIdentity = ctx.Sender,
            SceneId = sceneId,
            Role = role,
            SceneRevision = sceneRevision,
            GateRevision = gateRevision,
            PolicyStamp = policyStamp,
            PendingUntilUnixMicroseconds = pendingUntil,
            GrantedUnixMicroseconds = now,
            ExpiresUnixMicroseconds = expires
        });
        RiftWorldCloudScheduleSceneAccessExpiry(ctx, key, expires, now);
    }

    /// <summary>
    /// Call ONLY from the success path of the existing RequestWorldPlotGateEntry reducer,
    /// after all legacy Gate Monitor rule checks have passed. This method is intentionally
    /// not a reducer and cannot be called directly by clients.
    /// </summary>
    public static void RiftWorldCloudRecordLegacyGateApproval(ReducerContext ctx, string plotId)
    {
        var plot = RiftWorldCloudFindPlot(ctx, plotId);
        ulong gateRevision = RiftWorldCloudCurrentGateRevision(ctx, plot.PlotId);
        long now = RiftWorldCloudNow(ctx);
        // Prune abandoned/expired tickets opportunistically; a ticket is single-use.
        foreach (var expired in ctx.Db.RiftWorldCloudSceneLegacyAdmissionTicket.Iter()
            .Where(row => row.ExpiresUnixMicroseconds <= now).ToList())
            ctx.Db.RiftWorldCloudSceneLegacyAdmissionTicket.Delete(expired);
        string key = RiftWorldCloudTicketKey(plot.PlotId, ctx.Sender);
        var old = ctx.Db.RiftWorldCloudSceneLegacyAdmissionTicket.TicketKey.Find(key);
        if (old is RiftWorldCloudSceneLegacyAdmissionTicket oldRow)
            ctx.Db.RiftWorldCloudSceneLegacyAdmissionTicket.Delete(oldRow);
        ctx.Db.RiftWorldCloudSceneLegacyAdmissionTicket.Insert(new RiftWorldCloudSceneLegacyAdmissionTicket
        {
            TicketKey = key,
            PlotId = plot.PlotId,
            PlayerIdentity = ctx.Sender,
            GateRevision = gateRevision,
            ExpiresUnixMicroseconds = checked(now + RiftWorldCloudSceneLegacyTicketLifetimeMicros)
        });
    }

    [SpacetimeDB.Reducer]
    public static void BeginRiftWorldCloudPlotSceneSave(
        ReducerContext ctx, string sessionId, string plotId, string sceneId,
        uint chunkCount, string expectedSha256, int worldX, int worldY, float sizeX, float sizeZ)
    {
        var plot = RiftWorldCloudFindPlot(ctx, plotId);
        RiftWorldCloudRequireSceneEditor(ctx, plot);
        if (!string.Equals(plot.SceneId, sceneId, StringComparison.Ordinal))
            throw new Exception("The scene ID does not match this plot's authoritative WorldPlotParcel.SceneId.");
        if (string.IsNullOrWhiteSpace(sessionId) || sessionId.Length > 64 ||
            sessionId.Any(ch => !char.IsLetterOrDigit(ch) && ch != '-' && ch != '_'))
            throw new Exception("Upload session ID is invalid.");
        if (chunkCount == 0 || chunkCount > RiftWorldCloudSceneMaxChunks)
            throw new Exception("Scene upload chunk count must be between 1 and " + RiftWorldCloudSceneMaxChunks + ".");
        if (string.IsNullOrWhiteSpace(expectedSha256) || expectedSha256.Length != 64 ||
            expectedSha256.Any(ch => !Uri.IsHexDigit(ch)))
            throw new Exception("A 64-character SHA-256 checksum is required.");
        if (float.IsNaN(sizeX) || float.IsInfinity(sizeX) || float.IsNaN(sizeZ) || float.IsInfinity(sizeZ) ||
            sizeX < 1f || sizeZ < 1f || sizeX > 100000f || sizeZ > 100000f)
            throw new Exception("Scene dimensions are outside the allowed range.");

        long now = RiftWorldCloudNow(ctx);
        var previous = ctx.Db.RiftWorldCloudPlotSceneUploadSession.SessionId.Find(sessionId);
        if (previous is RiftWorldCloudPlotSceneUploadSession oldSession)
        {
            foreach (var chunk in ctx.Db.RiftWorldCloudPlotSceneChunk.SessionId.Filter(sessionId).ToList())
                ctx.Db.RiftWorldCloudPlotSceneChunk.Delete(chunk);
            ctx.Db.RiftWorldCloudPlotSceneUploadSession.Delete(oldSession);
        }
        foreach (var other in ctx.Db.RiftWorldCloudPlotSceneUploadSession.PlotId.Filter(plot.PlotId).ToList())
        {
            if (other.ExpiresUnixMicroseconds > now)
                throw new Exception("Another scene upload is already active for this plot. Wait for it to finish or expire before starting another.");
            foreach (var staleChunk in ctx.Db.RiftWorldCloudPlotSceneChunk.SessionId.Filter(other.SessionId).ToList())
                ctx.Db.RiftWorldCloudPlotSceneChunk.Delete(staleChunk);
            ctx.Db.RiftWorldCloudPlotSceneUploadSession.Delete(other);
        }
        ulong revision = 1UL;
        var head = ctx.Db.RiftWorldCloudPlotSceneHead.PlotId.Find(plot.PlotId);
        if (head is RiftWorldCloudPlotSceneHead current) revision = checked(current.Revision + 1UL);

        ctx.Db.RiftWorldCloudPlotSceneUploadSession.Insert(new RiftWorldCloudPlotSceneUploadSession
        {
            SessionId = sessionId,
            PlotId = plot.PlotId,
            SceneId = sceneId,
            Uploader = ctx.Sender,
            Revision = revision,
            ChunkCount = chunkCount,
            ExpectedSha256 = expectedSha256.ToUpperInvariant(),
            WorldX = worldX,
            WorldY = worldY,
            SizeX = sizeX,
            SizeZ = sizeZ,
            ExpiresUnixMicroseconds = checked(now + 15L * 60L * 1_000_000L),
            StartedUnixMicroseconds = now
        });
        ctx.Db.RiftWorldCloudPlotSceneUploadSessionExpiry.Insert(new RiftWorldCloudPlotSceneUploadSessionExpiry
        {
            ScheduledId = 0,
            SessionId = sessionId,
            ScheduledAt = new ScheduleAt.Time(ctx.Timestamp + new TimeDuration(15L * 60L * 1_000_000L))
        });
    }

    [SpacetimeDB.Reducer]
    public static void PutRiftWorldCloudPlotSceneChunk(ReducerContext ctx, string sessionId, uint chunkIndex, string payloadBase64)
    {
        var sessionValue = ctx.Db.RiftWorldCloudPlotSceneUploadSession.SessionId.Find(sessionId);
        if (sessionValue is not RiftWorldCloudPlotSceneUploadSession session)
            throw new Exception("Scene upload session was not found.");
        if (session.Uploader != ctx.Sender && !RiftWorldCloudIsAdmin(ctx))
            throw new Exception("This upload session belongs to another identity.");
        if (RiftWorldCloudNow(ctx) > session.ExpiresUnixMicroseconds)
            throw new Exception("Scene upload session expired. Start a new upload.");
        if (chunkIndex >= session.ChunkCount)
            throw new Exception("Chunk index is outside the declared upload range.");
        if (string.IsNullOrWhiteSpace(payloadBase64) || payloadBase64.Length > RiftWorldCloudSceneChunkBase64MaxChars)
            throw new Exception("Chunk payload is empty or exceeds the per-chunk size limit.");
        try { _ = Convert.FromBase64String(payloadBase64); }
        catch (FormatException) { throw new Exception("Scene chunk is not valid Base64."); }

        string key = sessionId + ":" + chunkIndex.ToString(CultureInfo.InvariantCulture);
        var previous = ctx.Db.RiftWorldCloudPlotSceneChunk.ChunkKey.Find(key);
        if (previous is RiftWorldCloudPlotSceneChunk previousRow)
            ctx.Db.RiftWorldCloudPlotSceneChunk.Delete(previousRow);
        ctx.Db.RiftWorldCloudPlotSceneChunk.Insert(new RiftWorldCloudPlotSceneChunk
        {
            ChunkKey = key,
            PlotId = session.PlotId,
            SessionId = sessionId,
            SceneId = session.SceneId,
            Revision = session.Revision,
            ChunkIndex = chunkIndex,
            PayloadBase64 = payloadBase64
        });
    }

    private static string RiftWorldCloudBuildPublicPreview(string sceneJson)
    {
        JsonObject root = JsonNode.Parse(sceneJson)?.AsObject()
            ?? throw new Exception("Uploaded scene JSON is empty or invalid.");
        if (root["objects"] is not JsonArray objects)
            throw new Exception("Uploaded SharpEngine scene has no objects array.");

        var safeObjects = new JsonArray();
        const string gatePrefix = "[RIFTWORLD_PLOT_GATE_SCENE_BUILDER_V1] ";
        foreach (JsonObject go in objects.OfType<JsonObject>())
        {
            string name = go["name"]?.ToString() ?? string.Empty;
            string folder = go["folder"]?.ToString() ?? string.Empty;
            bool publicGate = name.StartsWith(gatePrefix, StringComparison.Ordinal)
                && !name.EndsWith("Return Portal", StringComparison.OrdinalIgnoreCase);
            bool publicFolder = string.Equals(folder, "WorldPlots/Public", StringComparison.OrdinalIgnoreCase)
                || folder.StartsWith("WorldPlots/Public/", StringComparison.OrdinalIgnoreCase)
                || folder.StartsWith("WorldPlots/Public\\", StringComparison.OrdinalIgnoreCase);
            bool camera = go["components"] is JsonArray components && components.OfType<JsonObject>()
                .Any(component => string.Equals(component["type"]?.ToString(), "CameraComponent", StringComparison.Ordinal));
            // A public preview needs a camera to be openable in the SharpEngine editor.
            // The Main Camera is not player-owned plot construction or private geometry.
            if (string.Equals(name, "Ground", StringComparison.OrdinalIgnoreCase) || publicGate || publicFolder || camera)
                safeObjects.Add(JsonNode.Parse(go.ToJsonString()));
        }
        root["objects"] = safeObjects;
        if (root["folders"] is JsonArray folders)
        {
            var safeFolders = new JsonArray();
            foreach (JsonNode? folder in folders)
                if ((folder?.ToString() ?? string.Empty).StartsWith("WorldPlots/Public", StringComparison.OrdinalIgnoreCase))
                    safeFolders.Add(folder?.DeepClone());
            root["folders"] = safeFolders;
        }
        string preview = root.ToJsonString(new JsonSerializerOptions { WriteIndented = false });
        if (preview.Length > RiftWorldCloudScenePreviewMaxChars)
            throw new Exception("Sanitized public scene preview exceeds the 64 KB limit. Reduce public preview objects.");
        return preview;
    }

    [SpacetimeDB.Reducer]
    public static void CommitRiftWorldCloudPlotSceneSave(ReducerContext ctx, string sessionId)
    {
        var sessionValue = ctx.Db.RiftWorldCloudPlotSceneUploadSession.SessionId.Find(sessionId);
        if (sessionValue is not RiftWorldCloudPlotSceneUploadSession session)
            throw new Exception("Scene upload session was not found.");
        if (session.Uploader != ctx.Sender && !RiftWorldCloudIsAdmin(ctx))
            throw new Exception("This upload session belongs to another identity.");
        if (RiftWorldCloudNow(ctx) > session.ExpiresUnixMicroseconds)
            throw new Exception("Scene upload session expired. Start a new upload.");
        RiftWorldCloudRequireSceneEditor(ctx, RiftWorldCloudFindPlot(ctx, session.PlotId));

        var parts = ctx.Db.RiftWorldCloudPlotSceneChunk.SessionId.Filter(sessionId)
            .OrderBy(row => row.ChunkIndex).ToList();
        if (parts.Count != checked((int)session.ChunkCount))
            throw new Exception("Scene upload is incomplete: expected " + session.ChunkCount + " chunks but received " + parts.Count + ".");

        var bytes = new List<byte>();
        for (int i = 0; i < parts.Count; i++)
        {
            if (parts[i].ChunkIndex != checked((uint)i))
                throw new Exception("Scene upload is missing chunk " + i + ".");
            byte[] decoded;
            try { decoded = Convert.FromBase64String(parts[i].PayloadBase64); }
            catch (FormatException) { throw new Exception("Scene upload contains an invalid Base64 chunk."); }
            if (bytes.Count + decoded.Length > RiftWorldCloudSceneMaxBytes)
                throw new Exception("Complete scene exceeds the 12 MB cloud scene limit.");
            bytes.AddRange(decoded);
        }

        byte[] sceneBytes = bytes.ToArray();
        string actualHash = Convert.ToHexString(SHA256.HashData(sceneBytes));
        if (!string.Equals(actualHash, session.ExpectedSha256, StringComparison.OrdinalIgnoreCase))
            throw new Exception("Scene SHA-256 validation failed. Nothing was committed.");
        string sceneJson;
        try { sceneJson = new UTF8Encoding(false, true).GetString(sceneBytes); }
        catch (DecoderFallbackException) { throw new Exception("Uploaded scene is not valid UTF-8."); }

        string preview = RiftWorldCloudBuildPublicPreview(sceneJson);
        long now = RiftWorldCloudNow(ctx);
        var plot = RiftWorldCloudFindPlot(ctx, session.PlotId);
        if (!string.Equals(plot.SceneId, session.SceneId, StringComparison.Ordinal))
            throw new Exception("The plot's assigned scene changed during upload. Start a new upload.");

        // Replace only this plot's previous version. All edits happen in one reducer
        // transaction, so readers see either the old complete revision or the new one.
        foreach (var previous in ctx.Db.RiftWorldCloudPlotSceneChunk.PlotId.Filter(session.PlotId)
            .Where(row => string.IsNullOrEmpty(row.SessionId)).ToList())
            ctx.Db.RiftWorldCloudPlotSceneChunk.Delete(previous);
        var oldHead = ctx.Db.RiftWorldCloudPlotSceneHead.PlotId.Find(session.PlotId);
        if (oldHead is RiftWorldCloudPlotSceneHead oldHeadRow) ctx.Db.RiftWorldCloudPlotSceneHead.Delete(oldHeadRow);
        foreach (var oldAccess in ctx.Db.RiftWorldCloudPlotSceneAccess.PlotId.Filter(session.PlotId).ToList())
            ctx.Db.RiftWorldCloudPlotSceneAccess.Delete(oldAccess);

        foreach (var part in parts)
        {
            string key = session.PlotId + ":" + session.Revision.ToString(CultureInfo.InvariantCulture) + ":" + part.ChunkIndex.ToString(CultureInfo.InvariantCulture);
            ctx.Db.RiftWorldCloudPlotSceneChunk.Insert(new RiftWorldCloudPlotSceneChunk
            {
                ChunkKey = key,
                PlotId = session.PlotId,
                SessionId = string.Empty,
                SceneId = session.SceneId,
                Revision = session.Revision,
                ChunkIndex = part.ChunkIndex,
                PayloadBase64 = part.PayloadBase64
            });
        }
        ctx.Db.RiftWorldCloudPlotSceneHead.Insert(new RiftWorldCloudPlotSceneHead
        {
            PlotId = session.PlotId,
            SceneId = session.SceneId,
            Revision = session.Revision,
            ChunkCount = session.ChunkCount,
            TotalBytes = checked((uint)sceneBytes.Length),
            Sha256 = actualHash,
            WorldX = session.WorldX,
            WorldY = session.WorldY,
            SizeX = session.SizeX,
            SizeZ = session.SizeZ,
            UpdatedUnixMicroseconds = now
        });

        var oldLayout = ctx.Db.RiftWorldCloudPlotSceneLayout.PlotId.Find(session.PlotId);
        if (oldLayout is RiftWorldCloudPlotSceneLayout oldLayoutRow) ctx.Db.RiftWorldCloudPlotSceneLayout.Delete(oldLayoutRow);
        ctx.Db.RiftWorldCloudPlotSceneLayout.Insert(new RiftWorldCloudPlotSceneLayout
        {
            PlotId = session.PlotId,
            SceneId = session.SceneId,
            WorldX = session.WorldX,
            WorldY = session.WorldY,
            SizeX = session.SizeX,
            SizeZ = session.SizeZ,
            Revision = session.Revision,
            Sha256 = actualHash,
            PublicPreviewJson = preview,
            UpdatedUnixMicroseconds = now
        });

        foreach (var uploadPart in ctx.Db.RiftWorldCloudPlotSceneChunk.SessionId.Filter(sessionId).ToList())
            ctx.Db.RiftWorldCloudPlotSceneChunk.Delete(uploadPart);
        ctx.Db.RiftWorldCloudPlotSceneUploadSession.Delete(session);
    }

    [SpacetimeDB.Reducer]
    public static void AbortRiftWorldCloudPlotSceneSave(ReducerContext ctx, string sessionId)
    {
        var value = ctx.Db.RiftWorldCloudPlotSceneUploadSession.SessionId.Find(sessionId);
        if (value is not RiftWorldCloudPlotSceneUploadSession session) return;
        if (session.Uploader != ctx.Sender && !RiftWorldCloudIsAdmin(ctx))
            throw new Exception("This upload session belongs to another identity.");
        foreach (var chunk in ctx.Db.RiftWorldCloudPlotSceneChunk.SessionId.Filter(sessionId).ToList())
            ctx.Db.RiftWorldCloudPlotSceneChunk.Delete(chunk);
        ctx.Db.RiftWorldCloudPlotSceneUploadSession.Delete(session);
    }

    [SpacetimeDB.Reducer]
    public static void GrantRiftWorldCloudPlotSceneAccess(ReducerContext ctx, string plotId)
    {
        var plot = RiftWorldCloudFindPlot(ctx, plotId);
        var headValue = ctx.Db.RiftWorldCloudPlotSceneHead.PlotId.Find(plot.PlotId);
        if (headValue is not RiftWorldCloudPlotSceneHead head)
            throw new Exception("This plot does not have a committed Maincloud scene yet.");

        long now = RiftWorldCloudNow(ctx);
        ulong gateRevision = RiftWorldCloudCurrentGateRevision(ctx, plot.PlotId);
        long policyStamp = RiftWorldCloudCurrentPolicyStamp(ctx, plot.PlotId);
        bool admin = RiftWorldCloudIsAdmin(ctx);
        bool owner = plot.Owned && plot.Owner == ctx.Sender;
        if (!admin && !owner && RiftWorldCloudHasBlock(ctx, plot.PlotId, ctx.Sender))
            throw new Exception("This player is blocked from the plot.");
        string role;
        if (admin) role = "admin";
        else if (owner) role = "owner";
        else if (RiftWorldCloudIsPlotBuilder(ctx, plot.PlotId) || RiftWorldCloudIsPlotManager(ctx, plot.PlotId)) role = "builder";
        else
        {
            string ticketKey = RiftWorldCloudTicketKey(plot.PlotId, ctx.Sender);
            var ticketValue = ctx.Db.RiftWorldCloudSceneLegacyAdmissionTicket.TicketKey.Find(ticketKey);
            if (ticketValue is not RiftWorldCloudSceneLegacyAdmissionTicket ticket ||
                ticket.ExpiresUnixMicroseconds < now || ticket.GateRevision != gateRevision)
                throw new Exception("The existing Gate Monitor has not issued a current successful admission ticket for this plot.");
            if (!WorldPlotGateEvaluateAccess(ctx, plot.PlotId, out string message, out string policyRole))
                throw new Exception(message);
            if (RiftWorldCloudHasBlock(ctx, plot.PlotId, ctx.Sender))
                throw new Exception("This player is blocked from the plot.");
            role = policyRole == "manager" ? "builder" : "pending";
            ctx.Db.RiftWorldCloudSceneLegacyAdmissionTicket.Delete(ticket);
        }

        string accessKey = RiftWorldCloudAccessKey(plot.PlotId, ctx.Sender);
        var currentAccess = ctx.Db.RiftWorldCloudPlotSceneAccess.AccessKey.Find(accessKey);
        long pendingUntil = role == "pending" ? checked(now + RiftWorldCloudScenePendingLifetimeMicros) : 0L;
        if (currentAccess is RiftWorldCloudPlotSceneAccess current &&
            current.SceneRevision == head.Revision && current.GateRevision == gateRevision &&
            current.PolicyStamp == policyStamp && string.Equals(current.Role, role, StringComparison.Ordinal) &&
            current.ExpiresUnixMicroseconds > checked(now + RiftWorldCloudSceneReadLeaseMicros / 2))
            return;
        RiftWorldCloudUpsertAccess(ctx, plot.PlotId, plot.SceneId, role, head.Revision,
            gateRevision, policyStamp, pendingUntil, now);
    }

    [SpacetimeDB.Reducer]
    public static void RefreshMyRiftWorldCloudPlotSceneAccess(ReducerContext ctx)
    {
        long now = RiftWorldCloudNow(ctx);
        foreach (var access in ctx.Db.RiftWorldCloudPlotSceneAccess.PlayerIdentity.Filter(ctx.Sender).ToList())
        {
            var plotValue = ctx.Db.WorldPlotParcel.PlotId.Find(access.PlotId);
            if (plotValue is not WorldPlotParcel plot)
            {
                ctx.Db.RiftWorldCloudPlotSceneAccess.Delete(access);
                continue;
            }
            var headValue = ctx.Db.RiftWorldCloudPlotSceneHead.PlotId.Find(access.PlotId);
            if (headValue is not RiftWorldCloudPlotSceneHead head || head.Revision != access.SceneRevision ||
                RiftWorldCloudCurrentGateRevision(ctx, access.PlotId) != access.GateRevision ||
                RiftWorldCloudCurrentPolicyStamp(ctx, access.PlotId) != access.PolicyStamp)
            {
                ctx.Db.RiftWorldCloudPlotSceneAccess.Delete(access);
                continue;
            }

            bool admin = RiftWorldCloudIsAdmin(ctx);
            bool owner = plot.Owned && plot.Owner == ctx.Sender;
            if (!admin && !owner && RiftWorldCloudHasBlock(ctx, access.PlotId, ctx.Sender))
            {
                ctx.Db.RiftWorldCloudPlotSceneAccess.Delete(access);
                continue;
            }
            bool builder = RiftWorldCloudIsPlotBuilder(ctx, access.PlotId);
            bool manager = RiftWorldCloudIsPlotManager(ctx, access.PlotId);
            string nextRole = admin ? "admin" : owner ? "owner" : (builder || manager) ? "builder" : "";
            bool occupant = ctx.Db.WorldPlotGateOccupant.OccupantId.Find(
                WorldPlotGateMemberKey(access.PlotId, ctx.Sender.ToString())) is WorldPlotGateOccupant;

            if (nextRole.Length == 0)
            {
                if (RiftWorldCloudHasBlock(ctx, access.PlotId, ctx.Sender) ||
                    !WorldPlotGateEvaluateAccess(ctx, access.PlotId, out _, out string policyRole))
                {
                    ctx.Db.RiftWorldCloudPlotSceneAccess.Delete(access);
                    continue;
                }
                if (occupant) nextRole = policyRole == "manager" ? "builder" : "visitor";
                else if (string.Equals(access.Role, "pending", StringComparison.Ordinal) && now <= access.PendingUntilUnixMicroseconds)
                    nextRole = "pending";
                else
                {
                    ctx.Db.RiftWorldCloudPlotSceneAccess.Delete(access);
                    continue;
                }
            }

            long pendingUntil = nextRole == "pending" ? access.PendingUntilUnixMicroseconds : 0L;
            long renewedExpiry = RiftWorldCloudSceneAccessExpiry(nextRole, pendingUntil, now);
            if (!string.Equals(access.Role, nextRole, StringComparison.Ordinal) ||
                access.ExpiresUnixMicroseconds < checked(now + RiftWorldCloudSceneReadLeaseMicros / 2))
            {
                ctx.Db.RiftWorldCloudPlotSceneAccess.Delete(access);
                ctx.Db.RiftWorldCloudPlotSceneAccess.Insert(new RiftWorldCloudPlotSceneAccess
                {
                    AccessKey = access.AccessKey,
                    PlotId = access.PlotId,
                    PlayerIdentity = access.PlayerIdentity,
                    SceneId = access.SceneId,
                    Role = nextRole,
                    SceneRevision = access.SceneRevision,
                    GateRevision = access.GateRevision,
                    PolicyStamp = access.PolicyStamp,
                    PendingUntilUnixMicroseconds = pendingUntil,
                    GrantedUnixMicroseconds = now,
                    ExpiresUnixMicroseconds = renewedExpiry
                });
                RiftWorldCloudScheduleSceneAccessExpiry(ctx, access.AccessKey, renewedExpiry, now);
            }
        }
    }

    /// <summary>Server-side revocation helper. Call after a membership/invitation/block change.</summary>
    public static void RiftWorldCloudRevokePlotSceneAccess(ReducerContext ctx, string plotId)
    {
        foreach (var row in ctx.Db.RiftWorldCloudPlotSceneAccess.PlotId.Filter(plotId).ToList())
            ctx.Db.RiftWorldCloudPlotSceneAccess.Delete(row);
        foreach (var row in ctx.Db.RiftWorldCloudSceneLegacyAdmissionTicket.Iter()
            .Where(row => string.Equals(row.PlotId, plotId, StringComparison.Ordinal)).ToList())
            ctx.Db.RiftWorldCloudSceneLegacyAdmissionTicket.Delete(row);
    }

    /// <summary>
    /// Sender-scoped read-only view. Full chunks are PRIVATE at rest and are returned
    /// only to the identity with a current per-plot access row. The client must
    /// explicitly subscribe to this view; SubscribeToAllTables skips views.
    /// </summary>
    [SpacetimeDB.View(Accessor = "RiftWorldCloudMyPlotSceneChunks", Public = true)]
    public static List<RiftWorldCloudPlotSceneChunkViewRow> RiftWorldCloudMyPlotSceneChunks(ViewContext ctx)
    {
        var result = new List<RiftWorldCloudPlotSceneChunkViewRow>();
        foreach (var access in ctx.Db.RiftWorldCloudPlotSceneAccess.PlayerIdentity.Filter(ctx.Sender))
        {
            if (ctx.Db.RiftWorldCloudPlotSceneHead.PlotId.Find(access.PlotId) is not RiftWorldCloudPlotSceneHead head ||
                head.Revision != access.SceneRevision ||
                RiftWorldCloudCurrentGateRevisionForView(ctx, access.PlotId) != access.GateRevision ||
                RiftWorldCloudCurrentPolicyStampForView(ctx, access.PlotId) != access.PolicyStamp)
                continue;

            // A block denies every non-owner/non-admin scene role immediately.
            if (RiftWorldGateBlockExistsForView(ctx, access.PlotId, ctx.Sender) &&
                !string.Equals(access.Role, "owner", StringComparison.Ordinal) &&
                !string.Equals(access.Role, "admin", StringComparison.Ordinal)) continue;

            if (string.Equals(access.Role, "owner", StringComparison.Ordinal))
            {
                if (ctx.Db.WorldPlotParcel.PlotId.Find(access.PlotId) is not WorldPlotParcel ownerPlot ||
                    !ownerPlot.Owned || ownerPlot.Owner != ctx.Sender) continue;
            }
            else if (string.Equals(access.Role, "builder", StringComparison.Ordinal))
            {
                // Builder/manager status is validated by Grant and refreshed by
                // RefreshMyRiftWorldCloudPlotSceneAccess. The access row is private,
                // sender-scoped, and has a scheduled 20-second lease expiry; trusting
                // that row here also supports time-limited manager invitations without
                // scanning the invitation table from a View.
            }
            else if (string.Equals(access.Role, "visitor", StringComparison.Ordinal) ||
                     string.Equals(access.Role, "pending", StringComparison.Ordinal))
            {
                if (string.Equals(access.Role, "visitor", StringComparison.Ordinal) &&
                    ctx.Db.WorldPlotGateOccupant.OccupantId.Find(WorldPlotGateMemberKey(access.PlotId, ctx.Sender.ToString()))
                        is not WorldPlotGateOccupant) continue;
            }
            else if (string.Equals(access.Role, "admin", StringComparison.Ordinal))
            {
                if (ctx.Db.WorldPlotAdmin.Identity.Find(ctx.Sender) is not WorldPlotAdmin) continue;
            }
            else
            {
                continue;
            }

            foreach (var chunk in ctx.Db.RiftWorldCloudPlotSceneChunk.PlotId.Filter(access.PlotId))
            {
                if (chunk.Revision != head.Revision) continue;
                result.Add(new RiftWorldCloudPlotSceneChunkViewRow
                {
                    PlotId = chunk.PlotId,
                    SceneId = chunk.SceneId,
                    Revision = chunk.Revision,
                    ChunkIndex = chunk.ChunkIndex,
                    ChunkCount = head.ChunkCount,
                    Sha256 = head.Sha256,
                    PayloadBase64 = chunk.PayloadBase64
                });
            }
        }
        return result;
    }

    private static ulong RiftWorldCloudCurrentGateRevisionForView(ViewContext ctx, string plotId)
    {
        var value = ctx.Db.WorldPlotGateMonitor.PlotId.Find(plotId);
        return value is WorldPlotGateMonitor row ? row.Revision : 0UL;
    }

    private static long RiftWorldCloudCurrentPolicyStampForView(ViewContext ctx, string plotId)
    {
        var value = ctx.Db.WorldPlotGatePolicy.PlotId.Find(plotId);
        return value is WorldPlotGatePolicy row ? row.UpdatedUnixMicroseconds : 0L;
    }

    private static bool RiftWorldGateBlockExistsForView(ViewContext ctx, string plotId, Identity identity)
    {
        string blockId = WorldPlotGateMemberKey(plotId, identity.ToString());
        return ctx.Db.WorldPlotGateBlock.BlockId.Find(blockId) is WorldPlotGateBlock;
    }
}
