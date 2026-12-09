namespace RiftWorld.WorldPlots;

/// <summary>
/// The plot monitor: writes every finished command to the audit (activity feed) and builds the per-plot view
/// (plot, gate rules, dungeon, requests) for panels.
/// </summary>
public sealed class MonitorModule(PlotModuleContext ctx) : PlotModule(ctx)
{
    private IDisposable? _subscription;

    public override string Name => "Monitor";

    /// <summary>The audit as an activity log, when it is one (WorldPlotClient.CreateWithMonitor uses PlotActivityLog).</summary>
    public PlotActivityLog? Log => Ctx.Audit as PlotActivityLog;

    public override ValueTask StartAsync(CancellationToken ct)
    {
        _subscription = Ctx.Events.Subscribe<PlotCommandCompleted>((e, t) => Ctx.Audit.WriteAsync(e.Actor, e.Command, e.Result, t));
        return ValueTask.CompletedTask;
    }

    public override ValueTask StopAsync(CancellationToken ct)
    {
        _subscription?.Dispose();
        _subscription = null;
        return ValueTask.CompletedTask;
    }

    public async ValueTask<PlotMonitorView?> GetViewAsync(string plotId, CancellationToken ct = default)
    {
        var plot = await Ctx.Store.GetPlotAsync(plotId, ct);
        if (plot is null) return null;
        var gates = Ctx.Gates;
        return new PlotMonitorView(plot, gates?.GetGateMonitor(plotId), gates?.GetDungeon(plotId),
            gates?.GetDungeonRequests(plotId) ?? Array.Empty<DungeonRequestData>());
    }
}
