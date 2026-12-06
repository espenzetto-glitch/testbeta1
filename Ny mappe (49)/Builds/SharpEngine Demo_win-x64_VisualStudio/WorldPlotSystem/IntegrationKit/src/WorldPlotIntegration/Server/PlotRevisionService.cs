using RiftWorld.WorldPlots.Domain;

namespace RiftWorld.WorldPlots.Server;

public static class PlotRevisionService
{
    public static PlotResult<PlotRevisionSnapshot> Capture(
        IPlotTransaction transaction, string actorIdentity, string plotId, long utcTicks)
    {
        var plot = transaction.FindPlot(plotId);
        if (plot is null)
            return PlotResult<PlotRevisionSnapshot>.Fail(PlotError.NotFound, "Plot does not exist.");
        if (plot.OwnerIdentity != actorIdentity && !transaction.IsAdministrator(actorIdentity) &&
            (transaction.GetPermission(plotId, actorIdentity) & PlotPermission.Manage) == 0)
            return PlotResult<PlotRevisionSnapshot>.Fail(PlotError.NotAuthorized, "Manage permission is required.");
        var snapshot = new PlotRevisionSnapshot(plotId, plot.Revision, plot,
            transaction.GetObjectsForPlot(plotId).ToArray(), utcTicks);
        transaction.SaveRevision(snapshot);
        transaction.WriteAudit(new PlotAuditRecord(plotId, actorIdentity, "capture_revision", plot.Revision.ToString(), utcTicks));
        return PlotResult<PlotRevisionSnapshot>.Ok(snapshot);
    }

    public static PlotResult<PlotRevisionSnapshot> Rollback(
        IPlotTransaction transaction, string actorIdentity, string plotId, ulong targetRevision, long utcTicks)
    {
        if (!transaction.IsAdministrator(actorIdentity))
            return PlotResult<PlotRevisionSnapshot>.Fail(PlotError.AdministratorRequired, "Administrator permission is required to roll back a plot.");
        var current = transaction.FindPlot(plotId);
        if (current is null)
            return PlotResult<PlotRevisionSnapshot>.Fail(PlotError.NotFound, "Plot does not exist.");
        var snapshot = transaction.FindRevision(plotId, targetRevision);
        if (snapshot is null)
            return PlotResult<PlotRevisionSnapshot>.Fail(PlotError.NotFound, "Requested plot revision does not exist.");
        if (snapshot.Objects.Any(x => !snapshot.Definition.Bounds.Contains(x.Position.X, x.Position.Z)))
            return PlotResult<PlotRevisionSnapshot>.Fail(PlotError.Conflict, "Stored revision contains invalid object bounds.");

        transaction.UpdatePlot(snapshot.Definition with { Revision = checked(current.Revision + 1) });
        transaction.DeleteAllObjects(plotId);
        foreach (var item in snapshot.Objects)
            transaction.InsertObject(item with { Revision = checked(item.Revision + 1) });
        transaction.WriteAudit(new PlotAuditRecord(plotId, actorIdentity, "rollback_revision", targetRevision.ToString(), utcTicks));
        return PlotResult<PlotRevisionSnapshot>.Ok(snapshot, "Plot revision restored.");
    }
}
