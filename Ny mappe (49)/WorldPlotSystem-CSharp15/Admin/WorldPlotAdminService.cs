using RiftWorld.WorldPlots;

namespace RiftWorld.Admin.WorldPlots;

/// <summary>Thin entry point for the admin UI. Every method builds union commands and hands them to the processor.</summary>
public sealed class WorldPlotAdminService(WorldPlotProcessor processor)
{
    /// <summary>Sale, lock and price as one command (replaces three chained calls).</summary>
    public ValueTask<WorldPlotResult> ConfigurePlotAsync(string plotId, bool forSale, bool locked, ulong price, PlotActor admin, CancellationToken ct = default) =>
        processor.ExecuteAsync(new AdminConfigurePlot(plotId, forSale, locked, price), admin, ct);

    public ValueTask<WorldPlotResult> CreateParcelAsync(string plotId, string sceneName, PlotBounds bounds, ulong price, uint maxObjects, PlotActor admin, CancellationToken ct = default) =>
        processor.ExecuteAsync(new CreatePlotParcel(plotId, sceneName, bounds, price, maxObjects), admin, ct);

    /// <summary>Several commands in order; stops at the first one that is not accepted.</summary>
    public ValueTask<WorldPlotResult> RunAsync(IEnumerable<WorldPlotCommand> commands, PlotActor admin, CancellationToken ct = default) =>
        processor.ExecuteSequenceAsync(commands, admin, ct);
}
