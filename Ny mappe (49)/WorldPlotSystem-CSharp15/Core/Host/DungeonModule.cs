namespace RiftWorld.WorldPlots;

/// <summary>Dungeon configuration and instance requests.</summary>
public sealed class DungeonModule(PlotModuleContext ctx) : PlotModule(ctx)
{
    private const int MaxIdLength = 64;

    public override string Name => "Dungeons";

    public ValueTask<WorldPlotResult> ConfigureAsync(ConfigureDungeon c, PlotActor a, CancellationToken ct) =>
        string.IsNullOrWhiteSpace(c.DungeonType) || string.IsNullOrWhiteSpace(c.Difficulty) || c.MaxPartySize == 0
            ? Reject(PlotFailure.InvalidRequest, "Dungeon type, difficulty and a party size of at least 1 are required.")
            : WithGatesAsync(c.PlotId, PlotNeed.Owner, a, ct, g => g.ConfigureDungeonAsync(c, a, ct));

    public ValueTask<WorldPlotResult> RequestInstanceAsync(RequestDungeonInstance c, PlotActor a, CancellationToken ct) =>
        string.IsNullOrWhiteSpace(c.RequestId) || c.RequestId.Length > MaxIdLength
            ? Reject(PlotFailure.InvalidRequest, "A request id of 1 to 64 characters is required.")
            : WithGatesAsync(c.PlotId, PlotNeed.Exists, a, ct, g => g.RequestDungeonInstanceAsync(c.PlotId, c.RequestId, a, ct));
}
