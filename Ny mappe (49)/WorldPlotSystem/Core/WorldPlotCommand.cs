namespace RiftWorld.WorldPlots;

public sealed record PlotActor(string Identity, bool IsAdmin = false);
public sealed record PlotBounds(float MinX, float MinY, float MinZ, float MaxX, float MaxY, float MaxZ)
{
    public bool Contains(PlotTransform t) =>
        t.X >= MinX && t.X <= MaxX && t.Y >= MinY && t.Y <= MaxY && t.Z >= MinZ && t.Z <= MaxZ;
}
public sealed record PlotTransform(float X, float Y, float Z, float RotX, float RotY, float RotZ, float ScaleX, float ScaleY, float ScaleZ);
public sealed record PlotObjectData(string ObjectId, string PlotId, string OwnerId, string PrefabId, PlotTransform Transform, string JsonData, long Revision);
public sealed record PlotSnapshot(string PlotId, string OwnerId, string SceneId, PlotBounds Bounds, long Price, bool IsLocked, bool IsForSale, int MaxObjects, int ObjectCount, long Revision);

// The one and only C# 15 union used to express every WorldPlot operation.
public union WorldPlotCommand(
    BuyPlot,
    PlacePlotObject,
    MovePlotObject,
    DeletePlotObject,
    InvitePlotCollaborator,
    RemovePlotCollaborator,
    SavePlotBlueprint,
    LoadPlotBlueprint,
    SetPlotForSale,
    SetPlotLocked,
    SetPlotPrice,
    SetPlotBounds,
    RefreshPlotChunk,
    RollbackPlotRevision,
    CreatePlotParcel,
    AdminConfigurePlot,
    UpsertPlotObject,
    OpenPlotScene,
    AwardTownExperience,
    DamageTownBuilding,
    PlaceTownAuctionBid,
    SeedTownNpcBuyers,
    RunTownNpcAuction,
    SettleTownAuction,
    ProcessTownAuctionTick);

// RIFTWORLD_TOWN_AUCTION_UNION_V1

public sealed record BuyPlot(string PlotId);
public sealed record PlacePlotObject(string PlotId, string ObjectId, string PrefabId, PlotTransform Transform, string JsonData);
public sealed record MovePlotObject(string PlotId, string ObjectId, PlotTransform Transform, long ExpectedRevision);
public sealed record DeletePlotObject(string PlotId, string ObjectId, long ExpectedRevision);
public sealed record InvitePlotCollaborator(string PlotId, string CollaboratorIdentity, bool CanBuild);
public sealed record RemovePlotCollaborator(string PlotId, string CollaboratorIdentity);
public sealed record SavePlotBlueprint(string PlotId, string BlueprintName);
public sealed record LoadPlotBlueprint(string PlotId, string BlueprintId);
public sealed record SetPlotForSale(string PlotId, bool IsForSale);
public sealed record SetPlotLocked(string PlotId, bool IsLocked);
public sealed record SetPlotPrice(string PlotId, long Price);
public sealed record SetPlotBounds(string PlotId, PlotBounds Bounds);
public sealed record RefreshPlotChunk(string SceneId, int ChunkX, int ChunkZ);
public sealed record RollbackPlotRevision(string PlotId, long TargetRevision);
public sealed record CreatePlotParcel(string PlotId, string SceneName, float MinX, float MinY, float MinZ, float MaxX, float MaxY, float MaxZ, ulong Price, uint MaxObjects);
public sealed record AdminConfigurePlot(string PlotId, bool IsForSale, bool IsLocked, ulong Price);
public sealed record UpsertPlotObject(string PlotId, string ObjectId, string PrefabId, PlotTransform Transform, string JsonData, ulong ExpectedRevision);
public sealed record OpenPlotScene(string PlotId, string SceneId);

// RIFTWORLD_TOWN_AUCTION_RECORDS_V1
public sealed record AwardTownExperience(string PlotId, uint Amount);
public sealed record DamageTownBuilding(string PlotId, uint Damage, string Source);
public sealed record PlaceTownAuctionBid(string ListingId, ulong Amount);
public sealed record SeedTownNpcBuyers();
public sealed record RunTownNpcAuction(string ListingId);
public sealed record SettleTownAuction(string ListingId);
public sealed record ProcessTownAuctionTick();

public sealed record WorldPlotExecution(bool Success, string Code, string Message, long Revision = 0)
{
    public static WorldPlotExecution Ok(string message, long revision = 0) => new(true, "ok", message, revision);
    public static WorldPlotExecution Fail(string code, string message) => new(false, code, message);
}
