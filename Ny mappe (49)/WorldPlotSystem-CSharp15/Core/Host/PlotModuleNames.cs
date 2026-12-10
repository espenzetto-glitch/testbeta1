namespace RiftWorld.WorldPlots;

/// <summary>
/// The module names and which module owns which command. Used by the host and by any other front end
/// (for example the Game3D dispatcher gate) so the live on/off switch means the same thing everywhere.
/// </summary>
public static class PlotModuleNames
{
    public const string Ownership = "Ownership", Building = "Building", Collaboration = "Collaboration",
        Gates = "Gates", Dungeons = "Dungeons", TownEconomy = "TownEconomy",
        Admin = "Admin", Streaming = "Streaming", Monitor = "Monitor";

    /// <summary>In the order the host starts them.</summary>
    public static readonly IReadOnlyList<string> All =
        [Ownership, Building, Collaboration, Gates, Dungeons, TownEconomy, Admin, Streaming, Monitor];

    /// <summary>Exhaustive over the command union: a new command will not compile until it is given a module.</summary>
    public static string For(WorldPlotCommand command) => command switch
    {
        BuyPlot or CreatePlotParcel or AdminConfigurePlot or SetPlotForSale or SetPlotLocked or SetPlotPrice or SetPlotBounds => Ownership,
        PlacePlotObject or UpsertPlotObject or MovePlotObject or DeletePlotObject or SavePlotBlueprint or LoadPlotBlueprint or RollbackPlotRevision => Building,
        InvitePlotCollaborator or RemovePlotCollaborator => Collaboration,
        OpenPlotScene or RefreshPlotChunk => Streaming,
        AwardTownExperience or DamageTownBuilding or PlaceTownAuctionBid or SeedTownNpcBuyers or RunTownNpcAuction or SettleTownAuction or ProcessTownAuctionTick => TownEconomy,
        ConfigureGateMonitor or UpsertGateRule or DeleteGateRule or RequestGateEntry => Gates,
        ConfigureDungeon or RequestDungeonInstance => Dungeons
    };
}
