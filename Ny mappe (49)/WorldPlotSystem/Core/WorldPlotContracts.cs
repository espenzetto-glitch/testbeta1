namespace RiftWorld.WorldPlots;

public interface IWorldPlotStore
{
    ValueTask<PlotSnapshot?> GetPlotAsync(string plotId, CancellationToken ct = default);
    ValueTask<IReadOnlyList<PlotObjectData>> GetPlotObjectsAsync(string plotId, CancellationToken ct = default);
    ValueTask<bool> IsCollaboratorAsync(string plotId, string identity, CancellationToken ct = default);
    ValueTask<bool> CanCollaborateBuildAsync(string plotId, string identity, CancellationToken ct = default);
    ValueTask<WorldPlotExecution> PurchaseAsync(string plotId, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotExecution> UpsertObjectAsync(PlotObjectData item, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotExecution> DeleteObjectAsync(string plotId, string objectId, long expectedRevision, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotExecution> InviteAsync(string plotId, string collaborator, bool canBuild, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotExecution> RemoveCollaboratorAsync(string plotId, string collaborator, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotExecution> SaveBlueprintAsync(string plotId, string name, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotExecution> LoadBlueprintAsync(string plotId, string blueprintId, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotExecution> SetForSaleAsync(string plotId, bool value, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotExecution> SetLockedAsync(string plotId, bool value, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotExecution> SetPriceAsync(string plotId, long price, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotExecution> SetBoundsAsync(string plotId, PlotBounds bounds, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotExecution> RollbackAsync(string plotId, long targetRevision, PlotActor actor, CancellationToken ct = default);
}

public interface IWorldPlotWorld
{
    ValueTask SpawnOrUpdateAsync(PlotObjectData item, CancellationToken ct = default);
    ValueTask RemoveAsync(string objectId, CancellationToken ct = default);
    ValueTask<IReadOnlyList<PlotObjectData>> CapturePlotAsync(string plotId, CancellationToken ct = default);
    ValueTask ApplyBlueprintAsync(string plotId, string blueprintId, CancellationToken ct = default);
    ValueTask RefreshChunkAsync(string sceneId, int chunkX, int chunkZ, CancellationToken ct = default);
}

public interface IWorldPlotAdminAudit
{
    ValueTask WriteAsync(PlotActor actor, WorldPlotCommand command, WorldPlotExecution result, CancellationToken ct = default);
}

// RIFTWORLD_TOWN_ECONOMY_STORE_CONTRACT_V1
public interface IWorldPlotTownEconomyStore
{
    ValueTask<WorldPlotExecution> AwardExperienceAsync(string plotId, uint amount, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotExecution> DamageBuildingAsync(string plotId, uint damage, string source, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotExecution> PlaceBidAsync(string listingId, ulong amount, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotExecution> SeedNpcBuyersAsync(PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotExecution> RunNpcAuctionAsync(string listingId, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotExecution> SettleAuctionAsync(string listingId, PlotActor actor, CancellationToken ct = default);
    ValueTask<WorldPlotExecution> ProcessAuctionTickAsync(PlotActor actor, CancellationToken ct = default);
}
