// RIFTWORLD_WORLD_PLOT_PRESENCE_OWNER_CONTROL_V1
#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using SpacetimeDB;

// Additive extension for the existing RiftWorld plot gate permission module.
// Players do not submit an identity, plot ID, or position to this reducer.
// The reducer reads the caller's own WorldStream.WorldPlayer row and compares
// that server-replicated position with owned WorldPlotParcel bounds.
public static partial class Module
{
    [SpacetimeDB.Table(Accessor = "WorldPlotGateOccupant", Public = true)]
    public partial struct WorldPlotGateOccupant
    {
        [SpacetimeDB.PrimaryKey] public string OccupantId;
        public string PlotId;
        public string PlayerIdentity;
        public string DisplayName;
        public string SceneId;
        public float X;
        public float Y;
        public float Z;
        public long EnteredUnixMicroseconds;
        public long LastSeenUnixMicroseconds;
    }

    [SpacetimeDB.Table(Accessor = "WorldPlotGateBlock", Public = true)]
    public partial struct WorldPlotGateBlock
    {
        [SpacetimeDB.PrimaryKey] public string BlockId;
        public string PlotId;
        public string PlayerIdentity;
        public string Reason;
        public string BlockedBy;
        public long CreatedUnixMicroseconds;
    }

    private const long WorldPlotGatePresencePlayerFreshnessMicroseconds = 15L * 1_000_000L;
    private const long WorldPlotGatePresenceOccupantLeaseMicroseconds = 30L * 1_000_000L;
    private const long WorldPlotGatePresenceMaximumFutureSkewMicroseconds = 5L * 1_000_000L;

    private static object? WorldPlotGatePresenceGetMember(object? instance, string name)
    {
        if (instance is null) return null;
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public;
        Type type = instance.GetType();
        return type.GetProperty(name, flags)?.GetValue(instance)
            ?? type.GetField(name, flags)?.GetValue(instance);
    }

    private static bool WorldPlotGatePresenceTryReadNumber(object? value, out float number)
    {
        try
        {
            number = Convert.ToSingle(value, CultureInfo.InvariantCulture);
            return float.IsFinite(number);
        }
        catch
        {
            number = 0;
            return false;
        }
    }

    private static List<object> WorldPlotGatePresenceReadWorldPlayerRows(ReducerContext ctx)
    {
        // The generated database API exposes the WorldStream namespace as a
        // nested member. Reflection avoids coupling this additive module partial
        // to a generated C# namespace spelling (WorldStream / @WorldStream).
        object db = ctx.Db;
        object? stream = WorldPlotGatePresenceGetMember(db, "WorldStream")
            ?? WorldPlotGatePresenceGetMember(db, "@WorldStream");
        if (stream is null)
            throw new Exception("The WorldStream database namespace is not available in this module.");

        object? table = WorldPlotGatePresenceGetMember(stream, "WorldPlayer");
        if (table is null)
            throw new Exception("The WorldStream.WorldPlayer table is not available. Deploy the WorldStream player-presence module first.");

        MethodInfo? iter = table.GetType().GetMethod(
            "Iter", BindingFlags.Instance | BindingFlags.Public,
            binder: null, types: Type.EmptyTypes, modifiers: null);
        if (iter?.Invoke(table, null) is not IEnumerable rows)
            throw new Exception("Could not enumerate WorldStream.WorldPlayer rows.");

        var result = new List<object>();
        foreach (object? row in rows)
            if (row is not null) result.Add(row);
        return result;
    }

    private static void WorldPlotGatePresenceRemovePlayerRows(ReducerContext ctx, string identity)
    {
        var rows = ctx.Db.WorldPlotGateOccupant.Iter()
            .Where(row => string.Equals(row.PlayerIdentity, identity, StringComparison.OrdinalIgnoreCase))
            .ToList();
        foreach (var row in rows) ctx.Db.WorldPlotGateOccupant.Delete(row);
    }

    private static void WorldPlotGatePresencePruneExpired(ReducerContext ctx, long now)
    {
        var expired = ctx.Db.WorldPlotGateOccupant.Iter()
            .Where(row => row.LastSeenUnixMicroseconds <= 0 ||
                          now - row.LastSeenUnixMicroseconds > WorldPlotGatePresenceOccupantLeaseMicroseconds)
            .ToList();
        foreach (var row in expired) ctx.Db.WorldPlotGateOccupant.Delete(row);
    }

    /// <summary>
    /// Called periodically by every connected Game3D client. The caller's own
    /// latest WorldStream.WorldPlayer position is the only presence input.
    /// Owned plot membership is calculated on the server from SceneId and bounds.
    /// A 30-second lease removes rows left behind by disconnects or crashed clients.
    /// </summary>
    [SpacetimeDB.Reducer]
    public static void RefreshMyWorldPlotGatePresence(ReducerContext ctx)
    {
        long now = WorldPlotGateNowMicroseconds(ctx);
        string identity = ctx.Sender.ToString();
        WorldPlotGatePresencePruneExpired(ctx, now);

        object? playerRow = WorldPlotGatePresenceReadWorldPlayerRows(ctx)
            .FirstOrDefault(row => string.Equals(
                Convert.ToString(WorldPlotGatePresenceGetMember(row, "Identity"), CultureInfo.InvariantCulture),
                identity, StringComparison.OrdinalIgnoreCase));

        if (playerRow is null)
        {
            WorldPlotGatePresenceRemovePlayerRows(ctx, identity);
            return;
        }

        string scene = Convert.ToString(WorldPlotGatePresenceGetMember(playerRow, "Scene"), CultureInfo.InvariantCulture) ?? string.Empty;
        string displayName = Convert.ToString(WorldPlotGatePresenceGetMember(playerRow, "DisplayName"), CultureInfo.InvariantCulture) ?? string.Empty;
        object? updatedAt = WorldPlotGatePresenceGetMember(playerRow, "UpdatedAt");
        object? updatedMicrosValue = WorldPlotGatePresenceGetMember(updatedAt, "MicrosecondsSinceUnixEpoch");
        long updatedMicros;
        try { updatedMicros = Convert.ToInt64(updatedMicrosValue, CultureInfo.InvariantCulture); }
        catch { updatedMicros = 0; }

        bool fresh = updatedMicros > 0
            && now - updatedMicros <= WorldPlotGatePresencePlayerFreshnessMicroseconds
            && now - updatedMicros >= -WorldPlotGatePresenceMaximumFutureSkewMicroseconds;
        float x = 0f;
        float y = 0f;
        float z = 0f;
        bool validPosition = WorldPlotGatePresenceTryReadNumber(WorldPlotGatePresenceGetMember(playerRow, "X"), out x)
            && WorldPlotGatePresenceTryReadNumber(WorldPlotGatePresenceGetMember(playerRow, "Y"), out y)
            && WorldPlotGatePresenceTryReadNumber(WorldPlotGatePresenceGetMember(playerRow, "Z"), out z);

        if (!fresh || !validPosition || string.IsNullOrWhiteSpace(scene))
        {
            WorldPlotGatePresenceRemovePlayerRows(ctx, identity);
            return;
        }

        var matchingPlotIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var plot in ctx.Db.WorldPlotParcel.Iter())
        {
            if (!plot.Owned || string.IsNullOrWhiteSpace(plot.PlotId)) continue;
            if (!string.Equals(plot.SceneId, scene, StringComparison.OrdinalIgnoreCase)) continue;
            if (x < plot.MinX || x > plot.MaxX ||
                y < plot.MinY || y > plot.MaxY ||
                z < plot.MinZ || z > plot.MaxZ)
                continue;

            string occupantId = WorldPlotGateMemberKey(plot.PlotId, identity);
            var old = ctx.Db.WorldPlotGateOccupant.Iter()
                .FirstOrDefault(row => string.Equals(row.OccupantId, occupantId, StringComparison.Ordinal));
            long entered = string.IsNullOrWhiteSpace(old.OccupantId) ? now : old.EnteredUnixMicroseconds;
            if (!string.IsNullOrWhiteSpace(old.OccupantId))
                ctx.Db.WorldPlotGateOccupant.Delete(old);

            ctx.Db.WorldPlotGateOccupant.Insert(new WorldPlotGateOccupant
            {
                OccupantId = occupantId,
                PlotId = plot.PlotId,
                PlayerIdentity = identity,
                DisplayName = string.IsNullOrWhiteSpace(displayName) ? "Player" : displayName,
                SceneId = scene,
                X = x,
                Y = y,
                Z = z,
                EnteredUnixMicroseconds = entered,
                LastSeenUnixMicroseconds = now
            });
            matchingPlotIds.Add(plot.PlotId);
        }

        // A player can occupy overlapping plot bounds. Keep one row per matching
        // plot, and remove any of their rows for plots they have now left.
        var leftPlots = ctx.Db.WorldPlotGateOccupant.Iter()
            .Where(row => string.Equals(row.PlayerIdentity, identity, StringComparison.OrdinalIgnoreCase)
                && !matchingPlotIds.Contains(row.PlotId))
            .ToList();
        foreach (var row in leftPlots) ctx.Db.WorldPlotGateOccupant.Delete(row);
    }

    private static WorldPlotGateBlock? WorldPlotGatePresenceFindBlock(
        ReducerContext ctx, string plotId, string identity)
    {
        string blockId = WorldPlotGateMemberKey(plotId, identity);
        foreach (var row in ctx.Db.WorldPlotGateBlock.Iter())
            if (string.Equals(row.BlockId, blockId, StringComparison.Ordinal)) return row;
        return null;
    }

    /// <summary>Plot owner/manager block. Prevents future gate admission.</summary>
    [SpacetimeDB.Reducer]
    public static void OwnerBlockWorldPlotGatePlayer(
        ReducerContext ctx, string plotId, string playerIdentity, string reason)
    {
        WorldPlotGateRequireManager(ctx, plotId);
        WorldPlotGateValidateIdentity(playerIdentity);
        var plot = WorldPlotGateFindPlot(ctx, plotId);
        if (plot.Owned && string.Equals(plot.Owner.ToString(), playerIdentity, StringComparison.OrdinalIgnoreCase))
            throw new Exception("The plot owner cannot be blocked from their own plot.");

        string cleanedReason = (reason ?? string.Empty).Trim();
        if (cleanedReason.Length == 0) cleanedReason = "Blocked by the plot owner or manager.";
        if (cleanedReason.Length > 256) cleanedReason = cleanedReason.Substring(0, 256);

        string blockId = WorldPlotGateMemberKey(plotId, playerIdentity);
        var old = WorldPlotGatePresenceFindBlock(ctx, plotId, playerIdentity);
        if (old is not null) ctx.Db.WorldPlotGateBlock.Delete(old.Value);
        ctx.Db.WorldPlotGateBlock.Insert(new WorldPlotGateBlock
        {
            BlockId = blockId,
            PlotId = plotId,
            PlayerIdentity = playerIdentity,
            Reason = cleanedReason,
            BlockedBy = ctx.Sender.ToString(),
            CreatedUnixMicroseconds = WorldPlotGateNowMicroseconds(ctx)
        });
        WorldPlotGateWriteAudit(ctx, plotId, "block-player", true, "Blocked " + playerIdentity + ". " + cleanedReason);
    }

    /// <summary>Plot owner/manager unblock. Removes only this plot's block record.</summary>
    [SpacetimeDB.Reducer]
    public static void OwnerUnblockWorldPlotGatePlayer(ReducerContext ctx, string plotId, string playerIdentity)
    {
        WorldPlotGateRequireManager(ctx, plotId);
        WorldPlotGateValidateIdentity(playerIdentity);
        var old = WorldPlotGatePresenceFindBlock(ctx, plotId, playerIdentity);
        if (old is not null) ctx.Db.WorldPlotGateBlock.Delete(old.Value);
        WorldPlotGateWriteAudit(ctx, plotId, "unblock-player", true, "Unblocked " + playerIdentity + ".");
    }
}
