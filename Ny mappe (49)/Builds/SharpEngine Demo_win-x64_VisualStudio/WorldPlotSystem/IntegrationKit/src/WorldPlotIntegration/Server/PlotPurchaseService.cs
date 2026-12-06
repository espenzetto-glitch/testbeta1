using RiftWorld.WorldPlots.Domain;

namespace RiftWorld.WorldPlots.Server;

/// <summary>
/// Called from an existing SpacetimeDB reducer. Since SpacetimeDB reducers are
/// transactional, wallet debit and plot ownership commit or roll back together.
/// </summary>
public static class PlotPurchaseService
{
    public static PlotResult<PlotDefinition> Purchase(
        IPlotTransaction transaction,
        string buyerIdentity,
        string plotId,
        long utcTicks)
    {
        ArgumentNullException.ThrowIfNull(transaction);
        if (string.IsNullOrWhiteSpace(buyerIdentity) || string.IsNullOrWhiteSpace(plotId))
            return PlotResult<PlotDefinition>.Fail(PlotError.InvalidRequest, "Buyer and plot ID are required.");

        var plot = transaction.FindPlot(plotId);
        if (plot is null)
            return PlotResult<PlotDefinition>.Fail(PlotError.NotFound, "Plot does not exist.");
        if (!string.IsNullOrEmpty(plot.OwnerIdentity))
            return PlotResult<PlotDefinition>.Fail(PlotError.AlreadyOwned, "Plot already has an owner.");
        if (!plot.IsForSale)
            return PlotResult<PlotDefinition>.Fail(PlotError.NotForSale, "Plot is not for sale.");
        if (plot.IsLocked)
            return PlotResult<PlotDefinition>.Fail(PlotError.PlotLocked, "Plot is locked by an administrator.");
        if (plot.PriceGold < 0 || !plot.Bounds.IsValid)
            return PlotResult<PlotDefinition>.Fail(PlotError.Conflict, "Plot configuration is invalid.");

        // This must debit the existing currency table inside this same reducer.
        if (!transaction.TryDebitGold(buyerIdentity, plot.PriceGold))
            return PlotResult<PlotDefinition>.Fail(PlotError.InsufficientGold, "Not enough gold to purchase this plot.");

        var owned = plot with
        {
            OwnerIdentity = buyerIdentity,
            IsForSale = false,
            Revision = checked(plot.Revision + 1)
        };
        transaction.UpdatePlot(owned);
        transaction.WriteAudit(new PlotAuditRecord(
            plotId, buyerIdentity, "purchase", $"priceGold={plot.PriceGold}", utcTicks));

        return PlotResult<PlotDefinition>.Ok(owned, "Plot purchased.");
    }
}
