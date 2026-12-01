using RiftWorld.WorldPlots.Domain;

namespace RiftWorld.WorldPlots.Server;

public static class PlotAdminService
{
    public static PlotResult<PlotDefinition> SetLocked(
        IPlotTransaction transaction, string actorIdentity, string plotId, bool isLocked, long utcTicks)
    {
        if (!transaction.IsAdministrator(actorIdentity))
            return PlotResult<PlotDefinition>.Fail(PlotError.AdministratorRequired, "Administrator permission is required.");
        var plot = transaction.FindPlot(plotId);
        if (plot is null)
            return PlotResult<PlotDefinition>.Fail(PlotError.NotFound, "Plot does not exist.");
        var updated = plot with { IsLocked = isLocked, Revision = checked(plot.Revision + 1) };
        transaction.UpdatePlot(updated);
        transaction.WriteAudit(new PlotAuditRecord(plotId, actorIdentity, "set_locked", isLocked.ToString(), utcTicks));
        return PlotResult<PlotDefinition>.Ok(updated);
    }

    public static PlotResult<PlotDefinition> SetPrice(
        IPlotTransaction transaction, string actorIdentity, string plotId, long priceGold, long utcTicks)
    {
        if (!transaction.IsAdministrator(actorIdentity))
            return PlotResult<PlotDefinition>.Fail(PlotError.AdministratorRequired, "Administrator permission is required.");
        if (priceGold < 0)
            return PlotResult<PlotDefinition>.Fail(PlotError.InvalidRequest, "Price cannot be negative.");
        var plot = transaction.FindPlot(plotId);
        if (plot is null)
            return PlotResult<PlotDefinition>.Fail(PlotError.NotFound, "Plot does not exist.");
        var updated = plot with { PriceGold = priceGold, Revision = checked(plot.Revision + 1) };
        transaction.UpdatePlot(updated);
        transaction.WriteAudit(new PlotAuditRecord(plotId, actorIdentity, "set_price", priceGold.ToString(), utcTicks));
        return PlotResult<PlotDefinition>.Ok(updated);
    }

    public static PlotResult<PlotDefinition> SetBounds(
        IPlotTransaction transaction, string actorIdentity, string plotId, PlotBounds bounds, long utcTicks)
    {
        if (!transaction.IsAdministrator(actorIdentity))
            return PlotResult<PlotDefinition>.Fail(PlotError.AdministratorRequired, "Administrator permission is required.");
        if (bounds is null || !bounds.IsValid)
            return PlotResult<PlotDefinition>.Fail(PlotError.InvalidRequest, "Bounds are invalid.");
        var plot = transaction.FindPlot(plotId);
        if (plot is null)
            return PlotResult<PlotDefinition>.Fail(PlotError.NotFound, "Plot does not exist.");
        if (transaction.GetObjectsForPlot(plotId).Any(item => !bounds.Contains(item.Position.X, item.Position.Z)))
            return PlotResult<PlotDefinition>.Fail(PlotError.OutsidePlotBounds, "New bounds would exclude one or more placed objects.");
        var updated = plot with { Bounds = bounds, Revision = checked(plot.Revision + 1) };
        transaction.UpdatePlot(updated);
        transaction.WriteAudit(new PlotAuditRecord(plotId, actorIdentity, "set_bounds", $"{bounds.MinX},{bounds.MinZ},{bounds.MaxX},{bounds.MaxZ}", utcTicks));
        return PlotResult<PlotDefinition>.Ok(updated);
    }
}
