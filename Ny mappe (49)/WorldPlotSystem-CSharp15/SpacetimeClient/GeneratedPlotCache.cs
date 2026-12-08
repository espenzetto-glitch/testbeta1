using SpacetimeDB.Types;

namespace RiftWorld.WorldPlots.Client;

/// <summary>Reads the client's local copy of the WorldPlot tables (filled by the subscription).</summary>
public sealed class GeneratedPlotCache(DbConnection conn) : IPlotCacheReader
{
    public PlotSnapshot? GetPlot(string plotId)
    {
        if (conn.Db.WorldPlotParcel.PlotId.Find(plotId) is not { } p) return null;
        var count = conn.Db.WorldPlotObject.Iter().Count(o => o.PlotId == plotId);
        return new PlotSnapshot(
            p.PlotId,
            p.Owned ? Hex(p.Owner) : "",
            p.SceneId,
            new PlotBounds(p.MinX, p.MinY, p.MinZ, p.MaxX, p.MaxY, p.MaxZ),
            ToLong(p.Price), p.IsLocked, p.IsForSale, (int)Math.Min(p.MaxObjects, int.MaxValue), count, ToLong(p.Revision));
    }

    public IReadOnlyList<PlotObjectData> GetObjects(string plotId) =>
        conn.Db.WorldPlotObject.Iter()
            .Where(o => o.PlotId == plotId)
            .Select(o => new PlotObjectData(
                o.ObjectId, o.PlotId, Hex(o.Owner), o.PrefabId,
                new PlotTransform(o.X, o.Y, o.Z, o.RotX, o.RotY, o.RotZ, o.ScaleX, o.ScaleY, o.ScaleZ),
                o.JsonData, ToLong(o.Revision)))
            .ToList();

    public bool CanCollaborateBuild(string plotId, string identity) =>
        conn.Db.WorldPlotCollaborator.Iter().Any(c =>
            c.PlotId == plotId && c.CanBuild && string.Equals(Hex(c.Collaborator), identity, StringComparison.OrdinalIgnoreCase));

    internal static string Hex(SpacetimeDB.Identity id) => id.ToString().ToLowerInvariant();
    private static long ToLong(ulong v) => v > long.MaxValue ? long.MaxValue : (long)v;
}
