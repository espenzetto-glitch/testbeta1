using RiftWorld.WorldPlots;

namespace RiftWorld.Admin.WorldPlots;

/// <summary>Dynamic admin UI should call these methods; all operations use the same command union.</summary>
public sealed class WorldPlotAdminService(WorldPlotCommandProcessor processor)
{
    public ValueTask<WorldPlotExecution> CreateOrUpdateSaleSettings(string plotId, bool forSale, bool locked, long price, PlotActor admin, CancellationToken ct = default)
    {
        if (!admin.IsAdmin) return ValueTask.FromResult(WorldPlotExecution.Fail("forbidden", "Administrator permission required."));
        return processor.ExecuteAsync(new SetPlotForSale(plotId, forSale), admin, ct)
            .ContinueWithSecond(() => processor.ExecuteAsync(new SetPlotLocked(plotId, locked), admin, ct))
            .ContinueWithSecond(() => processor.ExecuteAsync(new SetPlotPrice(plotId, price), admin, ct));
    }
}

internal static class PlotValueTaskExtensions
{
    public static async ValueTask<WorldPlotExecution> ContinueWithSecond(this ValueTask<WorldPlotExecution> first, Func<ValueTask<WorldPlotExecution>> next)
    {
        var result = await first;
        return result.Success ? await next() : result;
    }
}
