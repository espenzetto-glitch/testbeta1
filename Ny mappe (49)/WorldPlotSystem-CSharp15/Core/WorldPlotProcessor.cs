using System.Collections.Concurrent;
using System.Text;

namespace RiftWorld.WorldPlots;

/// <summary>
/// Executes WorldPlotCommand values and returns WorldPlotResult values.
/// - One exhaustive switch over the command union: no default arm, so a new case will not compile until handled.
/// - Fully async. Commands for the same plot run one at a time (per-plot gate), commands for different plots run in parallel.
/// - Cancellation is never turned into a result; any other exception becomes PlotFaulted.
/// </summary>
public sealed class WorldPlotProcessor(
    IWorldPlotStore store,
    IWorldPlotWorld world,
    IWorldPlotAdminAudit audit,
    WorldPlotOptions? options = null,
    IWorldPlotTownEconomyStore? town = null,
    IWorldPlotGateStore? gates = null)
{
    private readonly WorldPlotOptions _options = options ?? new WorldPlotOptions();
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _gates = new();

    public async ValueTask<WorldPlotResult> ExecuteAsync(WorldPlotCommand command, PlotActor actor, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(actor);

        var plotId = command switch { IPlotScoped scoped => scoped.PlotId, _ => null };
        var gate = plotId is null ? null : _gates.GetOrAdd(plotId, static _ => new SemaphoreSlim(1, 1));
        if (gate is not null) await gate.WaitAsync(ct);

        WorldPlotResult result;
        try
        {
            result = await DispatchAsync(command, actor, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            result = PlotOutcome.Fault(ex.Message);
        }
        finally
        {
            gate?.Release();
        }

        await audit.WriteAsync(actor, command, result, ct);
        return result;
    }

    /// <summary>Runs commands in order and stops at the first one that is not accepted.</summary>
    public async ValueTask<WorldPlotResult> ExecuteSequenceAsync(IEnumerable<WorldPlotCommand> commands, PlotActor actor, CancellationToken ct = default)
    {
        WorldPlotResult last = PlotOutcome.Ok("Nothing to do.");
        foreach (var command in commands)
        {
            last = await ExecuteAsync(command, actor, ct);
            if (last is not PlotAccepted) return last;
        }
        return last;
    }

    private ValueTask<WorldPlotResult> DispatchAsync(WorldPlotCommand command, PlotActor a, CancellationToken ct) => command switch
    {
        BuyPlot c => store.PurchaseAsync(c.PlotId, a, ct),
        PlacePlotObject c => WriteObjectAsync(c.PlotId, c.ObjectId, c.PrefabId, c.Transform, c.JsonData, null, a, ct),
        UpsertPlotObject c => WriteObjectAsync(c.PlotId, c.ObjectId, c.PrefabId, c.Transform, c.JsonData, checked((long)c.ExpectedRevision), a, ct),
        MovePlotObject c => MoveAsync(c, a, ct),
        DeletePlotObject c => DeleteAsync(c, a, ct),
        SavePlotBlueprint c => WithAccessAsync(c.PlotId, Need.Build, a, ct, _ => store.SaveBlueprintAsync(c.PlotId, c.BlueprintName, a, ct)),
        LoadPlotBlueprint c => LoadBlueprintAsync(c, a, ct),
        RollbackPlotRevision c => WithAccessAsync(c.PlotId, Need.Owner, a, ct, _ => store.RollbackAsync(c.PlotId, c.TargetRevision, a, ct)),

        InvitePlotCollaborator c => WithAccessAsync(c.PlotId, Need.Owner, a, ct, _ => store.InviteAsync(c.PlotId, c.CollaboratorIdentity, c.CanBuild, a, ct)),
        RemovePlotCollaborator c => WithAccessAsync(c.PlotId, Need.Owner, a, ct, _ => store.RemoveCollaboratorAsync(c.PlotId, c.CollaboratorIdentity, a, ct)),

        CreatePlotParcel c => CreateParcelAsync(c, a, ct),
        AdminConfigurePlot c => ConfigureAsync(c, a, ct),
        SetPlotForSale c => WithAccessAsync(c.PlotId, Need.Owner, a, ct, _ => store.SetForSaleAsync(c.PlotId, c.IsForSale, a, ct)),
        SetPlotLocked c => WithAccessAsync(c.PlotId, Need.Owner, a, ct, _ => store.SetLockedAsync(c.PlotId, c.IsLocked, a, ct)),
        SetPlotPrice c => SetPriceAsync(c, a, ct),
        SetPlotBounds c => SetBoundsAsync(c, a, ct),

        OpenPlotScene c => OpenSceneAsync(c, ct),
        RefreshPlotChunk c => RefreshAsync(c, ct),

        AwardTownExperience c => TownAsync(a, adminOnly: true, s => s.AwardExperienceAsync(c.PlotId, c.Amount, a, ct)),
        DamageTownBuilding c => TownAsync(a, adminOnly: true, s => s.DamageBuildingAsync(c.PlotId, c.Damage, c.Source, a, ct)),
        PlaceTownAuctionBid c => TownAsync(a, adminOnly: false, s => s.PlaceBidAsync(c.ListingId, c.Amount, a, ct)),
        SeedTownNpcBuyers => TownAsync(a, adminOnly: true, s => s.SeedNpcBuyersAsync(a, ct)),
        RunTownNpcAuction c => TownAsync(a, adminOnly: true, s => s.RunNpcAuctionAsync(c.ListingId, a, ct)),
        SettleTownAuction c => TownAsync(a, adminOnly: true, s => s.SettleAuctionAsync(c.ListingId, a, ct)),
        ProcessTownAuctionTick => TownAsync(a, adminOnly: true, s => s.ProcessAuctionTickAsync(a, ct)),

        ConfigureGateMonitor c => GateAsync(c.PlotId, Need.Owner, a, ct, g => g.ConfigureMonitorAsync(c.PlotId, c.Enabled, a, ct)),
        UpsertGateRule c => UpsertRuleAsync(c, a, ct),
        DeleteGateRule c => GateAsync(c.PlotId, Need.Owner, a, ct, g => g.DeleteRuleAsync(c.PlotId, c.RuleId, a, ct)),
        RequestGateEntry c => GateAsync(c.PlotId, Need.Exists, a, ct, g => g.RequestEntryAsync(c.PlotId, a, ct)),
        ConfigureDungeon c => ConfigureDungeonAsync(c, a, ct),
        RequestDungeonInstance c => RequestInstanceAsync(c, a, ct)
    };

    // ---- Building -------------------------------------------------------------------------

    /// <summary>Shared by PlacePlotObject and UpsertPlotObject.</summary>
    private async ValueTask<WorldPlotResult> WriteObjectAsync(
        string plotId, string objectId, string prefabId, PlotTransform transform, string? json,
        long? expectedRevision, PlotActor a, CancellationToken ct)
    {
        var (plot, denied) = await LoadAsync(plotId, Need.Build, a, ct);
        if (denied is not null) return denied;
        if (plot!.IsLocked) return PlotOutcome.Reject(PlotFailure.Locked, "This plot is locked.");
        if (string.IsNullOrWhiteSpace(objectId) || string.IsNullOrWhiteSpace(prefabId))
            return PlotOutcome.Reject(PlotFailure.InvalidRequest, "Object and prefab IDs are required.");
        if (!transform.IsValid)
            return PlotOutcome.Reject(PlotFailure.InvalidRequest, "Transform contains invalid numbers or a non-positive scale.");
        if (!plot.Bounds.Contains(transform))
            return PlotOutcome.Reject(PlotFailure.OutsideBounds, "Object transform is outside the parcel boundary.");
        if (Encoding.UTF8.GetByteCount(json ?? "") > _options.MaxJsonBytes)
            return PlotOutcome.Reject(PlotFailure.PayloadTooLarge, "Object data exceeds the allowed size.");

        var existing = (await store.GetPlotObjectsAsync(plotId, ct)).FirstOrDefault(x => x.ObjectId == objectId);
        if (existing is null && plot.ObjectCount >= plot.MaxObjects)
            return PlotOutcome.Reject(PlotFailure.ObjectLimit, "This plot has reached its object limit.");
        if (existing is not null && expectedRevision is { } expected && expected != existing.Revision)
            return PlotOutcome.Reject(PlotFailure.Conflict, "Object revision conflict.");

        var item = new PlotObjectData(objectId, plotId, a.Identity, prefabId, transform, json ?? "{}", plot.Revision + 1);
        return await SaveAndSpawnAsync(item, existing?.Revision ?? 0, a, ct);
    }

    private async ValueTask<WorldPlotResult> MoveAsync(MovePlotObject c, PlotActor a, CancellationToken ct)
    {
        var (plot, denied) = await LoadAsync(c.PlotId, Need.Build, a, ct);
        if (denied is not null) return denied;
        if (plot!.IsLocked) return PlotOutcome.Reject(PlotFailure.Locked, "This plot is locked.");
        if (!c.Transform.IsValid) return PlotOutcome.Reject(PlotFailure.InvalidRequest, "Transform contains invalid numbers or a non-positive scale.");
        if (!plot.Bounds.Contains(c.Transform)) return PlotOutcome.Reject(PlotFailure.OutsideBounds, "Transform is outside parcel bounds.");

        var existing = (await store.GetPlotObjectsAsync(c.PlotId, ct)).FirstOrDefault(x => x.ObjectId == c.ObjectId);
        if (existing is null) return PlotOutcome.Reject(PlotFailure.ObjectNotFound, "Object was not found in this plot.");
        if (existing.Revision != c.ExpectedRevision) return PlotOutcome.Reject(PlotFailure.Conflict, "Object revision conflict.");

        return await SaveAndSpawnAsync(existing with { Transform = c.Transform, Revision = plot.Revision + 1 }, existing.Revision, a, ct);
    }

    private async ValueTask<WorldPlotResult> DeleteAsync(DeletePlotObject c, PlotActor a, CancellationToken ct)
    {
        var (plot, denied) = await LoadAsync(c.PlotId, Need.Build, a, ct);
        if (denied is not null) return denied;
        if (plot!.IsLocked) return PlotOutcome.Reject(PlotFailure.Locked, "This plot is locked.");

        var result = await store.DeleteObjectAsync(c.PlotId, c.ObjectId, c.ExpectedRevision, a, ct);
        if (result is PlotAccepted) await world.RemoveAsync(c.ObjectId, ct);
        return result;
    }

    private async ValueTask<WorldPlotResult> LoadBlueprintAsync(LoadPlotBlueprint c, PlotActor a, CancellationToken ct)
    {
        var (plot, denied) = await LoadAsync(c.PlotId, Need.Build, a, ct);
        if (denied is not null) return denied;
        if (plot!.IsLocked) return PlotOutcome.Reject(PlotFailure.Locked, "This plot is locked.");

        var result = await store.LoadBlueprintAsync(c.PlotId, c.BlueprintId, a, ct);
        if (result is PlotAccepted) await world.ApplyBlueprintAsync(c.PlotId, c.BlueprintId, ct);
        return result;
    }

    private async ValueTask<WorldPlotResult> SaveAndSpawnAsync(PlotObjectData item, long expectedRevision, PlotActor a, CancellationToken ct)
    {
        var saved = await store.UpsertObjectAsync(item, expectedRevision, a, ct);
        if (saved is PlotAccepted) await world.SpawnOrUpdateAsync(item, ct);
        return saved;
    }

    // ---- Administration -------------------------------------------------------------------

    private async ValueTask<WorldPlotResult> CreateParcelAsync(CreatePlotParcel c, PlotActor a, CancellationToken ct)
    {
        if (!a.IsAdmin) return PlotOutcome.Reject(PlotFailure.AdminRequired, "Administrator permission required.");
        if (string.IsNullOrWhiteSpace(c.PlotId) || string.IsNullOrWhiteSpace(c.SceneName) || !c.Bounds.IsValid || c.MaxObjects == 0 || c.Price > long.MaxValue)
            return PlotOutcome.Reject(PlotFailure.InvalidRequest, "Invalid plot configuration.");
        return await store.CreateParcelAsync(c, a, ct);
    }

    private async ValueTask<WorldPlotResult> ConfigureAsync(AdminConfigurePlot c, PlotActor a, CancellationToken ct)
    {
        if (!a.IsAdmin) return PlotOutcome.Reject(PlotFailure.AdminRequired, "Administrator permission required.");
        if (c.Price > long.MaxValue) return PlotOutcome.Reject(PlotFailure.InvalidRequest, "Price is too large.");
        return await store.AdminConfigureAsync(c.PlotId, c.IsForSale, c.IsLocked, (long)c.Price, a, ct);
    }

    private ValueTask<WorldPlotResult> SetPriceAsync(SetPlotPrice c, PlotActor a, CancellationToken ct) =>
        !a.IsAdmin ? Rejected(PlotFailure.AdminRequired, "Only admins may set plot prices.")
        : c.Price < 0 ? Rejected(PlotFailure.InvalidRequest, "Price cannot be negative.")
        : store.SetPriceAsync(c.PlotId, c.Price, a, ct);

    private ValueTask<WorldPlotResult> SetBoundsAsync(SetPlotBounds c, PlotActor a, CancellationToken ct) =>
        !a.IsAdmin ? Rejected(PlotFailure.AdminRequired, "Only admins may set parcel bounds.")
        : !c.Bounds.IsValid ? Rejected(PlotFailure.InvalidRequest, "Parcel bounds are invalid.")
        : store.SetBoundsAsync(c.PlotId, c.Bounds, a, ct);

    // ---- Scenes and streaming -------------------------------------------------------------

    private async ValueTask<WorldPlotResult> OpenSceneAsync(OpenPlotScene c, CancellationToken ct)
    {
        var plot = await store.GetPlotAsync(c.PlotId, ct);
        if (plot is null) return PlotOutcome.Reject(PlotFailure.NotFound, "Plot does not exist.");
        await world.OpenSceneAsync(c.PlotId, c.SceneId, ct);
        return PlotOutcome.Ok("Plot scene opened.");
    }

    private async ValueTask<WorldPlotResult> RefreshAsync(RefreshPlotChunk c, CancellationToken ct)
    {
        await world.RefreshChunkAsync(c.SceneId, c.ChunkX, c.ChunkZ, ct);
        return PlotOutcome.Ok("Plot chunk refreshed.");
    }

    // ---- Town economy ---------------------------------------------------------------------

    private ValueTask<WorldPlotResult> TownAsync(PlotActor a, bool adminOnly, Func<IWorldPlotTownEconomyStore, ValueTask<WorldPlotResult>> action) =>
        adminOnly && !a.IsAdmin ? Rejected(PlotFailure.AdminRequired, "Administrator permission required.")
        : town is null ? Rejected(PlotFailure.Unavailable, "No town-economy store is registered.")
        : action(town);

    // ---- Gate monitor and dungeons ----------------------------------------------------------

    private const int MaxIdLength = 64, MaxTextLength = 200;

    private ValueTask<WorldPlotResult> UpsertRuleAsync(UpsertGateRule c, PlotActor a, CancellationToken ct)
    {
        var effect = (c.Effect ?? "").Trim().ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(c.RuleId) || c.RuleId.Length > MaxIdLength)
            return Rejected(PlotFailure.InvalidRequest, "A rule id of 1 to 64 characters is required.");
        if (string.IsNullOrWhiteSpace(c.SubjectType) || string.IsNullOrWhiteSpace(c.MatchValue))
            return Rejected(PlotFailure.InvalidRequest, "Subject type and match value are required.");
        if (!GateEffect.IsValid(effect))
            return Rejected(PlotFailure.InvalidRequest, "Effect must be \"allow\" or \"deny\".");
        if (c.MatchValue.Length > MaxTextLength || (c.Message ?? "").Length > MaxTextLength)
            return Rejected(PlotFailure.PayloadTooLarge, "Match value or message is too long.");

        var clean = c with { Effect = effect, SubjectType = c.SubjectType.Trim(), MatchValue = c.MatchValue.Trim(), Message = (c.Message ?? "").Trim() };
        return GateAsync(c.PlotId, Need.Owner, a, ct, g => g.UpsertRuleAsync(clean, a, ct));
    }

    private ValueTask<WorldPlotResult> ConfigureDungeonAsync(ConfigureDungeon c, PlotActor a, CancellationToken ct) =>
        string.IsNullOrWhiteSpace(c.DungeonType) || string.IsNullOrWhiteSpace(c.Difficulty) || c.MaxPartySize == 0
            ? Rejected(PlotFailure.InvalidRequest, "Dungeon type, difficulty and a party size of at least 1 are required.")
            : GateAsync(c.PlotId, Need.Owner, a, ct, g => g.ConfigureDungeonAsync(c, a, ct));

    private ValueTask<WorldPlotResult> RequestInstanceAsync(RequestDungeonInstance c, PlotActor a, CancellationToken ct) =>
        string.IsNullOrWhiteSpace(c.RequestId) || c.RequestId.Length > MaxIdLength
            ? Rejected(PlotFailure.InvalidRequest, "A request id of 1 to 64 characters is required.")
            : GateAsync(c.PlotId, Need.Exists, a, ct, g => g.RequestDungeonInstanceAsync(c.PlotId, c.RequestId, a, ct));

    private ValueTask<WorldPlotResult> GateAsync(string plotId, Need need, PlotActor a, CancellationToken ct, Func<IWorldPlotGateStore, ValueTask<WorldPlotResult>> action) =>
        gates is null
            ? Rejected(PlotFailure.Unavailable, "No gate-monitor store is registered.")
            : WithAccessAsync(plotId, need, a, ct, _ => action(gates));

    // ---- Access rules (one place instead of three helpers) ---------------------------------

    private enum Need { Exists, Build, Owner }

    private async ValueTask<(PlotSnapshot? Plot, PlotRejected? Denied)> LoadAsync(string plotId, Need need, PlotActor a, CancellationToken ct)
    {
        var plot = await store.GetPlotAsync(plotId, ct);
        if (plot is null) return (null, new PlotRejected(PlotFailure.NotFound, "Plot does not exist."));
        if (need == Need.Exists || a.IsAdmin || (plot.OwnerId.Length > 0 && string.Equals(plot.OwnerId, a.Identity, StringComparison.OrdinalIgnoreCase))) return (plot, null);

        if (need == Need.Build && await store.CanCollaborateBuildAsync(plotId, a.Identity, ct)) return (plot, null);

        var message = need == Need.Build
            ? "You do not have build permission for this plot."
            : "Only the plot owner or an administrator can do this.";
        return (plot, new PlotRejected(PlotFailure.Forbidden, message));
    }

    private async ValueTask<WorldPlotResult> WithAccessAsync(
        string plotId, Need need, PlotActor a, CancellationToken ct, Func<PlotSnapshot, ValueTask<WorldPlotResult>> action)
    {
        var (plot, denied) = await LoadAsync(plotId, need, a, ct);
        return denied is not null ? denied : await action(plot!);
    }

    private static ValueTask<WorldPlotResult> Rejected(PlotFailure reason, string message) =>
        ValueTask.FromResult(PlotOutcome.Reject(reason, message));
}
