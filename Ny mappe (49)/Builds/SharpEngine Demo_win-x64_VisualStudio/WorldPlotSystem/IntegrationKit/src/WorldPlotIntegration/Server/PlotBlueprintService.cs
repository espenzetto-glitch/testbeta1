using RiftWorld.WorldPlots.Domain;

namespace RiftWorld.WorldPlots.Server;

public static class PlotBlueprintService
{
    public static PlotResult<PlotBlueprintRecord> Save(
        IPlotTransaction transaction, string actorIdentity, string plotId,
        string blueprintId, string name, long utcTicks)
    {
        var plot = transaction.FindPlot(plotId);
        if (plot is null)
            return PlotResult<PlotBlueprintRecord>.Fail(PlotError.NotFound, "Plot does not exist.");
        if (string.IsNullOrWhiteSpace(actorIdentity) || string.IsNullOrWhiteSpace(blueprintId) || string.IsNullOrWhiteSpace(name))
            return PlotResult<PlotBlueprintRecord>.Fail(PlotError.InvalidRequest, "Blueprint ID and name are required.");
        if (plot.OwnerIdentity != actorIdentity && !transaction.IsAdministrator(actorIdentity) &&
            (transaction.GetPermission(plotId, actorIdentity) & PlotPermission.Manage) == 0)
            return PlotResult<PlotBlueprintRecord>.Fail(PlotError.NotAuthorized, "Manage permission is required to save blueprints.");

        var objects = transaction.GetObjectsForPlot(plotId).ToArray();
        var blueprint = new PlotBlueprintRecord(plotId, blueprintId, name.Trim(), actorIdentity, objects, utcTicks);
        transaction.SaveBlueprint(blueprint);
        transaction.WriteAudit(new PlotAuditRecord(plotId, actorIdentity, "save_blueprint", blueprintId, utcTicks));
        return PlotResult<PlotBlueprintRecord>.Ok(blueprint, "Blueprint saved.");
    }

    public static PlotResult<PlotBlueprintRecord> Load(
        IPlotTransaction transaction, string actorIdentity, string plotId,
        string blueprintId, long utcTicks)
    {
        var plot = transaction.FindPlot(plotId);
        if (plot is null)
            return PlotResult<PlotBlueprintRecord>.Fail(PlotError.NotFound, "Plot does not exist.");
        if (plot.IsLocked)
            return PlotResult<PlotBlueprintRecord>.Fail(PlotError.PlotLocked, "Plot is locked.");
        if (plot.OwnerIdentity != actorIdentity && !transaction.IsAdministrator(actorIdentity) &&
            (transaction.GetPermission(plotId, actorIdentity) & PlotPermission.Manage) == 0)
            return PlotResult<PlotBlueprintRecord>.Fail(PlotError.NotAuthorized, "Manage permission is required to load blueprints.");

        var blueprint = transaction.FindBlueprint(plotId, blueprintId);
        if (blueprint is null)
            return PlotResult<PlotBlueprintRecord>.Fail(PlotError.NotFound, "Blueprint does not exist.");
        if (blueprint.Objects.Any(x => !plot.Bounds.Contains(x.Position.X, x.Position.Z)))
            return PlotResult<PlotBlueprintRecord>.Fail(PlotError.OutsidePlotBounds, "Blueprint contains objects outside the current parcel bounds.");

        // The caller's SpacetimeDB reducer transaction makes replacement atomic.
        transaction.DeleteAllObjects(plotId);
        foreach (var item in blueprint.Objects)
            transaction.InsertObject(item with
            {
                ChunkX = plot.Bounds.ChunkX,
                ChunkZ = plot.Bounds.ChunkZ,
                Revision = checked(item.Revision + 1)
            });
        transaction.WriteAudit(new PlotAuditRecord(plotId, actorIdentity, "load_blueprint", blueprintId, utcTicks));
        return PlotResult<PlotBlueprintRecord>.Ok(blueprint, "Blueprint loaded.");
    }
}
