using RiftWorld.WorldPlots.Domain;

namespace RiftWorld.WorldPlots.Server;

public static class PlotListingService
{
    public static PlotResult<PlotDefinition> SetForSale(
        IPlotTransaction transaction, string actorIdentity, string plotId, bool forSale, long utcTicks)
    {
        if (string.IsNullOrWhiteSpace(actorIdentity) || string.IsNullOrWhiteSpace(plotId))
            return PlotResult<PlotDefinition>.Fail(PlotError.InvalidRequest, "Actor identity and plot ID are required.");
        var plot = transaction.FindPlot(plotId);
        if (plot is null)
            return PlotResult<PlotDefinition>.Fail(PlotError.NotFound, "Plot does not exist.");
        if (plot.OwnerIdentity != actorIdentity && !transaction.IsAdministrator(actorIdentity))
            return PlotResult<PlotDefinition>.Fail(PlotError.NotAuthorized, "Only the owner or an administrator can change the sale listing.");
        if (plot.IsLocked && !transaction.IsAdministrator(actorIdentity))
            return PlotResult<PlotDefinition>.Fail(PlotError.PlotLocked, "An administrator has locked this plot.");
        if (forSale && string.IsNullOrEmpty(plot.OwnerIdentity) && !transaction.IsAdministrator(actorIdentity))
            return PlotResult<PlotDefinition>.Fail(PlotError.InvalidRequest, "Only an administrator can list an unowned plot for sale.");
        var updated = plot with { IsForSale = forSale, Revision = checked(plot.Revision + 1) };
        transaction.UpdatePlot(updated);
        transaction.WriteAudit(new PlotAuditRecord(plotId, actorIdentity, "set_for_sale", forSale.ToString(), utcTicks));
        return PlotResult<PlotDefinition>.Ok(updated);
    }
}
