namespace RiftWorld.WorldPlots;

/// <summary>Buying, creating and administrating parcels: sale, lock, price and bounds.</summary>
public sealed class OwnershipModule(PlotModuleContext ctx) : PlotModule(ctx)
{
    public override string Name => "Ownership";

    public ValueTask<WorldPlotResult> BuyAsync(BuyPlot c, PlotActor a, CancellationToken ct) =>
        Ctx.Store.PurchaseAsync(c.PlotId, a, ct);

    public async ValueTask<WorldPlotResult> CreateParcelAsync(CreatePlotParcel c, PlotActor a, CancellationToken ct)
    {
        if (!a.IsAdmin) return PlotOutcome.Reject(PlotFailure.AdminRequired, "Administrator permission required.");
        if (string.IsNullOrWhiteSpace(c.PlotId) || string.IsNullOrWhiteSpace(c.SceneName) || !c.Bounds.IsValid || c.MaxObjects == 0 || c.Price > long.MaxValue)
            return PlotOutcome.Reject(PlotFailure.InvalidRequest, "Invalid plot configuration.");
        return await Ctx.Store.CreateParcelAsync(c, a, ct);
    }

    public async ValueTask<WorldPlotResult> ConfigureAsync(AdminConfigurePlot c, PlotActor a, CancellationToken ct)
    {
        if (!a.IsAdmin) return PlotOutcome.Reject(PlotFailure.AdminRequired, "Administrator permission required.");
        if (c.Price > long.MaxValue) return PlotOutcome.Reject(PlotFailure.InvalidRequest, "Price is too large.");
        return await Ctx.Store.AdminConfigureAsync(c.PlotId, c.IsForSale, c.IsLocked, (long)c.Price, a, ct);
    }

    public ValueTask<WorldPlotResult> SetForSaleAsync(SetPlotForSale c, PlotActor a, CancellationToken ct) =>
        Ctx.Access.WithAsync(c.PlotId, PlotNeed.Owner, a, ct, _ => Ctx.Store.SetForSaleAsync(c.PlotId, c.IsForSale, a, ct));

    public ValueTask<WorldPlotResult> SetLockedAsync(SetPlotLocked c, PlotActor a, CancellationToken ct) =>
        Ctx.Access.WithAsync(c.PlotId, PlotNeed.Owner, a, ct, _ => Ctx.Store.SetLockedAsync(c.PlotId, c.IsLocked, a, ct));

    public ValueTask<WorldPlotResult> SetPriceAsync(SetPlotPrice c, PlotActor a, CancellationToken ct) =>
        !a.IsAdmin ? Reject(PlotFailure.AdminRequired, "Only admins may set plot prices.")
        : c.Price < 0 ? Reject(PlotFailure.InvalidRequest, "Price cannot be negative.")
        : Ctx.Store.SetPriceAsync(c.PlotId, c.Price, a, ct);

    public ValueTask<WorldPlotResult> SetBoundsAsync(SetPlotBounds c, PlotActor a, CancellationToken ct) =>
        !a.IsAdmin ? Reject(PlotFailure.AdminRequired, "Only admins may set parcel bounds.")
        : !c.Bounds.IsValid ? Reject(PlotFailure.InvalidRequest, "Parcel bounds are invalid.")
        : Ctx.Store.SetBoundsAsync(c.PlotId, c.Bounds, a, ct);
}
