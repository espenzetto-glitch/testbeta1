namespace RiftWorld.WorldPlots;

/// <summary>
/// The only module that touches the running game world. It listens to events from the other modules
/// (object saved/removed, blueprint loaded, scene open, chunk refresh) and applies them.
/// </summary>
public sealed class StreamingModule(PlotModuleContext ctx) : PlotModule(ctx)
{
    private readonly List<IDisposable> _subscriptions = new();

    public override string Name => "Streaming";

    public override ValueTask StartAsync(CancellationToken ct)
    {
        var bus = Ctx.Events;
        var world = Ctx.World;
        _subscriptions.Add(bus.Subscribe<PlotObjectSaved>((e, t) => world.SpawnOrUpdateAsync(e.Item, t)));
        _subscriptions.Add(bus.Subscribe<PlotObjectRemoved>((e, t) => world.RemoveAsync(e.ObjectId, t)));
        _subscriptions.Add(bus.Subscribe<PlotBlueprintLoaded>((e, t) => world.ApplyBlueprintAsync(e.PlotId, e.BlueprintId, t)));
        _subscriptions.Add(bus.Subscribe<PlotSceneOpenRequested>((e, t) => world.OpenSceneAsync(e.PlotId, e.SceneId, t)));
        _subscriptions.Add(bus.Subscribe<PlotChunkRefreshRequested>((e, t) => world.RefreshChunkAsync(e.SceneId, e.ChunkX, e.ChunkZ, t)));
        return ValueTask.CompletedTask;
    }

    public override ValueTask StopAsync(CancellationToken ct)
    {
        foreach (var s in _subscriptions) s.Dispose();
        _subscriptions.Clear();
        return ValueTask.CompletedTask;
    }

    public async ValueTask<WorldPlotResult> OpenSceneAsync(OpenPlotScene c, CancellationToken ct)
    {
        var plot = await Ctx.Store.GetPlotAsync(c.PlotId, ct);
        if (plot is null) return PlotOutcome.Reject(PlotFailure.NotFound, "Plot does not exist.");
        await Ctx.Events.PublishAsync(new PlotSceneOpenRequested(c.PlotId, c.SceneId), ct);
        return PlotOutcome.Ok("Plot scene opened.");
    }

    public async ValueTask<WorldPlotResult> RefreshChunkAsync(RefreshPlotChunk c, CancellationToken ct)
    {
        await Ctx.Events.PublishAsync(new PlotChunkRefreshRequested(c.SceneId, c.ChunkX, c.ChunkZ), ct);
        return PlotOutcome.Ok("Plot chunk refreshed.");
    }
}
