namespace RiftWorld.WorldPlots;

/// <summary>The SpacetimeDB module writes its own WorldPlotAudit rows, so the client has nothing to add.</summary>
public sealed class NoOpPlotAudit : IWorldPlotAdminAudit
{
    public ValueTask WriteAsync(PlotActor actor, WorldPlotCommand command, WorldPlotResult result, CancellationToken ct = default) =>
        ValueTask.CompletedTask;
}
