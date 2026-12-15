// RIFTWORLD_PLOT_GATE_OWNER_ACCESS_CSHARP15_V1
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using SpacetimeDB;

// Additive server extension for the existing WorldPlotGateMonitor and
// WorldPlotGateRule tables. It does not replace WorldPlotParcel, ownership,
// the existing Gate Monitor UI, or the existing C# 15 command bus.

public static partial class Module
{
    private static WorldPlotParcel RiftWorldOwnerGateFindPlot(ReducerContext ctx, string plotId)
    {
        if (string.IsNullOrWhiteSpace(plotId) || plotId.Length > 128)
            throw new Exception("A valid plot ID is required.");

        foreach (WorldPlotParcel plot in ctx.Db.WorldPlotParcel.Iter())
            if (string.Equals(plot.PlotId, plotId, StringComparison.Ordinal))
                return plot;

        throw new Exception("World plot was not found: " + plotId);
    }

    private static bool RiftWorldOwnerGateIsAdmin(ReducerContext ctx) =>
        ctx.Db.WorldPlotAdmin.Iter().Any(row => row.Identity == ctx.Sender);

    private static void RiftWorldOwnerGateRequireOwnerOrAdmin(ReducerContext ctx, WorldPlotParcel plot)
    {
        if ((!plot.Owned || plot.Owner != ctx.Sender) && !RiftWorldOwnerGateIsAdmin(ctx))
            throw new Exception("Only this plot's owner or a RiftWorld administrator can manage its Gate Monitor.");
    }

    private static WorldPlotGateMonitor? RiftWorldOwnerGateFindMonitor(ReducerContext ctx, string plotId)
    {
        foreach (WorldPlotGateMonitor row in ctx.Db.WorldPlotGateMonitor.Iter())
            if (string.Equals(row.PlotId, plotId, StringComparison.Ordinal))
                return row;
        return null;
    }

    private static WorldPlotGateRule? RiftWorldOwnerGateFindRule(ReducerContext ctx, string ruleKey)
    {
        foreach (WorldPlotGateRule row in ctx.Db.WorldPlotGateRule.Iter())
            if (string.Equals(row.RuleKey, ruleKey, StringComparison.Ordinal))
                return row;
        return null;
    }

    // Idempotent: create a disabled monitor only if this exact PlotId has none.
    // Existing settings and rules are never reset.
    private static bool RiftWorldOwnerGateEnsureMonitorRow(ReducerContext ctx, string plotId)
    {
        if (RiftWorldOwnerGateFindMonitor(ctx, plotId) is not null)
            return false;

        ctx.Db.WorldPlotGateMonitor.Insert(new WorldPlotGateMonitor
        {
            PlotId = plotId,
            Enabled = false,
            Revision = 1,
            UpdatedAt = ctx.Timestamp
        });
        return true;
    }

    [SpacetimeDB.Reducer]
    public static void EnsureWorldPlotGateMonitorForOwner(ReducerContext ctx, string plotId)
    {
        WorldPlotParcel plot = RiftWorldOwnerGateFindPlot(ctx, plotId);
        RiftWorldOwnerGateRequireOwnerOrAdmin(ctx, plot);
        RiftWorldOwnerGateEnsureMonitorRow(ctx, plot.PlotId);
    }

    [SpacetimeDB.Reducer]
    public static void OwnerConfigureWorldPlotGateMonitor(ReducerContext ctx, string plotId, bool enabled)
    {
        WorldPlotParcel plot = RiftWorldOwnerGateFindPlot(ctx, plotId);
        RiftWorldOwnerGateRequireOwnerOrAdmin(ctx, plot);
        RiftWorldOwnerGateEnsureMonitorRow(ctx, plot.PlotId);

        WorldPlotGateMonitor current = RiftWorldOwnerGateFindMonitor(ctx, plot.PlotId)
            ?? throw new Exception("Gate Monitor could not be created.");

        ctx.Db.WorldPlotGateMonitor.Delete(current);
        ctx.Db.WorldPlotGateMonitor.Insert(new WorldPlotGateMonitor
        {
            PlotId = plot.PlotId,
            Enabled = enabled,
            Revision = checked(current.Revision + 1UL),
            UpdatedAt = ctx.Timestamp
        });
    }

    [SpacetimeDB.Reducer]
    public static void OwnerUpsertWorldPlotGateRule(
        ReducerContext ctx, string plotId, string ruleId, string subjectType,
        string matchValue, string effect, string message, bool enabled)
    {
        WorldPlotParcel plot = RiftWorldOwnerGateFindPlot(ctx, plotId);
        RiftWorldOwnerGateRequireOwnerOrAdmin(ctx, plot);

        string cleanRuleId = (ruleId ?? string.Empty).Trim();
        string cleanSubject = (subjectType ?? string.Empty).Trim();
        string cleanMatch = (matchValue ?? string.Empty).Trim();
        string cleanEffect = (effect ?? string.Empty).Trim().ToLowerInvariant();
        string cleanMessage = (message ?? string.Empty).Trim();

        if (cleanRuleId.Length is < 1 or > 64)
            throw new Exception("Rule ID must contain 1 to 64 characters.");
        if (cleanSubject.Length is < 1 or > 64)
            throw new Exception("Subject type must contain 1 to 64 characters.");
        if (cleanMatch.Length is < 1 or > 200)
            throw new Exception("Match value must contain 1 to 200 characters.");
        if (cleanMessage.Length > 200)
            throw new Exception("Rule message cannot exceed 200 characters.");
        if (cleanEffect is not ("allow" or "deny"))
            throw new Exception("Rule effect must be allow or deny.");

        RiftWorldOwnerGateEnsureMonitorRow(ctx, plot.PlotId);

        // Composite key means identical RuleIds on different plots do not collide.
        string ruleKey = plot.PlotId + ":" + cleanRuleId;
        WorldPlotGateRule? old = RiftWorldOwnerGateFindRule(ctx, ruleKey);
        ulong nextRevision = old is null ? 1UL : checked(old.Value.Revision + 1UL);
        if (old is not null)
            ctx.Db.WorldPlotGateRule.Delete(old.Value);

        ctx.Db.WorldPlotGateRule.Insert(new WorldPlotGateRule
        {
            RuleKey = ruleKey,
            PlotId = plot.PlotId,
            RuleId = cleanRuleId,
            SubjectType = cleanSubject,
            MatchValue = cleanMatch,
            Effect = cleanEffect,
            Message = cleanMessage,
            Enabled = enabled,
            Revision = nextRevision,
            UpdatedAt = ctx.Timestamp
        });

        WorldPlotGateMonitor monitor = RiftWorldOwnerGateFindMonitor(ctx, plot.PlotId)
            ?? throw new Exception("Gate Monitor row is missing.");
        ctx.Db.WorldPlotGateMonitor.Delete(monitor);
        ctx.Db.WorldPlotGateMonitor.Insert(new WorldPlotGateMonitor
        {
            PlotId = monitor.PlotId,
            Enabled = monitor.Enabled,
            Revision = checked(monitor.Revision + 1UL),
            UpdatedAt = ctx.Timestamp
        });
    }

    [SpacetimeDB.Reducer]
    public static void OwnerDeleteWorldPlotGateRule(ReducerContext ctx, string plotId, string ruleId)
    {
        WorldPlotParcel plot = RiftWorldOwnerGateFindPlot(ctx, plotId);
        RiftWorldOwnerGateRequireOwnerOrAdmin(ctx, plot);

        string cleanRuleId = (ruleId ?? string.Empty).Trim();
        if (cleanRuleId.Length is < 1 or > 64)
            throw new Exception("Rule ID must contain 1 to 64 characters.");

        string ruleKey = plot.PlotId + ":" + cleanRuleId;
        WorldPlotGateRule? existing = RiftWorldOwnerGateFindRule(ctx, ruleKey);
        if (existing is null)
            throw new Exception("Gate rule was not found: " + cleanRuleId);

        ctx.Db.WorldPlotGateRule.Delete(existing.Value);

        WorldPlotGateMonitor? monitor = RiftWorldOwnerGateFindMonitor(ctx, plot.PlotId);
        if (monitor is not null)
        {
            ctx.Db.WorldPlotGateMonitor.Delete(monitor.Value);
            ctx.Db.WorldPlotGateMonitor.Insert(new WorldPlotGateMonitor
            {
                PlotId = monitor.Value.PlotId,
                Enabled = monitor.Value.Enabled,
                Revision = checked(monitor.Value.Revision + 1UL),
                UpdatedAt = ctx.Timestamp
            });
        }
    }

    // One-time/backfill migration. Safe to run repeatedly. It creates a
    // disabled monitor only for plots that do not already have one.
    [SpacetimeDB.Reducer]
    public static void MigrateWorldPlotGateMonitors(ReducerContext ctx)
    {
        if (!RiftWorldOwnerGateIsAdmin(ctx))
            throw new Exception("Only a RiftWorld administrator can migrate Gate Monitors.");

        HashSet<string> existing = new(
            ctx.Db.WorldPlotGateMonitor.Iter().Select(row => row.PlotId),
            StringComparer.Ordinal);

        foreach (WorldPlotParcel plot in ctx.Db.WorldPlotParcel.Iter())
        {
            if (string.IsNullOrWhiteSpace(plot.PlotId) || !existing.Add(plot.PlotId))
                continue;

            ctx.Db.WorldPlotGateMonitor.Insert(new WorldPlotGateMonitor
            {
                PlotId = plot.PlotId,
                Enabled = false,
                Revision = 1,
                UpdatedAt = ctx.Timestamp
            });
        }
    }
}
