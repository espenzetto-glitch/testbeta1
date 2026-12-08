namespace RiftWorld.WorldPlots;

/// <summary>
/// IWorldPlotStore and IWorldPlotTownEconomyStore on top of SpacetimeDB.
/// Reads come from the local table cache; writes call a reducer and wait for the server's answer,
/// which is turned into the WorldPlotResult union (server error text becomes a PlotFailure).
/// Not supported by the current server module (answered with NotSupported): bounds changes,
/// blueprints and rollback. Add reducers for them in the module, then fill in the three methods.
/// </summary>
public sealed class SpacetimePlotStore(IPlotReducerPort reducers, IPlotCacheReader cache)
    : IWorldPlotStore, IWorldPlotTownEconomyStore, IWorldPlotGateStore
{
    // ---- Reads (local cache) -----------------------------------------------------------------

    public ValueTask<PlotSnapshot?> GetPlotAsync(string plotId, CancellationToken ct = default)
    {
        var plot = cache.GetPlot(plotId);
        return ValueTask.FromResult(plot is null ? null : plot with { ObjectCount = cache.GetObjects(plotId).Count });
    }

    public ValueTask<IReadOnlyList<PlotObjectData>> GetPlotObjectsAsync(string plotId, CancellationToken ct = default) =>
        ValueTask.FromResult(cache.GetObjects(plotId));

    public ValueTask<bool> CanCollaborateBuildAsync(string plotId, string identity, CancellationToken ct = default) =>
        ValueTask.FromResult(cache.CanCollaborateBuild(plotId, identity));

    // ---- Plot writes -------------------------------------------------------------------------

    public async ValueTask<WorldPlotResult> PurchaseAsync(string plotId, PlotActor actor, CancellationToken ct = default) =>
        Map(await reducers.PurchaseAsync(plotId, ct), "Plot purchased.");

    public async ValueTask<WorldPlotResult> UpsertObjectAsync(PlotObjectData item, long expectedRevision, PlotActor actor, CancellationToken ct = default)
    {
        if (expectedRevision < 0) return PlotOutcome.Reject(PlotFailure.InvalidRequest, "Revision cannot be negative.");
        var call = await reducers.UpsertObjectAsync(item, (ulong)expectedRevision, ct);
        return Map(call, "Object saved.", () => cache.GetPlot(item.PlotId)?.Revision ?? 0);
    }

    public async ValueTask<WorldPlotResult> DeleteObjectAsync(string plotId, string objectId, long expectedRevision, PlotActor actor, CancellationToken ct = default)
    {
        if (expectedRevision < 0) return PlotOutcome.Reject(PlotFailure.InvalidRequest, "Revision cannot be negative.");
        var call = await reducers.DeleteObjectAsync(plotId, objectId, (ulong)expectedRevision, ct);
        return Map(call, "Object deleted.", () => cache.GetPlot(plotId)?.Revision ?? 0);
    }

    public async ValueTask<WorldPlotResult> InviteAsync(string plotId, string collaborator, bool canBuild, PlotActor actor, CancellationToken ct = default) =>
        Map(await reducers.InviteAsync(plotId, collaborator.ToLowerInvariant(), canBuild, ct), "Collaborator invited.");

    public async ValueTask<WorldPlotResult> RemoveCollaboratorAsync(string plotId, string collaborator, PlotActor actor, CancellationToken ct = default) =>
        Map(await reducers.RemoveCollaboratorAsync(plotId, collaborator.ToLowerInvariant(), ct), "Collaborator removed.");

    public async ValueTask<WorldPlotResult> CreateParcelAsync(CreatePlotParcel command, PlotActor actor, CancellationToken ct = default) =>
        Map(await reducers.CreatePlotAsync(command.PlotId, command.SceneName, command.Bounds, command.Price, command.MaxObjects, ct), "Parcel created.");

    // ---- Sale, lock and price: the module has SetWorldPlotSale (sale + price) and AdminSetWorldPlot (all three) ----

    public ValueTask<WorldPlotResult> SetForSaleAsync(string plotId, bool value, PlotActor actor, CancellationToken ct = default) =>
        WithParcelAsync(plotId, async p => Map(await reducers.SetSaleAsync(plotId, value, ToPrice(p.Price), ct), "Sale flag updated."));

    public ValueTask<WorldPlotResult> SetPriceAsync(string plotId, long price, PlotActor actor, CancellationToken ct = default) =>
        price < 0
            ? ValueTask.FromResult(PlotOutcome.Reject(PlotFailure.InvalidRequest, "Price cannot be negative."))
            : WithParcelAsync(plotId, async p => Map(await reducers.SetSaleAsync(plotId, p.IsForSale, (ulong)price, ct), "Price updated."));

    public ValueTask<WorldPlotResult> SetLockedAsync(string plotId, bool value, PlotActor actor, CancellationToken ct = default) =>
        WithParcelAsync(plotId, async p => Map(await reducers.AdminSetPlotAsync(plotId, p.IsForSale, value, ToPrice(p.Price), ct), "Lock flag updated."));

    /// <summary>One atomic reducer call instead of three (overrides the default in IWorldPlotStore).</summary>
    public async ValueTask<WorldPlotResult> AdminConfigureAsync(string plotId, bool forSale, bool locked, long price, PlotActor actor, CancellationToken ct = default) =>
        price < 0
            ? PlotOutcome.Reject(PlotFailure.InvalidRequest, "Price cannot be negative.")
            : Map(await reducers.AdminSetPlotAsync(plotId, forSale, locked, (ulong)price, ct), "Plot updated.");

    // ---- Not in the server module yet --------------------------------------------------------

    public ValueTask<WorldPlotResult> SetBoundsAsync(string plotId, PlotBounds bounds, PlotActor actor, CancellationToken ct = default) => NotSupported("Changing parcel bounds");
    public ValueTask<WorldPlotResult> SaveBlueprintAsync(string plotId, string name, PlotActor actor, CancellationToken ct = default) => NotSupported("Saving blueprints");
    public ValueTask<WorldPlotResult> LoadBlueprintAsync(string plotId, string blueprintId, PlotActor actor, CancellationToken ct = default) => NotSupported("Loading blueprints");
    public ValueTask<WorldPlotResult> RollbackAsync(string plotId, long targetRevision, PlotActor actor, CancellationToken ct = default) => NotSupported("Rolling back a revision");

    // ---- Town economy ------------------------------------------------------------------------

    public async ValueTask<WorldPlotResult> AwardExperienceAsync(string plotId, uint amount, PlotActor actor, CancellationToken ct = default) =>
        Map(await reducers.AwardTownExperienceAsync(plotId, amount, ct), "Experience awarded.");

    public async ValueTask<WorldPlotResult> DamageBuildingAsync(string plotId, uint damage, string source, PlotActor actor, CancellationToken ct = default) =>
        Map(await reducers.DamageTownBuildingAsync(plotId, damage, source, ct), "Building damaged.");

    public async ValueTask<WorldPlotResult> PlaceBidAsync(string listingId, ulong amount, PlotActor actor, CancellationToken ct = default) =>
        Map(await reducers.PlaceTownBidAsync(listingId, amount, ct), "Bid placed.");

    public async ValueTask<WorldPlotResult> SeedNpcBuyersAsync(PlotActor actor, CancellationToken ct = default) =>
        Map(await reducers.SeedNpcBuyersAsync(ct), "NPC buyers seeded.");

    public async ValueTask<WorldPlotResult> RunNpcAuctionAsync(string listingId, PlotActor actor, CancellationToken ct = default) =>
        Map(await reducers.RunNpcAuctionAsync(listingId, ct), "NPC auction run.");

    public async ValueTask<WorldPlotResult> SettleAuctionAsync(string listingId, PlotActor actor, CancellationToken ct = default) =>
        Map(await reducers.SettleAuctionAsync(listingId, ct), "Auction settled.");

    public async ValueTask<WorldPlotResult> ProcessAuctionTickAsync(PlotActor actor, CancellationToken ct = default) =>
        Map(await reducers.ProcessAuctionTickAsync(ct), "Auction tick processed.");

    // ---- Gate monitor and dungeons -----------------------------------------------------------

    public GateMonitorSnapshot? GetGateMonitor(string plotId) => cache.GetGateMonitor(plotId);
    public DungeonConfigData? GetDungeon(string plotId) => cache.GetDungeon(plotId);
    public IReadOnlyList<DungeonRequestData> GetDungeonRequests(string plotId) => cache.GetDungeonRequests(plotId);

    public async ValueTask<WorldPlotResult> ConfigureMonitorAsync(string plotId, bool enabled, PlotActor actor, CancellationToken ct = default) =>
        Map(await reducers.ConfigureGateMonitorAsync(plotId, enabled, ct), enabled ? "Gate monitor enabled." : "Gate monitor disabled.");

    public async ValueTask<WorldPlotResult> UpsertRuleAsync(UpsertGateRule r, PlotActor actor, CancellationToken ct = default) =>
        Map(await reducers.UpsertGateRuleAsync(r.PlotId, r.RuleId, r.SubjectType, r.MatchValue, r.Effect, r.Message, r.Enabled, ct), "Gate rule saved.");

    public async ValueTask<WorldPlotResult> DeleteRuleAsync(string plotId, string ruleId, PlotActor actor, CancellationToken ct = default) =>
        Map(await reducers.DeleteGateRuleAsync(plotId, ruleId, ct), "Gate rule deleted.");

    public async ValueTask<WorldPlotResult> RequestEntryAsync(string plotId, PlotActor actor, CancellationToken ct = default) =>
        Map(await reducers.RequestGateEntryAsync(plotId, ct), "Gate entry requested.");

    public async ValueTask<WorldPlotResult> ConfigureDungeonAsync(ConfigureDungeon c, PlotActor actor, CancellationToken ct = default) =>
        Map(await reducers.ConfigureDungeonAsync(c.PlotId, c.Enabled, c.DungeonType, c.Difficulty, c.MaxPartySize, ct), "Dungeon settings saved.");

    public async ValueTask<WorldPlotResult> RequestDungeonInstanceAsync(string plotId, string requestId, PlotActor actor, CancellationToken ct = default) =>
        Map(await reducers.RequestDungeonInstanceAsync(plotId, requestId, ct), "Dungeon instance requested.");

    /// <summary>The plot monitor view: plot, gate monitor with rules, dungeon settings and recent dungeon requests. Null if the plot is unknown.</summary>
    public PlotMonitorView? GetMonitorView(string plotId)
    {
        var plot = cache.GetPlot(plotId);
        return plot is null ? null : new PlotMonitorView(plot, cache.GetGateMonitor(plotId), cache.GetDungeon(plotId), cache.GetDungeonRequests(plotId));
    }

    // ---- Helpers -----------------------------------------------------------------------------

    private async ValueTask<WorldPlotResult> WithParcelAsync(string plotId, Func<PlotSnapshot, ValueTask<WorldPlotResult>> action)
    {
        var plot = cache.GetPlot(plotId);
        return plot is null ? PlotOutcome.Reject(PlotFailure.NotFound, "Plot does not exist.") : await action(plot);
    }

    private static ulong ToPrice(long price) => price < 0 ? 0UL : (ulong)price;

    private static ValueTask<WorldPlotResult> NotSupported(string what) =>
        ValueTask.FromResult(PlotOutcome.Reject(PlotFailure.NotSupported, $"{what} is not implemented in the SpacetimeDB module yet."));

    private static WorldPlotResult Map(ReducerCall call, string okMessage, Func<long>? revision = null) =>
        call.Committed ? PlotOutcome.Ok(okMessage, revision?.Invoke() ?? 0) : FromServerError(call.Error);

    /// <summary>Turns the server's error text into a typed rejection. Unknown text becomes a rejection too, never a crash.</summary>
    public static WorldPlotResult FromServerError(string error)
    {
        var e = error ?? "";
        PlotFailure Reason() =>
            Has(e, "unavailable") || Has(e, "timed out") || Has(e, "not connected") ? PlotFailure.Unavailable
            : Has(e, "revision conflict") ? PlotFailure.Conflict
            : Has(e, "administrator permission") || Has(e, "only admin") ? PlotFailure.AdminRequired
            : Has(e, "permission denied") || Has(e, "only owner") || Has(e, "forbidden") ? PlotFailure.Forbidden
            : Has(e, "outside plot bounds") ? PlotFailure.OutsideBounds
            : Has(e, "object limit") ? PlotFailure.ObjectLimit
            : Has(e, "object not found") ? PlotFailure.ObjectNotFound
            : Has(e, "plot not found") || Has(e, "listing not found") ? PlotFailure.NotFound
            : Has(e, "already exists") || Has(e, "already owned") ? PlotFailure.AlreadyOwned
            : Has(e, "not available for purchase") || Has(e, "not for sale") ? PlotFailure.NotForSale
            : Has(e, "locked") ? PlotFailure.Locked
            : Has(e, "invalid") || Has(e, "required") || Has(e, "cannot be negative") ? PlotFailure.InvalidRequest
            : PlotFailure.InvalidRequest;
        return PlotOutcome.Reject(Reason(), string.IsNullOrWhiteSpace(e) ? "The server refused the request." : e);
    }

    private static bool Has(string text, string part) => text.Contains(part, StringComparison.OrdinalIgnoreCase);
}
