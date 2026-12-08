namespace RiftWorld.WorldPlots;

/// <summary>Anything that is scoped to one plot. The processor uses it to serialize work per plot.</summary>
public interface IPlotScoped
{
    string PlotId { get; }
}

public sealed record PlotActor(string Identity, bool IsAdmin = false);

public sealed record PlotTransform(
    float X, float Y, float Z,
    float RotX, float RotY, float RotZ,
    float ScaleX, float ScaleY, float ScaleZ)
{
    /// <summary>True when no component is NaN or infinite and every scale is positive.</summary>
    public bool IsValid =>
        float.IsFinite(X) && float.IsFinite(Y) && float.IsFinite(Z) &&
        float.IsFinite(RotX) && float.IsFinite(RotY) && float.IsFinite(RotZ) &&
        float.IsFinite(ScaleX) && float.IsFinite(ScaleY) && float.IsFinite(ScaleZ) &&
        ScaleX > 0 && ScaleY > 0 && ScaleZ > 0;
}

public sealed record PlotBounds(float MinX, float MinY, float MinZ, float MaxX, float MaxY, float MaxZ)
{
    public bool IsValid =>
        float.IsFinite(MinX) && float.IsFinite(MinY) && float.IsFinite(MinZ) &&
        float.IsFinite(MaxX) && float.IsFinite(MaxY) && float.IsFinite(MaxZ) &&
        MinX < MaxX && MinY < MaxY && MinZ < MaxZ;

    public bool Contains(PlotTransform t) =>
        t.X >= MinX && t.X <= MaxX && t.Y >= MinY && t.Y <= MaxY && t.Z >= MinZ && t.Z <= MaxZ;
}

public sealed record PlotObjectData(
    string ObjectId, string PlotId, string OwnerId, string PrefabId,
    PlotTransform Transform, string JsonData, long Revision);

public sealed record PlotSnapshot(
    string PlotId, string OwnerId, string SceneId, PlotBounds Bounds,
    long Price, bool IsLocked, bool IsForSale, int MaxObjects, int ObjectCount, long Revision);

public sealed record WorldPlotOptions(int MaxJsonBytes = 16_384);
