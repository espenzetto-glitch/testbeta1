using RiftWorld.WorldPlots.Domain;

namespace RiftWorld.WorldPlots.Server;

/// <summary>
/// Implement this inside the existing SpacetimeDB module. Every method must use
/// the same ReducerContext/database transaction. In particular, TryDebitGold
/// must update the existing MMO wallet table, not a second plot-only wallet.
/// </summary>
public interface IPlotTransaction
{
    PlotDefinition? FindPlot(string plotId);
    void UpdatePlot(PlotDefinition plot);

    /// <summary>
    /// Atomically debits the caller's EXISTING gold balance. Return false when
    /// the wallet is missing or has insufficient funds. Do not call an external
    /// service: this must be a write in the current SpacetimeDB reducer txn.
    /// </summary>
    bool TryDebitGold(string playerIdentity, long amount);

    bool IsAdministrator(string playerIdentity);
    PlotPermission GetPermission(string plotId, string playerIdentity);

    PlotObjectRecord? FindObject(string plotId, string objectId);
    IEnumerable<PlotObjectRecord> GetObjectsForChunk(PlotChunkKey chunk);
    IReadOnlyList<PlotObjectRecord> GetObjectsForPlot(string plotId);
    int GetObjectCountForPlot(string plotId);
    void DeleteAllObjects(string plotId);
    void InsertObject(PlotObjectRecord plotObject);
    void UpdateObject(PlotObjectRecord plotObject);
    void DeleteObject(string plotId, string objectId);

    void SetCollaborator(PlotCollaboratorRecord collaborator);
    void RemoveCollaborator(string plotId, string identity);
    void WriteAudit(PlotAuditRecord audit);
    void SaveBlueprint(PlotBlueprintRecord blueprint);
    PlotBlueprintRecord? FindBlueprint(string plotId, string blueprintId);
    void SaveRevision(PlotRevisionSnapshot snapshot);
    PlotRevisionSnapshot? FindRevision(string plotId, ulong revision);
}
