namespace RiftWorld.WorldPlots;

/// <summary>Town experience, building damage and auctions. Admin-only except placing a bid.</summary>
public sealed class TownEconomyModule(PlotModuleContext ctx) : PlotModule(ctx)
{
    public override string Name => "TownEconomy";

    private ValueTask<WorldPlotResult> RunAsync(PlotActor a, bool adminOnly, Func<IWorldPlotTownEconomyStore, ValueTask<WorldPlotResult>> action) =>
        adminOnly && !a.IsAdmin ? Reject(PlotFailure.AdminRequired, "Administrator permission required.")
        : Ctx.Town is null ? Reject(PlotFailure.Unavailable, "No town-economy store is registered.")
        : action(Ctx.Town);

    public ValueTask<WorldPlotResult> AwardExperienceAsync(AwardTownExperience c, PlotActor a, CancellationToken ct) =>
        RunAsync(a, true, s => s.AwardExperienceAsync(c.PlotId, c.Amount, a, ct));

    public ValueTask<WorldPlotResult> DamageBuildingAsync(DamageTownBuilding c, PlotActor a, CancellationToken ct) =>
        RunAsync(a, true, s => s.DamageBuildingAsync(c.PlotId, c.Damage, c.Source, a, ct));

    public ValueTask<WorldPlotResult> PlaceBidAsync(PlaceTownAuctionBid c, PlotActor a, CancellationToken ct) =>
        RunAsync(a, false, s => s.PlaceBidAsync(c.ListingId, c.Amount, a, ct));

    public ValueTask<WorldPlotResult> SeedNpcBuyersAsync(PlotActor a, CancellationToken ct) =>
        RunAsync(a, true, s => s.SeedNpcBuyersAsync(a, ct));

    public ValueTask<WorldPlotResult> RunNpcAuctionAsync(RunTownNpcAuction c, PlotActor a, CancellationToken ct) =>
        RunAsync(a, true, s => s.RunNpcAuctionAsync(c.ListingId, a, ct));

    public ValueTask<WorldPlotResult> SettleAuctionAsync(SettleTownAuction c, PlotActor a, CancellationToken ct) =>
        RunAsync(a, true, s => s.SettleAuctionAsync(c.ListingId, a, ct));

    public ValueTask<WorldPlotResult> ProcessTickAsync(PlotActor a, CancellationToken ct) =>
        RunAsync(a, true, s => s.ProcessAuctionTickAsync(a, ct));
}
