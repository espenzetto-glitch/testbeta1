namespace RiftWorld.WorldPlots;

/// <summary>Persistence (SpacetimeDB). Every write returns the WorldPlotResult union.</summary>
public interface IWorldPlotStore
{
    ValueTask<PlotSnapshot?> GetPlotAsync(string plotId, CancellationToken ct = default);
    ValueTask<IReadOnlyList<PlotObjectData>> GetPlotObjectsAsync(string plotId, CancellationToken ct = default);
    ValueTask<bool> CanCollaborateBuildAsync(string plotId, string identity, CancellationToken ct = default);

    ValueTask<WorldPlotResult> PurchaseAsync(string plotId, PlotActor actor, CancellationToken ct = default);
    /// <summary>expectedRevision is the revision the object has now (0 for a new object); the server rejects the write if it moved.</summary>
    ValueTask<WorldPlotResult> UpsertObjectAsync(PlotObjectData item, long expectedRevision, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotResult> DeleteObjectAsync(string plotId, string objectId, long expectedRevision, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotResult> InviteAsync(string plotId, string collaborator, bool canBuild, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotResult> RemoveCollaboratorAsync(string plotId, string collaborator, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotResult> SaveBlueprintAsync(string plotId, string name, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotResult> LoadBlueprintAsync(string plotId, string blueprintId, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotResult> SetForSaleAsync(string plotId, bool value, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotResult> SetLockedAsync(string plotId, bool value, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotResult> SetPriceAsync(string plotId, long price, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotResult> SetBoundsAsync(string plotId, PlotBounds bounds, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotResult> RollbackAsync(string plotId, long targetRevision, PlotActor actor, CancellationToken ct = default);

    /// <summary>
    /// Sale, lock and price in one call. The default applies the three setters in order;
    /// override it to call the atomic AdminSetPlot reducer instead.
    /// </summary>
    async ValueTask<WorldPlotResult> AdminConfigureAsync(string plotId, bool forSale, bool locked, long price, PlotActor actor, CancellationToken ct = default)
    {
        var step = await SetForSaleAsync(plotId, forSale, actor, ct);
        if (step is not PlotAccepted) return step;
        step = await SetLockedAsync(plotId, locked, actor, ct);
        if (step is not PlotAccepted) return step;
        return await SetPriceAsync(plotId, price, actor, ct);
    }

    /// <summary>Creates a parcel. Stores that have no create reducer simply do not override this.</summary>
    ValueTask<WorldPlotResult> CreateParcelAsync(CreatePlotParcel command, PlotActor actor, CancellationToken ct = default) =>
        ValueTask.FromResult(PlotOutcome.Reject(PlotFailure.NotSupported, "This store cannot create parcels."));
}

/// <summary>The running game world (SharpEngine / WorldStreamer). Implement this directly on the engine side.</summary>
public interface IWorldPlotWorld
{
    ValueTask SpawnOrUpdateAsync(PlotObjectData item, CancellationToken ct = default);
    ValueTask RemoveAsync(string objectId, CancellationToken ct = default);
    ValueTask<IReadOnlyList<PlotObjectData>> CapturePlotAsync(string plotId, CancellationToken ct = default);
    ValueTask ApplyBlueprintAsync(string plotId, string blueprintId, CancellationToken ct = default);
    ValueTask RefreshChunkAsync(string sceneId, int chunkX, int chunkZ, CancellationToken ct = default);

    /// <summary>Loads the scene that belongs to a plot. Optional: the default does nothing.</summary>
    ValueTask OpenSceneAsync(string plotId, string sceneId, CancellationToken ct = default) => ValueTask.CompletedTask;
}

public interface IWorldPlotAdminAudit
{
    ValueTask WriteAsync(PlotActor actor, WorldPlotCommand command, WorldPlotResult result, CancellationToken ct = default);
}

public interface IWorldPlotTownEconomyStore
{
    ValueTask<WorldPlotResult> AwardExperienceAsync(string plotId, uint amount, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotResult> DamageBuildingAsync(string plotId, uint damage, string source, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotResult> PlaceBidAsync(string listingId, ulong amount, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotResult> SeedNpcBuyersAsync(PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotResult> RunNpcAuctionAsync(string listingId, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotResult> SettleAuctionAsync(string listingId, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotResult> ProcessAuctionTickAsync(PlotActor actor, CancellationToken ct = default);
}

/// <summary>Gate monitor, gate rules and dungeon requests. Reads come from the local cache.</summary>
public interface IWorldPlotGateStore
{
    GateMonitorSnapshot? GetGateMonitor(string plotId);
    DungeonConfigData? GetDungeon(string plotId);
    IReadOnlyList<DungeonRequestData> GetDungeonRequests(string plotId);

    ValueTask<WorldPlotResult> ConfigureMonitorAsync(string plotId, bool enabled, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotResult> UpsertRuleAsync(UpsertGateRule rule, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotResult> DeleteRuleAsync(string plotId, string ruleId, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotResult> RequestEntryAsync(string plotId, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotResult> ConfigureDungeonAsync(ConfigureDungeon config, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotResult> RequestDungeonInstanceAsync(string plotId, string requestId, PlotActor actor, CancellationToken ct = default);
}
