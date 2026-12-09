namespace RiftWorld.WorldPlots;

/// <summary>
/// Compatibility facade over <see cref="WorldPlotHost"/>. Existing code that creates a WorldPlotProcessor keeps working;
/// all behaviour now lives in the host and its submodules (see Core/Host).
/// </summary>
public sealed class WorldPlotProcessor(
    IWorldPlotStore store,
    IWorldPlotWorld world,
    IWorldPlotAdminAudit audit,
    WorldPlotOptions? options = null,
    IWorldPlotTownEconomyStore? town = null,
    IWorldPlotGateStore? gates = null)
{
    public WorldPlotHost Host { get; } = new(store, world, audit, options, town, gates);

    public ValueTask<WorldPlotResult> ExecuteAsync(WorldPlotCommand command, PlotActor actor, CancellationToken ct = default) =>
        Host.ExecuteAsync(command, actor, ct);

    public ValueTask<WorldPlotResult> ExecuteSequenceAsync(IEnumerable<WorldPlotCommand> commands, PlotActor actor, CancellationToken ct = default) =>
        Host.ExecuteSequenceAsync(commands, actor, ct);
}
