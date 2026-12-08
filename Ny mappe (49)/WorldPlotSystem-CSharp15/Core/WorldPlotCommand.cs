namespace RiftWorld.WorldPlots;

/// <summary>
/// The single C# 15 union that carries every WorldPlot operation: plot building,
/// administration and the town economy. This replaces the two earlier unions
/// (18 cases in WorldPlotSystem-CSharp15, 25 cases in WorldPlotSystem).
/// The processor switches over it without a default arm, so adding a case here
/// makes the compiler point at every place that still has to handle it.
/// </summary>
public union WorldPlotCommand(
    // Ownership
    BuyPlot,
    // Building
    PlacePlotObject,
    UpsertPlotObject,
    MovePlotObject,
    DeletePlotObject,
    SavePlotBlueprint,
    LoadPlotBlueprint,
    RollbackPlotRevision,
    // Collaboration
    InvitePlotCollaborator,
    RemovePlotCollaborator,
    // Administration
    CreatePlotParcel,
    AdminConfigurePlot,
    SetPlotForSale,
    SetPlotLocked,
    SetPlotPrice,
    SetPlotBounds,
    // Scenes and streaming
    OpenPlotScene,
    RefreshPlotChunk,
    // Town economy
    AwardTownExperience,
    DamageTownBuilding,
    PlaceTownAuctionBid,
    SeedTownNpcBuyers,
    RunTownNpcAuction,
    SettleTownAuction,
    ProcessTownAuctionTick);

// Ownership
public sealed record BuyPlot(string PlotId) : IPlotScoped;

// Building
public sealed record PlacePlotObject(string PlotId, string ObjectId, string PrefabId, PlotTransform Transform, string JsonData) : IPlotScoped;
public sealed record UpsertPlotObject(string PlotId, string ObjectId, string PrefabId, PlotTransform Transform, string JsonData, ulong ExpectedRevision) : IPlotScoped;
public sealed record MovePlotObject(string PlotId, string ObjectId, PlotTransform Transform, long ExpectedRevision) : IPlotScoped;
public sealed record DeletePlotObject(string PlotId, string ObjectId, long ExpectedRevision) : IPlotScoped;
public sealed record SavePlotBlueprint(string PlotId, string BlueprintName) : IPlotScoped;
public sealed record LoadPlotBlueprint(string PlotId, string BlueprintId) : IPlotScoped;
public sealed record RollbackPlotRevision(string PlotId, long TargetRevision) : IPlotScoped;

// Collaboration
public sealed record InvitePlotCollaborator(string PlotId, string CollaboratorIdentity, bool CanBuild) : IPlotScoped;
public sealed record RemovePlotCollaborator(string PlotId, string CollaboratorIdentity) : IPlotScoped;

// Administration
public sealed record CreatePlotParcel(string PlotId, string SceneName, PlotBounds Bounds, ulong Price, uint MaxObjects) : IPlotScoped;
public sealed record AdminConfigurePlot(string PlotId, bool IsForSale, bool IsLocked, ulong Price) : IPlotScoped;
public sealed record SetPlotForSale(string PlotId, bool IsForSale) : IPlotScoped;
public sealed record SetPlotLocked(string PlotId, bool IsLocked) : IPlotScoped;
public sealed record SetPlotPrice(string PlotId, long Price) : IPlotScoped;
public sealed record SetPlotBounds(string PlotId, PlotBounds Bounds) : IPlotScoped;

// Scenes and streaming
public sealed record OpenPlotScene(string PlotId, string SceneId) : IPlotScoped;
public sealed record RefreshPlotChunk(string SceneId, int ChunkX, int ChunkZ);

// Town economy
public sealed record AwardTownExperience(string PlotId, uint Amount) : IPlotScoped;
public sealed record DamageTownBuilding(string PlotId, uint Damage, string Source) : IPlotScoped;
public sealed record PlaceTownAuctionBid(string ListingId, ulong Amount);
public sealed record SeedTownNpcBuyers();
public sealed record RunTownNpcAuction(string ListingId);
public sealed record SettleTownAuction(string ListingId);
public sealed record ProcessTownAuctionTick();
