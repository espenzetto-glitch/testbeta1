namespace RiftWorld.WorldPlots;

public enum PlotNeed { Exists, Build, Owner }

/// <summary>The one place that decides who may touch a plot (replaces the helpers that were inside the processor).</summary>
public sealed class PlotAccess(IWorldPlotStore store)
{
    public async ValueTask<(PlotSnapshot? Plot, PlotRejected? Denied)> LoadAsync(string plotId, PlotNeed need, PlotActor a, CancellationToken ct)
    {
        var plot = await store.GetPlotAsync(plotId, ct);
        if (plot is null) return (null, new PlotRejected(PlotFailure.NotFound, "Plot does not exist."));

        var isOwner = plot.OwnerId.Length > 0 && string.Equals(plot.OwnerId, a.Identity, StringComparison.OrdinalIgnoreCase);
        if (need == PlotNeed.Exists || a.IsAdmin || isOwner) return (plot, null);

        if (need == PlotNeed.Build && await store.CanCollaborateBuildAsync(plotId, a.Identity, ct)) return (plot, null);

        var message = need == PlotNeed.Build
            ? "You do not have build permission for this plot."
            : "Only the plot owner or an administrator can do this.";
        return (plot, new PlotRejected(PlotFailure.Forbidden, message));
    }

    /// <summary>Runs the action only when the actor has the access that was asked for.</summary>
    public async ValueTask<WorldPlotResult> WithAsync(
        string plotId, PlotNeed need, PlotActor a, CancellationToken ct, Func<PlotSnapshot, ValueTask<WorldPlotResult>> action)
    {
        var (plot, denied) = await LoadAsync(plotId, need, a, ct);
        return denied is not null ? denied : await action(plot!);
    }
}

/// <summary>Everything a submodule can use. The host builds one and hands the same instance to every module.</summary>
public sealed record PlotModuleContext(
    IWorldPlotStore Store,
    IWorldPlotWorld World,
    IWorldPlotAdminAudit Audit,
    WorldPlotOptions Options,
    IWorldPlotTownEconomyStore? Town,
    IWorldPlotGateStore? Gates,
    PlotAccess Access,
    PlotEventBus Events,
    PlotSettings Settings);

/// <summary>
/// A submodule of the WorldPlotHost. A module can handle some commands (typed async methods that the host calls from
/// its one exhaustive switch), react to events from other modules, or both.
/// StartAsync is where a module subscribes to events; StopAsync is where it lets go.
/// </summary>
public abstract class PlotModule(PlotModuleContext ctx)
{
    protected PlotModuleContext Ctx { get; } = ctx;

    public abstract string Name { get; }

    public virtual ValueTask StartAsync(CancellationToken ct) => ValueTask.CompletedTask;

    public virtual ValueTask StopAsync(CancellationToken ct) => ValueTask.CompletedTask;

    protected static ValueTask<WorldPlotResult> Reject(PlotFailure reason, string message) =>
        ValueTask.FromResult(PlotOutcome.Reject(reason, message));

    /// <summary>Gate monitor and dungeon commands need the gate store; without it they answer Unavailable.</summary>
    protected ValueTask<WorldPlotResult> WithGatesAsync(
        string plotId, PlotNeed need, PlotActor a, CancellationToken ct, Func<IWorldPlotGateStore, ValueTask<WorldPlotResult>> action) =>
        Ctx.Gates is { } gates
            ? Ctx.Access.WithAsync(plotId, need, a, ct, _ => action(gates))
            : Reject(PlotFailure.Unavailable, "No gate-monitor store is registered.");
}
