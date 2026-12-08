namespace RiftWorld.WorldPlots;

/// <summary>Name and plot of a command, for logs. The switch has no default arm, so a new command must be added here too.</summary>
public static class PlotCommandInfo
{
    public static (string Name, string PlotId) Describe(WorldPlotCommand command) => command switch
    {
        BuyPlot c => (nameof(BuyPlot), c.PlotId),
        PlacePlotObject c => (nameof(PlacePlotObject), c.PlotId),
        UpsertPlotObject c => (nameof(UpsertPlotObject), c.PlotId),
        MovePlotObject c => (nameof(MovePlotObject), c.PlotId),
        DeletePlotObject c => (nameof(DeletePlotObject), c.PlotId),
        SavePlotBlueprint c => (nameof(SavePlotBlueprint), c.PlotId),
        LoadPlotBlueprint c => (nameof(LoadPlotBlueprint), c.PlotId),
        RollbackPlotRevision c => (nameof(RollbackPlotRevision), c.PlotId),
        InvitePlotCollaborator c => (nameof(InvitePlotCollaborator), c.PlotId),
        RemovePlotCollaborator c => (nameof(RemovePlotCollaborator), c.PlotId),
        CreatePlotParcel c => (nameof(CreatePlotParcel), c.PlotId),
        AdminConfigurePlot c => (nameof(AdminConfigurePlot), c.PlotId),
        SetPlotForSale c => (nameof(SetPlotForSale), c.PlotId),
        SetPlotLocked c => (nameof(SetPlotLocked), c.PlotId),
        SetPlotPrice c => (nameof(SetPlotPrice), c.PlotId),
        SetPlotBounds c => (nameof(SetPlotBounds), c.PlotId),
        OpenPlotScene c => (nameof(OpenPlotScene), c.PlotId),
        RefreshPlotChunk c => (nameof(RefreshPlotChunk), ""),
        AwardTownExperience c => (nameof(AwardTownExperience), c.PlotId),
        DamageTownBuilding c => (nameof(DamageTownBuilding), c.PlotId),
        PlaceTownAuctionBid => (nameof(PlaceTownAuctionBid), ""),
        SeedTownNpcBuyers => (nameof(SeedTownNpcBuyers), ""),
        RunTownNpcAuction => (nameof(RunTownNpcAuction), ""),
        SettleTownAuction => (nameof(SettleTownAuction), ""),
        ProcessTownAuctionTick => (nameof(ProcessTownAuctionTick), ""),
        ConfigureGateMonitor c => (nameof(ConfigureGateMonitor), c.PlotId),
        UpsertGateRule c => (nameof(UpsertGateRule), c.PlotId),
        DeleteGateRule c => (nameof(DeleteGateRule), c.PlotId),
        RequestGateEntry c => (nameof(RequestGateEntry), c.PlotId),
        ConfigureDungeon c => (nameof(ConfigureDungeon), c.PlotId),
        RequestDungeonInstance c => (nameof(RequestDungeonInstance), c.PlotId)
    };
}

public sealed record PlotActivity(DateTimeOffset Time, string ActorId, string Command, string PlotId, WorldPlotResult Result)
{
    public override string ToString() =>
        $"{Time:HH:mm:ss} {Command} {(PlotId.Length > 0 ? PlotId : "-")} by {(ActorId.Length > 8 ? ActorId[..8] : ActorId)}: {Result.Describe()}";
}

/// <summary>
/// The plot monitor's live feed: remembers the last commands and their outcomes and raises an event for each.
/// Plug it in as the processor's audit. Thread-safe; the event is raised on the thread that ran the command.
/// </summary>
public sealed class PlotActivityLog(int capacity = 200) : IWorldPlotAdminAudit
{
    private readonly object _gate = new();
    private readonly Queue<PlotActivity> _items = new();

    public event Action<PlotActivity>? Recorded;

    public ValueTask WriteAsync(PlotActor actor, WorldPlotCommand command, WorldPlotResult result, CancellationToken ct = default)
    {
        var (name, plotId) = PlotCommandInfo.Describe(command);
        var entry = new PlotActivity(DateTimeOffset.Now, actor.Identity, name, plotId, result);
        lock (_gate)
        {
            _items.Enqueue(entry);
            while (_items.Count > Math.Max(1, capacity)) _items.Dequeue();
        }
        try { Recorded?.Invoke(entry); } catch (Exception) { /* a faulty listener must not break a command */ }
        return ValueTask.CompletedTask;
    }

    /// <summary>Newest first. Pass a plot id to see one plot only.</summary>
    public IReadOnlyList<PlotActivity> Recent(string? plotId = null, int max = 50)
    {
        lock (_gate)
        {
            return _items.Reverse()
                .Where(a => plotId is null || a.PlotId == plotId)
                .Take(Math.Max(0, max))
                .ToList();
        }
    }
}
