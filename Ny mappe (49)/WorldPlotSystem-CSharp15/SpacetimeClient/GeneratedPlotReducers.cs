using SpacetimeDB.ClientApi;
using SpacetimeDB.Types;

namespace RiftWorld.WorldPlots.Client;

/// <summary>
/// Calls the generated reducers and waits for the server's answer.
/// For each call: attach a one-shot handler to the reducer's event, send the call, wait (with a timeout),
/// detach. Only events caused by this connection's own identity (and matching arguments) are used.
/// </summary>
public sealed class GeneratedPlotReducers(DbConnection conn, TimeSpan? timeout = null) : IPlotReducerPort
{
    private readonly TimeSpan _timeout = timeout ?? TimeSpan.FromSeconds(10);

    // ---- Plot reducers -----------------------------------------------------------------------

    public ValueTask<ReducerCall> CreatePlotAsync(string plotId, string sceneId, PlotBounds b, ulong price, uint maxObjects, CancellationToken ct) =>
        RunAsync(tcs =>
        {
            RemoteReducers.CreateWorldPlotHandler h = (c, p, _, _, _, _, _, _, _, _, _) => { if (Mine(c) && p == plotId) tcs.TrySetResult(Result(c)); };
            conn.Reducers.OnCreateWorldPlot += h;
            return () => conn.Reducers.OnCreateWorldPlot -= h;
        }, () => conn.Reducers.CreateWorldPlot(plotId, sceneId, b.MinX, b.MinY, b.MinZ, b.MaxX, b.MaxY, b.MaxZ, price, maxObjects), ct);

    public ValueTask<ReducerCall> PurchaseAsync(string plotId, CancellationToken ct) =>
        RunAsync(tcs =>
        {
            RemoteReducers.PurchaseWorldPlotHandler h = (c, p) => { if (Mine(c) && p == plotId) tcs.TrySetResult(Result(c)); };
            conn.Reducers.OnPurchaseWorldPlot += h;
            return () => conn.Reducers.OnPurchaseWorldPlot -= h;
        }, () => conn.Reducers.PurchaseWorldPlot(plotId), ct);

    public ValueTask<ReducerCall> UpsertObjectAsync(PlotObjectData i, ulong expectedRevision, CancellationToken ct) =>
        RunAsync(tcs =>
        {
            RemoteReducers.UpsertWorldPlotObjectHandler h = (c, p, o, _, _, _, _, _, _, _, _, _, _, _, _) => { if (Mine(c) && p == i.PlotId && o == i.ObjectId) tcs.TrySetResult(Result(c)); };
            conn.Reducers.OnUpsertWorldPlotObject += h;
            return () => conn.Reducers.OnUpsertWorldPlotObject -= h;
        }, () =>
        {
            var t = i.Transform;
            conn.Reducers.UpsertWorldPlotObject(i.PlotId, i.ObjectId, i.PrefabId, t.X, t.Y, t.Z, t.RotX, t.RotY, t.RotZ, t.ScaleX, t.ScaleY, t.ScaleZ, i.JsonData, expectedRevision);
        }, ct);

    public ValueTask<ReducerCall> DeleteObjectAsync(string plotId, string objectId, ulong expectedRevision, CancellationToken ct) =>
        RunAsync(tcs =>
        {
            RemoteReducers.DeleteWorldPlotObjectHandler h = (c, p, o, _) => { if (Mine(c) && p == plotId && o == objectId) tcs.TrySetResult(Result(c)); };
            conn.Reducers.OnDeleteWorldPlotObject += h;
            return () => conn.Reducers.OnDeleteWorldPlotObject -= h;
        }, () => conn.Reducers.DeleteWorldPlotObject(plotId, objectId, expectedRevision), ct);

    public ValueTask<ReducerCall> InviteAsync(string plotId, string collaboratorIdentity, bool canBuild, CancellationToken ct)
    {
        if (!TryIdentity(collaboratorIdentity, out var id)) return BadIdentity();
        return RunAsync(tcs =>
        {
            RemoteReducers.InviteWorldPlotCollaboratorHandler h = (c, p, _, _) => { if (Mine(c) && p == plotId) tcs.TrySetResult(Result(c)); };
            conn.Reducers.OnInviteWorldPlotCollaborator += h;
            return () => conn.Reducers.OnInviteWorldPlotCollaborator -= h;
        }, () => conn.Reducers.InviteWorldPlotCollaborator(plotId, id, canBuild), ct);
    }

    public ValueTask<ReducerCall> RemoveCollaboratorAsync(string plotId, string collaboratorIdentity, CancellationToken ct)
    {
        if (!TryIdentity(collaboratorIdentity, out var id)) return BadIdentity();
        return RunAsync(tcs =>
        {
            RemoteReducers.RemoveWorldPlotCollaboratorHandler h = (c, p, _) => { if (Mine(c) && p == plotId) tcs.TrySetResult(Result(c)); };
            conn.Reducers.OnRemoveWorldPlotCollaborator += h;
            return () => conn.Reducers.OnRemoveWorldPlotCollaborator -= h;
        }, () => conn.Reducers.RemoveWorldPlotCollaborator(plotId, id), ct);
    }

    public ValueTask<ReducerCall> SetSaleAsync(string plotId, bool isForSale, ulong price, CancellationToken ct) =>
        RunAsync(tcs =>
        {
            RemoteReducers.SetWorldPlotSaleHandler h = (c, p, _, _) => { if (Mine(c) && p == plotId) tcs.TrySetResult(Result(c)); };
            conn.Reducers.OnSetWorldPlotSale += h;
            return () => conn.Reducers.OnSetWorldPlotSale -= h;
        }, () => conn.Reducers.SetWorldPlotSale(plotId, isForSale, price), ct);

    public ValueTask<ReducerCall> AdminSetPlotAsync(string plotId, bool isForSale, bool isLocked, ulong price, CancellationToken ct) =>
        RunAsync(tcs =>
        {
            RemoteReducers.AdminSetWorldPlotHandler h = (c, p, _, _, _) => { if (Mine(c) && p == plotId) tcs.TrySetResult(Result(c)); };
            conn.Reducers.OnAdminSetWorldPlot += h;
            return () => conn.Reducers.OnAdminSetWorldPlot -= h;
        }, () => conn.Reducers.AdminSetWorldPlot(plotId, isForSale, isLocked, price), ct);

    // ---- Town economy reducers ---------------------------------------------------------------

    public ValueTask<ReducerCall> AwardTownExperienceAsync(string plotId, uint amount, CancellationToken ct) =>
        RunAsync(tcs =>
        {
            RemoteReducers.AwardWorldPlotTownExperienceHandler h = (c, p, _) => { if (Mine(c) && p == plotId) tcs.TrySetResult(Result(c)); };
            conn.Reducers.OnAwardWorldPlotTownExperience += h;
            return () => conn.Reducers.OnAwardWorldPlotTownExperience -= h;
        }, () => conn.Reducers.AwardWorldPlotTownExperience(plotId, amount), ct);

    public ValueTask<ReducerCall> DamageTownBuildingAsync(string plotId, uint damage, string source, CancellationToken ct) =>
        RunAsync(tcs =>
        {
            RemoteReducers.DamageWorldPlotTownBuildingHandler h = (c, p, _, _) => { if (Mine(c) && p == plotId) tcs.TrySetResult(Result(c)); };
            conn.Reducers.OnDamageWorldPlotTownBuilding += h;
            return () => conn.Reducers.OnDamageWorldPlotTownBuilding -= h;
        }, () => conn.Reducers.DamageWorldPlotTownBuilding(plotId, damage, source), ct);

    public ValueTask<ReducerCall> PlaceTownBidAsync(string listingId, ulong amount, CancellationToken ct) =>
        RunAsync(tcs =>
        {
            RemoteReducers.PlaceWorldPlotTownBidHandler h = (c, l, _) => { if (Mine(c) && l == listingId) tcs.TrySetResult(Result(c)); };
            conn.Reducers.OnPlaceWorldPlotTownBid += h;
            return () => conn.Reducers.OnPlaceWorldPlotTownBid -= h;
        }, () => conn.Reducers.PlaceWorldPlotTownBid(listingId, amount), ct);

    public ValueTask<ReducerCall> SeedNpcBuyersAsync(CancellationToken ct) =>
        RunAsync(tcs =>
        {
            RemoteReducers.SeedWorldPlotNpcBuyersHandler h = c => { if (Mine(c)) tcs.TrySetResult(Result(c)); };
            conn.Reducers.OnSeedWorldPlotNpcBuyers += h;
            return () => conn.Reducers.OnSeedWorldPlotNpcBuyers -= h;
        }, () => conn.Reducers.SeedWorldPlotNpcBuyers(), ct);

    public ValueTask<ReducerCall> RunNpcAuctionAsync(string listingId, CancellationToken ct) =>
        RunAsync(tcs =>
        {
            RemoteReducers.RunWorldPlotTownNpcAuctionHandler h = (c, l) => { if (Mine(c) && l == listingId) tcs.TrySetResult(Result(c)); };
            conn.Reducers.OnRunWorldPlotTownNpcAuction += h;
            return () => conn.Reducers.OnRunWorldPlotTownNpcAuction -= h;
        }, () => conn.Reducers.RunWorldPlotTownNpcAuction(listingId), ct);

    public ValueTask<ReducerCall> SettleAuctionAsync(string listingId, CancellationToken ct) =>
        RunAsync(tcs =>
        {
            RemoteReducers.SettleExpiredWorldPlotTownAuctionHandler h = (c, l) => { if (Mine(c) && l == listingId) tcs.TrySetResult(Result(c)); };
            conn.Reducers.OnSettleExpiredWorldPlotTownAuction += h;
            return () => conn.Reducers.OnSettleExpiredWorldPlotTownAuction -= h;
        }, () => conn.Reducers.SettleExpiredWorldPlotTownAuction(listingId), ct);

    public ValueTask<ReducerCall> ProcessAuctionTickAsync(CancellationToken ct) =>
        RunAsync(tcs =>
        {
            RemoteReducers.ProcessWorldPlotTownAuctionTickHandler h = c => { if (Mine(c)) tcs.TrySetResult(Result(c)); };
            conn.Reducers.OnProcessWorldPlotTownAuctionTick += h;
            return () => conn.Reducers.OnProcessWorldPlotTownAuctionTick -= h;
        }, () => conn.Reducers.ProcessWorldPlotTownAuctionTick(), ct);

    // ---- Gate monitor and dungeon reducers -----------------------------------------------------

    public ValueTask<ReducerCall> ConfigureGateMonitorAsync(string plotId, bool enabled, CancellationToken ct) =>
        RunAsync(tcs =>
        {
            RemoteReducers.ConfigureWorldPlotGateMonitorHandler h = (c, p, _) => { if (Mine(c) && p == plotId) tcs.TrySetResult(Result(c)); };
            conn.Reducers.OnConfigureWorldPlotGateMonitor += h;
            return () => conn.Reducers.OnConfigureWorldPlotGateMonitor -= h;
        }, () => conn.Reducers.ConfigureWorldPlotGateMonitor(plotId, enabled), ct);

    public ValueTask<ReducerCall> UpsertGateRuleAsync(string plotId, string ruleId, string subjectType, string matchValue, string effect, string message, bool enabled, CancellationToken ct) =>
        RunAsync(tcs =>
        {
            RemoteReducers.UpsertWorldPlotGateRuleHandler h = (c, p, r, _, _, _, _, _) => { if (Mine(c) && p == plotId && r == ruleId) tcs.TrySetResult(Result(c)); };
            conn.Reducers.OnUpsertWorldPlotGateRule += h;
            return () => conn.Reducers.OnUpsertWorldPlotGateRule -= h;
        }, () => conn.Reducers.UpsertWorldPlotGateRule(plotId, ruleId, subjectType, matchValue, effect, message, enabled), ct);

    public ValueTask<ReducerCall> DeleteGateRuleAsync(string plotId, string ruleId, CancellationToken ct) =>
        RunAsync(tcs =>
        {
            RemoteReducers.DeleteWorldPlotGateRuleHandler h = (c, p, r) => { if (Mine(c) && p == plotId && r == ruleId) tcs.TrySetResult(Result(c)); };
            conn.Reducers.OnDeleteWorldPlotGateRule += h;
            return () => conn.Reducers.OnDeleteWorldPlotGateRule -= h;
        }, () => conn.Reducers.DeleteWorldPlotGateRule(plotId, ruleId), ct);

    public ValueTask<ReducerCall> RequestGateEntryAsync(string plotId, CancellationToken ct) =>
        RunAsync(tcs =>
        {
            RemoteReducers.RequestWorldPlotGateEntryHandler h = (c, p) => { if (Mine(c) && p == plotId) tcs.TrySetResult(Result(c)); };
            conn.Reducers.OnRequestWorldPlotGateEntry += h;
            return () => conn.Reducers.OnRequestWorldPlotGateEntry -= h;
        }, () => conn.Reducers.RequestWorldPlotGateEntry(plotId), ct);

    public ValueTask<ReducerCall> ConfigureDungeonAsync(string plotId, bool enabled, string dungeonType, string difficulty, uint maxPartySize, CancellationToken ct) =>
        RunAsync(tcs =>
        {
            RemoteReducers.ConfigureWorldPlotDungeonHandler h = (c, p, _, _, _, _) => { if (Mine(c) && p == plotId) tcs.TrySetResult(Result(c)); };
            conn.Reducers.OnConfigureWorldPlotDungeon += h;
            return () => conn.Reducers.OnConfigureWorldPlotDungeon -= h;
        }, () => conn.Reducers.ConfigureWorldPlotDungeon(plotId, enabled, dungeonType, difficulty, maxPartySize), ct);

    public ValueTask<ReducerCall> RequestDungeonInstanceAsync(string plotId, string requestId, CancellationToken ct) =>
        RunAsync(tcs =>
        {
            RemoteReducers.RequestWorldPlotDungeonInstanceHandler h = (c, p, r) => { if (Mine(c) && p == plotId && r == requestId) tcs.TrySetResult(Result(c)); };
            conn.Reducers.OnRequestWorldPlotDungeonInstance += h;
            return () => conn.Reducers.OnRequestWorldPlotDungeonInstance -= h;
        }, () => conn.Reducers.RequestWorldPlotDungeonInstance(plotId, requestId), ct);

    // ---- Shared plumbing ---------------------------------------------------------------------

    private async ValueTask<ReducerCall> RunAsync(Func<TaskCompletionSource<ReducerCall>, Action> attach, Action send, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (!conn.IsActive) return ReducerCall.Failed("unavailable: not connected to the game server.");

        var tcs = new TaskCompletionSource<ReducerCall>(TaskCreationOptions.RunContinuationsAsynchronously);
        var detach = attach(tcs);
        using var stopTimer = CancellationTokenSource.CreateLinkedTokenSource(ct);
        try
        {
            send();
            var finished = await Task.WhenAny(tcs.Task, Task.Delay(_timeout, stopTimer.Token));
            ct.ThrowIfCancellationRequested();
            return finished == tcs.Task
                ? await tcs.Task
                : ReducerCall.Failed("unavailable: the server did not answer in time.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return ReducerCall.Failed("unavailable: " + ex.Message);
        }
        finally
        {
            stopTimer.Cancel();
            detach();
        }
    }

    private bool Mine(ReducerEventContext c) => conn.Identity is { } me && c.Event.CallerIdentity == me;

    private static ReducerCall Result(ReducerEventContext c) =>
        c.Event.Status is SpacetimeDB.Status.Failed(var reason) ? ReducerCall.Failed(reason)
        : c.Event.Status is SpacetimeDB.Status.OutOfEnergy ? ReducerCall.Failed("unavailable: the server is out of energy.")
        : ReducerCall.Ok();

    private static bool TryIdentity(string hex, out SpacetimeDB.Identity id)
    {
        try { id = SpacetimeDB.Identity.FromHexString(hex); return true; }
        catch (Exception) { id = default; return false; }
    }

    private static ValueTask<ReducerCall> BadIdentity() =>
        ValueTask.FromResult(ReducerCall.Failed("Invalid identity."));
}
