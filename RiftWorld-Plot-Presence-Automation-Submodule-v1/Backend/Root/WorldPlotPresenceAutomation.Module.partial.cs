// RIFTWORLD_PLOT_PRESENCE_AUTOMATION_ROOT_INTEGRATION_V1
// C# 15 HOST PROFILE: this file is compiled by the existing StdbModule.csproj,
// whose LangVersion remains 15.0. The referenced SpacetimeDB submodule assembly
// is intentionally compiled separately with LangVersion 14.0, the currently
// documented C# submodule language boundary. Do not pass a global -p:LangVersion
// override: it would flow into the referenced submodule project.
#nullable enable
using SpacetimeDB;

public static partial class Module
{
    private static void WorldPlotPresenceAutomationRecordDeparture(ReducerContext ctx, WorldPlotGateOccupant row)
    {
        var plot = ctx.Db.WorldPlotParcel.Iter()
            .FirstOrDefault(candidate => candidate.PlotId == row.PlotId);
        bool isOwner = !string.IsNullOrWhiteSpace(plot.PlotId) && plot.Owned &&
            string.Equals(plot.Owner.ToString(), row.PlayerIdentity, System.StringComparison.OrdinalIgnoreCase);

        RiftWorld.PlotPresenceAutomation.Functions.LeavePresence(
            ctx.As.PlotPresenceAutomation,
            row.PlotId,
            row.PlayerIdentity,
            row.DisplayName,
            isOwner ? "owner" : "visitor",
            row.SceneId,
            row.X,
            row.Y,
            row.Z,
            WorldPlotGateNowMicroseconds(ctx));
    }

    /// <summary>Owner/manager-only rule creation. The library itself is not a public client write endpoint.</summary>
    [SpacetimeDB.Reducer]
    public static void OwnerUpsertWorldPlotPresenceAutomationRule(
        ReducerContext ctx,
        string plotId,
        string ruleId,
        string eventType,
        string actionType,
        string configJson,
        bool enabled)
    {
        WorldPlotGateRequireManager(ctx, plotId);
        RiftWorld.PlotPresenceAutomation.Functions.UpsertRule(
            ctx.As.PlotPresenceAutomation,
            plotId,
            ruleId,
            eventType,
            actionType,
            configJson,
            enabled,
            ctx.Sender.ToString(),
            WorldPlotGateNowMicroseconds(ctx));
    }

    /// <summary>Owner/manager-only rule deletion.</summary>
    [SpacetimeDB.Reducer]
    public static void OwnerDeleteWorldPlotPresenceAutomationRule(
        ReducerContext ctx,
        string plotId,
        string ruleId)
    {
        WorldPlotGateRequireManager(ctx, plotId);
        RiftWorld.PlotPresenceAutomation.Functions.DeleteRule(
            ctx.As.PlotPresenceAutomation,
            plotId,
            ruleId);
    }
}
