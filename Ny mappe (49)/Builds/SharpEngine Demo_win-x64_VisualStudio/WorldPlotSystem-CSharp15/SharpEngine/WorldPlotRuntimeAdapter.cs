using RiftWorld.WorldPlots;

namespace RiftWorld.SharpEngine.WorldPlots;

/// <summary>
/// Implement this against the existing SharpEngine World/GameObject API.
/// This bridge is intentionally additive: it never owns or replaces WorldStreamer.
/// </summary>
public sealed class WorldPlotRuntimeAdapter(IWorldPlotEngineApi engine) : IWorldPlotWorld
{
    public ValueTask SpawnOrUpdateAsync(PlotObjectData item, CancellationToken ct = default) => engine.UpsertNativeObjectAsync(item, ct);
    public ValueTask RemoveAsync(string objectId, CancellationToken ct = default) => engine.RemoveNativeObjectAsync(objectId, ct);
    public ValueTask<IReadOnlyList<PlotObjectData>> CapturePlotAsync(string plotId, CancellationToken ct = default) => engine.CaptureNativePlotAsync(plotId, ct);
    public ValueTask ApplyBlueprintAsync(string plotId, string blueprintId, CancellationToken ct = default) => engine.ApplyBlueprintAsync(plotId, blueprintId, ct);
    public ValueTask RefreshChunkAsync(string sceneId, int chunkX, int chunkZ, CancellationToken ct = default) => engine.RefreshStreamedChunkAsync(sceneId, chunkX, chunkZ, ct);
}

public interface IWorldPlotEngineApi
{
    ValueTask UpsertNativeObjectAsync(PlotObjectData item, CancellationToken ct = default);
    ValueTask RemoveNativeObjectAsync(string objectId, CancellationToken ct = default);
    ValueTask<IReadOnlyList<PlotObjectData>> CaptureNativePlotAsync(string plotId, CancellationToken ct = default);
    ValueTask ApplyBlueprintAsync(string plotId, string blueprintId, CancellationToken ct = default);
    ValueTask RefreshStreamedChunkAsync(string sceneId, int chunkX, int chunkZ, CancellationToken ct = default);
}
