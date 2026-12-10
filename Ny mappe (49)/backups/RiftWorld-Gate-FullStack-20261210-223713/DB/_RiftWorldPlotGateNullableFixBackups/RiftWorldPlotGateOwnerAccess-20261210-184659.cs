// RIFTWORLD_PLOT_GATE_OWNER_ACCESS_CSHARP15_V1
#nullable enable
using System;
using System.Linq;
using SpacetimeDB;

// These command cases are internal to the existing MAIN SpacetimeDB module.
// Public reducer endpoints remain scalar for stable SpacetimeDB wire bindings.
public sealed record RiftWorldOwnerGateEnsureCommand(string PlotId);
public sealed record RiftWorldOwnerGateConfigureCommand(string PlotId, bool Enabled);
public sealed record RiftWorldOwnerGateUpsertRuleCommand(
    string PlotId,
    string RuleId,
    string SubjectType,
    string MatchValue,
    string Effect,
    string Message,
    bool Enabled);
public sealed record RiftWorldOwnerGateDeleteRuleCommand(string PlotId, string RuleId);
public sealed record RiftWorldOwnerGateMigrateCommand();

public union RiftWorldPlotGateCommand(
    RiftWorldOwnerGateEnsureCommand,
    RiftWorldOwnerGateConfigureCommand,
    RiftWorldOwnerGateUpsertRuleCommand,
    RiftWorldOwnerGateDeleteRuleCommand,
    RiftWorldOwnerGateMigrateCommand);

public static partial class Module
{
    private static bool DispatchRiftWorldPlotGateCommand(
        ReducerContext ctx,
        RiftWorldPlotGateCommand command) => command switch
    {
        RiftWorldOwnerGateEnsureCommand c => RiftWorldOwnerGateEnsureMonitorCore(ctx, c.PlotId),
        RiftWorldOwnerGateConfigureCommand c => RiftWorldOwnerGateConfigureMonitorCore(ctx, c.PlotId, c.Enabled),
        RiftWorldOwnerGateUpsertRuleCommand c => RiftWorldOwnerGateUpsertRuleCore(ctx, c),
        RiftWorldOwnerGateDeleteRuleCommand c => RiftWorldOwnerGateDeleteRuleCore(ctx, c.PlotId, c.RuleId),
        RiftWorldOwnerGateMigrateCommand => RiftWorldOwnerGateMigrateAllCore(ctx)
    };

    // The normal player connection can call this for a plot it owns. It is
    // idempotent: an existing monitor is never reset or overwritten.
    [SpacetimeDB.Reducer]
    public static void EnsureWorldPlotGateMonitorForOwner(ReducerContext ctx, string plotId) =>
        DispatchRiftWorldPlotGateCommand(ctx, new RiftWorldOwnerGateEnsureCommand(plotId));

    // Plot owner or RiftWorld administrator may enable/disable their plot monitor.
    [SpacetimeDB.Reducer]
    public static void OwnerConfigureWorldPlotGateMonitor(
        ReducerContext ctx,
        string plotId,
        bool enabled) =>
        DispatchRiftWorldPlotGateCommand(ctx, new RiftWorldOwnerGateConfigureCommand(plotId, enabled));

    // Plot owner or RiftWorld administrator may add or update a rule on this plot.
    [SpacetimeDB.Reducer]
    public static void OwnerUpsertWorldPlotGateRule(
        ReducerContext ctx,
        string plotId,
        string ruleId,
        string subjectType,
        string matchValue,
        string effect,
        string message,
        bool enabled) =>
        DispatchRiftWorldPlotGateCommand(
            ctx,
            new RiftWorldOwnerGateUpsertRuleCommand(
                plotId, ruleId, subjectType, matchValue, effect, message, enabled));

    // Plot owner or RiftWorld administrator may delete a rule on this plot.
    [SpacetimeDB.Reducer]
    public static void OwnerDeleteWorldPlotGateRule(
        ReducerContext ctx,
        string plotId,
        string ruleId) =>
        DispatchRiftWorldPlotGateCommand(ctx, new RiftWorldOwnerGateDeleteRuleCommand(plotId, ruleId));

    // Run once after deploying this patch to create a disabled monitor for every
    // existing plot. Safe to repeat; it does not modify existing monitor settings.
    [SpacetimeDB.Reducer]
    public static void MigrateWorldPlotGateMonitors(ReducerContext ctx) =>
        DispatchRiftWorldPlotGateCommand(ctx, new RiftWorldOwnerGateMigrateCommand());

    private static WorldPlotParcel RiftWorldOwnerGateFindPlotOrThrow(ReducerContext ctx, string plotId)
    {
        if (string.IsNullOrWhiteSpace(plotId) || plotId.Length > 128)
            throw new Exception("A valid plot ID is required.");

        foreach (var plot in ctx.Db.WorldPlotParcel.Iter())
        {
            if (string.Equals(plot.PlotId, plotId, StringComparison.Ordinal))
                return plot;
        }

        throw new Exception("World plot was not found: " + plotId);
    }

    private static bool RiftWorldOwnerGateIsPlotOwner(WorldPlotParcel plot, Identity sender) =>
        plot.Owned && plot.Owner == sender;

    private static bool RiftWorldOwnerGateIsAdministrator(ReducerContext ctx) =>
        ctx.Db.WorldPlotAdmin.Iter().Any(row => row.Identity == ctx.Sender);

    private static void RiftWorldOwnerGateRequireManager(ReducerContext ctx, WorldPlotParcel plot)
    {
        if (!RiftWorldOwnerGateIsPlotOwner(plot, ctx.Sender) && !RiftWorldOwnerGateIsAdministrator(ctx))
            throw new Exception("Only the owner of this plot or a RiftWorld administrator can manage its Gate Monitor.");
    }

    private static WorldPlotGateMonitor? RiftWorldOwnerGateFindMonitor(ReducerContext ctx, string plotId)
    {
        foreach (var monitor in ctx.Db.WorldPlotGateMonitor.Iter())
        {
            if (string.Equals(monitor.PlotId, plotId, StringComparison.Ordinal))
                return monitor;
        }

        return null;
    }

    private static WorldPlotGateRule? RiftWorldOwnerGateFindRule(ReducerContext ctx, string ruleKey)
    {
        foreach (var rule in ctx.Db.WorldPlotGateRule.Iter())
        {
            if (string.Equals(rule.RuleKey, ruleKey, StringComparison.Ordinal))
                return rule;
        }

        return null;
    }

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

    private static bool RiftWorldOwnerGateEnsureMonitorCore(ReducerContext ctx, string plotId)
    {
        var plot = RiftWorldOwnerGateFindPlotOrThrow(ctx, plotId);
        RiftWorldOwnerGateRequireManager(ctx, plot);
        return RiftWorldOwnerGateEnsureMonitorRow(ctx, plot.PlotId);
    }

    private static bool RiftWorldOwnerGateConfigureMonitorCore(
        ReducerContext ctx,
        string plotId,
        bool enabled)
    {
        var plot = RiftWorldOwnerGateFindPlotOrThrow(ctx, plotId);
        RiftWorldOwnerGateRequireManager(ctx, plot);
        RiftWorldOwnerGateEnsureMonitorRow(ctx, plot.PlotId);

        var current = RiftWorldOwnerGateFindMonitor(ctx, plot.PlotId)
            ?? throw new Exception("Gate Monitor could not be created.");

        ctx.Db.WorldPlotGateMonitor.Delete(current.Value);
        ctx.Db.WorldPlotGateMonitor.Insert(new WorldPlotGateMonitor
        {
            PlotId = plot.PlotId,
            Enabled = enabled,
            Revision = checked(current.Value.Revision + 1UL),
            UpdatedAt = ctx.Timestamp
        });

        return true;
    }

    private static void RiftWorldOwnerGateTouchMonitor(ReducerContext ctx, string plotId)
    {
        var monitor = RiftWorldOwnerGateFindMonitor(ctx, plotId);
        if (monitor is null)
            return;

        ctx.Db.WorldPlotGateMonitor.Delete(monitor.Value);
        ctx.Db.WorldPlotGateMonitor.Insert(new WorldPlotGateMonitor
        {
            PlotId = plotId,
            Enabled = monitor.Value.Enabled,
            Revision = checked(monitor.Value.Revision + 1UL),
            UpdatedAt = ctx.Timestamp
        });
    }

    private static bool RiftWorldOwnerGateUpsertRuleCore(
        ReducerContext ctx,
        RiftWorldOwnerGateUpsertRuleCommand command)
    {
        var plot = RiftWorldOwnerGateFindPlotOrThrow(ctx, command.PlotId);
        RiftWorldOwnerGateRequireManager(ctx, plot);

        string ruleId = (command.RuleId ?? string.Empty).Trim();
        string subjectType = (command.SubjectType ?? string.Empty).Trim();
        string matchValue = (command.MatchValue ?? string.Empty).Trim();
        string effect = (command.Effect ?? string.Empty).Trim().ToLowerInvariant();
        string message = (command.Message ?? string.Empty).Trim();

        if (ruleId.Length is < 1 or > 64)
            throw new Exception("Rule ID must contain between 1 and 64 characters.");
        if (subjectType.Length is < 1 or > 64)
            throw new Exception("Subject type must contain between 1 and 64 characters.");
        if (matchValue.Length is < 1 or > 200)
            throw new Exception("Match value must contain between 1 and 200 characters.");
        if (message.Length > 200)
            throw new Exception("Rule message cannot exceed 200 characters.");
        if (effect is not ("allow" or "deny"))
            throw new Exception("Rule effect must be 'allow' or 'deny'.");

        RiftWorldOwnerGateEnsureMonitorRow(ctx, plot.PlotId);

        string ruleKey = plot.PlotId + ":" + ruleId;
        var old = RiftWorldOwnerGateFindRule(ctx, ruleKey);
        ulong nextRevision = old is null ? 1UL : checked(old.Value.Revision + 1UL);

        if (old is not null)
            ctx.Db.WorldPlotGateRule.Delete(old.Value);

        ctx.Db.WorldPlotGateRule.Insert(new WorldPlotGateRule
        {
            RuleKey = ruleKey,
            PlotId = plot.PlotId,
            RuleId = ruleId,
            SubjectType = subjectType,
            MatchValue = matchValue,
            Effect = effect,
            Message = message,
            Enabled = command.Enabled,
            Revision = nextRevision,
            UpdatedAt = ctx.Timestamp
        });

        RiftWorldOwnerGateTouchMonitor(ctx, plot.PlotId);
        return true;
    }

    private static bool RiftWorldOwnerGateDeleteRuleCore(
        ReducerContext ctx,
        string plotId,
        string ruleId)
    {
        var plot = RiftWorldOwnerGateFindPlotOrThrow(ctx, plotId);
        RiftWorldOwnerGateRequireManager(ctx, plot);

        string cleanRuleId = (ruleId ?? string.Empty).Trim();
        if (cleanRuleId.Length is < 1 or > 64)
            throw new Exception("Rule ID must contain between 1 and 64 characters.");

        string ruleKey = plot.PlotId + ":" + cleanRuleId;
        var existing = RiftWorldOwnerGateFindRule(ctx, ruleKey);
        if (existing is null)
            throw new Exception("Gate rule was not found: " + cleanRuleId);

        ctx.Db.WorldPlotGateRule.Delete(existing.Value);
        RiftWorldOwnerGateTouchMonitor(ctx, plot.PlotId);
        return true;
    }

    private static bool RiftWorldOwnerGateMigrateAllCore(ReducerContext ctx)
    {
        if (!RiftWorldOwnerGateIsAdministrator(ctx))
            throw new Exception("Only a RiftWorld administrator can migrate Gate Monitors.");

        var existingPlotIds = new System.Collections.Generic.HashSet<string>(
            ctx.Db.WorldPlotGateMonitor.Iter().Select(row => row.PlotId),
            StringComparer.Ordinal);

        foreach (var plot in ctx.Db.WorldPlotParcel.Iter())
        {
            if (!existingPlotIds.Add(plot.PlotId))
                continue;

            ctx.Db.WorldPlotGateMonitor.Insert(new WorldPlotGateMonitor
            {
                PlotId = plot.PlotId,
                Enabled = false,
                Revision = 1,
                UpdatedAt = ctx.Timestamp
            });
        }

        return true;
    }
}
