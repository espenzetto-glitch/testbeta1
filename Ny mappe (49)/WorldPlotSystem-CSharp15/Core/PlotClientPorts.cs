namespace RiftWorld.WorldPlots;

/// <summary>Outcome of one reducer call: committed, or failed with the server's message.</summary>
public readonly record struct ReducerCall(bool Committed, string Error = "")
{
    public static ReducerCall Ok() => new(true);
    public static ReducerCall Failed(string error) => new(false, error);
}

/// <summary>
/// Calls the SpacetimeDB reducers and waits until the server answers.
/// The real implementation lives in SpacetimeClient/ (it needs the generated bindings).
/// Identities are lowercase hex strings. Every method must complete or throw OperationCanceledException;
/// a lost connection or a timeout is returned as ReducerCall.Failed("unavailable: ...").
/// </summary>
public interface IPlotReducerPort
{
    ValueTask<ReducerCall> CreatePlotAsync(string plotId, string sceneId, PlotBounds bounds, ulong price, uint maxObjects, CancellationToken ct);
    ValueTask<ReducerCall> PurchaseAsync(string plotId, CancellationToken ct);
    ValueTask<ReducerCall> UpsertObjectAsync(PlotObjectData item, ulong expectedRevision, CancellationToken ct);
    ValueTask<ReducerCall> DeleteObjectAsync(string plotId, string objectId, ulong expectedRevision, CancellationToken ct);
    ValueTask<ReducerCall> InviteAsync(string plotId, string collaboratorIdentity, bool canBuild, CancellationToken ct);
    ValueTask<ReducerCall> RemoveCollaboratorAsync(string plotId, string collaboratorIdentity, CancellationToken ct);
    ValueTask<ReducerCall> SetSaleAsync(string plotId, bool isForSale, ulong price, CancellationToken ct);
    ValueTask<ReducerCall> AdminSetPlotAsync(string plotId, bool isForSale, bool isLocked, ulong price, CancellationToken ct);

    // Town economy
    ValueTask<ReducerCall> AwardTownExperienceAsync(string plotId, uint amount, CancellationToken ct);
    ValueTask<ReducerCall> DamageTownBuildingAsync(string plotId, uint damage, string source, CancellationToken ct);
    ValueTask<ReducerCall> PlaceTownBidAsync(string listingId, ulong amount, CancellationToken ct);
    ValueTask<ReducerCall> SeedNpcBuyersAsync(CancellationToken ct);
    ValueTask<ReducerCall> RunNpcAuctionAsync(string listingId, CancellationToken ct);
    ValueTask<ReducerCall> SettleAuctionAsync(string listingId, CancellationToken ct);
    ValueTask<ReducerCall> ProcessAuctionTickAsync(CancellationToken ct);

    // Gate monitor and dungeons
    ValueTask<ReducerCall> ConfigureGateMonitorAsync(string plotId, bool enabled, CancellationToken ct);
    ValueTask<ReducerCall> UpsertGateRuleAsync(string plotId, string ruleId, string subjectType, string matchValue, string effect, string message, bool enabled, CancellationToken ct);
    ValueTask<ReducerCall> DeleteGateRuleAsync(string plotId, string ruleId, CancellationToken ct);
    ValueTask<ReducerCall> RequestGateEntryAsync(string plotId, CancellationToken ct);
    ValueTask<ReducerCall> ConfigureDungeonAsync(string plotId, bool enabled, string dungeonType, string difficulty, uint maxPartySize, CancellationToken ct);
    ValueTask<ReducerCall> RequestDungeonInstanceAsync(string plotId, string requestId, CancellationToken ct);
}

/// <summary>Reads plots and objects from the client's local copy of the public tables (no network call).</summary>
public interface IPlotCacheReader
{
    /// <summary>OwnerId must be "" while the parcel is unowned, otherwise a lowercase hex identity.</summary>
    PlotSnapshot? GetPlot(string plotId);
    IReadOnlyList<PlotObjectData> GetObjects(string plotId);
    bool CanCollaborateBuild(string plotId, string identity);

    GateMonitorSnapshot? GetGateMonitor(string plotId);
    DungeonConfigData? GetDungeon(string plotId);
    IReadOnlyList<DungeonRequestData> GetDungeonRequests(string plotId);
}
