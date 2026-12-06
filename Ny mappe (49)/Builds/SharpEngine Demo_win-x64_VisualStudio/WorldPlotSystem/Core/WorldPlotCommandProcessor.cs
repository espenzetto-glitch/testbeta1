namespace RiftWorld.WorldPlots;

public sealed class WorldPlotCommandProcessor(
    IWorldPlotStore store,
    IWorldPlotWorld world,
    IWorldPlotAdminAudit audit,
    int maxJsonBytes = 16_384, IWorldPlotTownEconomyStore? townEconomy = null /* RIFTWORLD_TOWN_ECONOMY_PROCESSOR_CTOR_V1 */)
{
    public async ValueTask<WorldPlotExecution> ExecuteAsync(WorldPlotCommand command, PlotActor actor, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(actor);
        WorldPlotExecution result;
        try
        {
            result = await (command switch
            {
                BuyPlot c => BuyAsync(c, actor, ct),
                PlacePlotObject c => PlaceAsync(c, actor, ct),
                MovePlotObject c => MoveAsync(c, actor, ct),
                DeletePlotObject c => DeleteAsync(c, actor, ct),
                InvitePlotCollaborator c => InviteAsync(c, actor, ct),
                RemovePlotCollaborator c => RemoveCollaboratorAsync(c, actor, ct),
                SavePlotBlueprint c => SaveBlueprintAsync(c, actor, ct),
                LoadPlotBlueprint c => LoadBlueprintAsync(c, actor, ct),
                SetPlotForSale c => store.SetForSaleAsync(c.PlotId, c.IsForSale, actor, ct),
                SetPlotLocked c => store.SetLockedAsync(c.PlotId, c.IsLocked, actor, ct),
                SetPlotPrice c => SetPriceAsync(c, actor, ct),
                SetPlotBounds c => SetBoundsAsync(c, actor, ct),
                RefreshPlotChunk c => RefreshChunkAsync(c, ct),
                RollbackPlotRevision c => store.RollbackAsync(c.PlotId, c.TargetRevision, actor, ct),
                // RIFTWORLD_TOWN_ECONOMY_PROCESSOR_SWITCH_V1
                AwardTownExperience c => TownAdminAsync(actor, s => s.AwardExperienceAsync(c.PlotId, c.Amount, actor, ct)),
                DamageTownBuilding c => TownAdminAsync(actor, s => s.DamageBuildingAsync(c.PlotId, c.Damage, c.Source, actor, ct)),
                PlaceTownAuctionBid c => TownPlayerAsync(s => s.PlaceBidAsync(c.ListingId, c.Amount, actor, ct)),
                SeedTownNpcBuyers => TownAdminAsync(actor, s => s.SeedNpcBuyersAsync(actor, ct)),
                RunTownNpcAuction c => TownAdminAsync(actor, s => s.RunNpcAuctionAsync(c.ListingId, actor, ct)),
                SettleTownAuction c => TownAdminAsync(actor, s => s.SettleAuctionAsync(c.ListingId, actor, ct)),
                ProcessTownAuctionTick => TownAdminAsync(actor, s => s.ProcessAuctionTickAsync(actor, ct)),
                _ => throw new InvalidOperationException("Unhandled WorldPlotCommand case.")
            });
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            result = WorldPlotExecution.Fail("exception", ex.Message);
        }
        await audit.WriteAsync(actor, command, result, ct);
        return result;
    }

    private ValueTask<WorldPlotExecution> BuyAsync(BuyPlot c, PlotActor a, CancellationToken ct) => store.PurchaseAsync(c.PlotId, a, ct);

    private async ValueTask<WorldPlotExecution> PlaceAsync(PlacePlotObject c, PlotActor a, CancellationToken ct)
    {
        var access = await RequireBuildAccess(c.PlotId, a, ct);
        if (access is not null) return access;
        var plot = await store.GetPlotAsync(c.PlotId, ct);
        if (plot is null) return WorldPlotExecution.Fail("plot_missing", "Plot does not exist.");
        if (plot.IsLocked) return WorldPlotExecution.Fail("plot_locked", "This plot is locked.");
        if (!plot.Bounds.Contains(c.Transform)) return WorldPlotExecution.Fail("outside_plot", "Object transform is outside the parcel boundary.");
        if (plot.ObjectCount >= plot.MaxObjects) return WorldPlotExecution.Fail("object_limit", "This plot has reached its object limit.");
        if (System.Text.Encoding.UTF8.GetByteCount(c.JsonData ?? "") > maxJsonBytes) return WorldPlotExecution.Fail("payload_too_large", "Object data exceeds the allowed size.");
        var item = new PlotObjectData(c.ObjectId, c.PlotId, a.Identity, c.PrefabId, c.Transform, c.JsonData ?? "{}", plot.Revision + 1);
        var saved = await store.UpsertObjectAsync(item, a, ct);
        if (saved.Success) await world.SpawnOrUpdateAsync(item, ct);
        return saved;
    }

    private async ValueTask<WorldPlotExecution> MoveAsync(MovePlotObject c, PlotActor a, CancellationToken ct)
    {
        var access = await RequireBuildAccess(c.PlotId, a, ct);
        if (access is not null) return access;
        var plot = await store.GetPlotAsync(c.PlotId, ct);
        if (plot is null || !plot.Bounds.Contains(c.Transform)) return WorldPlotExecution.Fail("outside_plot", "Plot missing or transform is outside parcel bounds.");
        var existing = (await store.GetPlotObjectsAsync(c.PlotId, ct)).FirstOrDefault(x => x.ObjectId == c.ObjectId);
        if (existing is null) return WorldPlotExecution.Fail("object_missing", "Object was not found in this plot.");
        var updated = existing with { Transform = c.Transform, Revision = c.ExpectedRevision + 1 };
        var saved = await store.UpsertObjectAsync(updated, a, ct);
        if (saved.Success) await world.SpawnOrUpdateAsync(updated, ct);
        return saved;
    }

    private async ValueTask<WorldPlotExecution> DeleteAsync(DeletePlotObject c, PlotActor a, CancellationToken ct)
    {
        var access = await RequireBuildAccess(c.PlotId, a, ct);
        if (access is not null) return access;
        var result = await store.DeleteObjectAsync(c.PlotId, c.ObjectId, c.ExpectedRevision, a, ct);
        if (result.Success) await world.RemoveAsync(c.ObjectId, ct);
        return result;
    }

    private async ValueTask<WorldPlotExecution> InviteAsync(InvitePlotCollaborator c, PlotActor a, CancellationToken ct)
    {
        if (!await IsOwnerOrAdmin(c.PlotId, a, ct)) return WorldPlotExecution.Fail("forbidden", "Only the plot owner or an administrator can invite collaborators.");
        return await store.InviteAsync(c.PlotId, c.CollaboratorIdentity, c.CanBuild, a, ct);
    }
    private async ValueTask<WorldPlotExecution> RemoveCollaboratorAsync(RemovePlotCollaborator c, PlotActor a, CancellationToken ct)
    {
        if (!await IsOwnerOrAdmin(c.PlotId, a, ct)) return WorldPlotExecution.Fail("forbidden", "Only the plot owner or an administrator can remove collaborators.");
        return await store.RemoveCollaboratorAsync(c.PlotId, c.CollaboratorIdentity, a, ct);
    }
    private async ValueTask<WorldPlotExecution> SaveBlueprintAsync(SavePlotBlueprint c, PlotActor a, CancellationToken ct)
    {
        var access = await RequireBuildAccess(c.PlotId, a, ct);
        return access ?? await store.SaveBlueprintAsync(c.PlotId, c.BlueprintName, a, ct);
    }
    private async ValueTask<WorldPlotExecution> LoadBlueprintAsync(LoadPlotBlueprint c, PlotActor a, CancellationToken ct)
    {
        var access = await RequireBuildAccess(c.PlotId, a, ct);
        if (access is not null) return access;
        var result = await store.LoadBlueprintAsync(c.PlotId, c.BlueprintId, a, ct);
        if (result.Success) await world.ApplyBlueprintAsync(c.PlotId, c.BlueprintId, ct);
        return result;
    }
    private async ValueTask<WorldPlotExecution> SetPriceAsync(SetPlotPrice c, PlotActor a, CancellationToken ct)
    {
        if (!a.IsAdmin || c.Price < 0) return WorldPlotExecution.Fail("forbidden_or_invalid", "Only admins may set a non-negative plot price.");
        return await store.SetPriceAsync(c.PlotId, c.Price, a, ct);
    }
    private async ValueTask<WorldPlotExecution> SetBoundsAsync(SetPlotBounds c, PlotActor a, CancellationToken ct)
    {
        if (!a.IsAdmin || c.Bounds.MinX >= c.Bounds.MaxX || c.Bounds.MinY >= c.Bounds.MaxY || c.Bounds.MinZ >= c.Bounds.MaxZ)
            return WorldPlotExecution.Fail("forbidden_or_invalid", "Only admins may set valid parcel bounds.");
        return await store.SetBoundsAsync(c.PlotId, c.Bounds, a, ct);
    }
    private ValueTask<WorldPlotExecution> RefreshChunkAsync(RefreshPlotChunk c, CancellationToken ct) => RefreshAsync(c, ct);
    private async ValueTask<WorldPlotExecution> RefreshAsync(RefreshPlotChunk c, CancellationToken ct)
    {
        await world.RefreshChunkAsync(c.SceneId, c.ChunkX, c.ChunkZ, ct);
        return WorldPlotExecution.Ok("Plot chunk refreshed.");
    }
    // RIFTWORLD_TOWN_ECONOMY_PROCESSOR_HELPERS_V1
    private ValueTask<WorldPlotExecution> TownAdminAsync(PlotActor actor, Func<IWorldPlotTownEconomyStore, ValueTask<WorldPlotExecution>> action)
    {
        if (!actor.IsAdmin)
            return ValueTask.FromResult(WorldPlotExecution.Fail("forbidden", "Administrator permission required."));
        if (townEconomy is null)
            return ValueTask.FromResult(WorldPlotExecution.Fail("town_economy_unavailable", "No town-economy store adapter is registered."));
        return action(townEconomy);
    }

    private ValueTask<WorldPlotExecution> TownPlayerAsync(Func<IWorldPlotTownEconomyStore, ValueTask<WorldPlotExecution>> action)
    {
        if (townEconomy is null)
            return ValueTask.FromResult(WorldPlotExecution.Fail("town_economy_unavailable", "No town-economy store adapter is registered."));
        return action(townEconomy);
    }
    private async ValueTask<WorldPlotExecution?> RequireBuildAccess(string plotId, PlotActor actor, CancellationToken ct)
    {
        var plot = await store.GetPlotAsync(plotId, ct);
        if (plot is null) return WorldPlotExecution.Fail("plot_missing", "Plot does not exist.");
        if (actor.IsAdmin || plot.OwnerId == actor.Identity) return null;
        return await store.CanCollaborateBuildAsync(plotId, actor.Identity, ct)
            ? null : WorldPlotExecution.Fail("forbidden", "You do not have build permission for this plot.");
    }
    private async ValueTask<bool> IsOwnerOrAdmin(string plotId, PlotActor actor, CancellationToken ct)
    {
        if (actor.IsAdmin) return true;
        var plot = await store.GetPlotAsync(plotId, ct);
        return plot?.OwnerId == actor.Identity;
    }
}
