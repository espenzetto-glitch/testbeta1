using RiftWorld.WorldPlots.Domain;

namespace RiftWorld.WorldPlots.Runtime;

/// <summary>Implemented by the existing WorldStreamer integration.</summary>
public interface IPlotReplicationSource
{
    event Action<PlotObjectRecord>? ObjectUpserted;
    event Action<string, string>? ObjectDeleted;
    IReadOnlyList<PlotObjectRecord> ReadObjectsForChunk(PlotChunkKey chunk);
}

/// <summary>Implemented with SharpEngine's actual native scene/object APIs.</summary>
public interface IPlotNativeObjectAdapter
{
    void Upsert(string stableObjectId, PlotObjectRecord value);
    void Remove(string stableObjectId);
}

/// <summary>Marshals SpacetimeDB callbacks onto the SharpEngine/game thread.</summary>
public interface IGameThreadDispatcher
{
    void Post(Action action);
}
