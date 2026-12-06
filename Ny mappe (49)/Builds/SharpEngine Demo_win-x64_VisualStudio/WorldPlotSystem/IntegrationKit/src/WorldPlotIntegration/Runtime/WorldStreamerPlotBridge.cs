using RiftWorld.WorldPlots.Domain;

namespace RiftWorld.WorldPlots.Runtime;

/// <summary>
/// Additive bridge for WorldStreamer chunk lifecycle callbacks. Call OnChunkLoaded
/// and OnChunkUnloading from the existing chunk lifecycle; do not replace the
/// existing loader or its player/entity synchronization.
/// </summary>
public sealed class WorldStreamerPlotBridge : IDisposable
{
    private readonly IPlotReplicationSource _source;
    private readonly IPlotNativeObjectAdapter _native;
    private readonly IGameThreadDispatcher _dispatcher;
    private readonly Dictionary<PlotChunkKey, HashSet<string>> _objectsByChunk = new();
    private readonly HashSet<PlotChunkKey> _loadedChunks = new();
    private bool _disposed;

    public WorldStreamerPlotBridge(
        IPlotReplicationSource source,
        IPlotNativeObjectAdapter native,
        IGameThreadDispatcher dispatcher)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _native = native ?? throw new ArgumentNullException(nameof(native));
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _source.ObjectUpserted += HandleObjectUpserted;
        _source.ObjectDeleted += HandleObjectDeleted;
    }

    public void OnChunkLoaded(PlotChunkKey chunk)
    {
        ThrowIfDisposed();
        _dispatcher.Post(() =>
        {
            if (_disposed || !_loadedChunks.Add(chunk)) return;
            var objects = _source.ReadObjectsForChunk(chunk);
            foreach (var item in objects)
                AddOrUpdateLoadedObject(chunk, item);
        });
    }

    public void OnChunkUnloading(PlotChunkKey chunk)
    {
        ThrowIfDisposed();
        _dispatcher.Post(() =>
        {
            if (_disposed || !_loadedChunks.Remove(chunk)) return;
            if (!_objectsByChunk.Remove(chunk, out var ids)) return;
            foreach (var stableId in ids)
                _native.Remove(stableId);
        });
    }

    private void HandleObjectUpserted(PlotObjectRecord item) =>
        _dispatcher.Post(() =>
        {
            if (_disposed) return;
            var newChunk = new PlotChunkKey(item.ChunkX, item.ChunkZ);
            var stableId = StableId(item.PlotId, item.ObjectId);
            // Remove any previous chunk registration before adding its new anchor chunk.
            var removedFromLoadedChunk = false;
            foreach (var pair in _objectsByChunk.ToArray())
            {
                if (pair.Key != newChunk && pair.Value.Remove(stableId))
                {
                    removedFromLoadedChunk = true;
                    if (pair.Value.Count == 0) _objectsByChunk.Remove(pair.Key);
                }
            }
            if (_loadedChunks.Contains(newChunk))
                AddOrUpdateLoadedObject(newChunk, item);
            else if (removedFromLoadedChunk)
                _native.Remove(stableId);
        });

    private void HandleObjectDeleted(string plotId, string objectId) =>
        _dispatcher.Post(() =>
        {
            if (_disposed) return;
            var stableId = StableId(plotId, objectId);
            var wasLoaded = false;
            foreach (var pair in _objectsByChunk.ToArray())
            {
                if (pair.Value.Remove(stableId)) wasLoaded = true;
                if (pair.Value.Count == 0) _objectsByChunk.Remove(pair.Key);
            }
            if (wasLoaded) _native.Remove(stableId);
        });

    private void AddOrUpdateLoadedObject(PlotChunkKey chunk, PlotObjectRecord item)
    {
        if (!_objectsByChunk.TryGetValue(chunk, out var ids))
            _objectsByChunk[chunk] = ids = new HashSet<string>(StringComparer.Ordinal);
        var stableId = StableId(item.PlotId, item.ObjectId);
        ids.Add(stableId);
        _native.Upsert(stableId, item);
    }

    private static string StableId(string plotId, string objectId) => $"plot/{plotId}/object/{objectId}";

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _source.ObjectUpserted -= HandleObjectUpserted;
        _source.ObjectDeleted -= HandleObjectDeleted;
        _disposed = true;
        _dispatcher.Post(() =>
        {
            foreach (var ids in _objectsByChunk.Values)
                foreach (var id in ids)
                    _native.Remove(id);
            _objectsByChunk.Clear();
            _loadedChunks.Clear();
        });
    }
}
