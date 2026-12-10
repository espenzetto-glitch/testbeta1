using System.Collections.Concurrent;

namespace RiftWorld.WorldPlots;

/// <summary>
/// The one main module. It owns the event bus, the shared context and the submodules, and runs every command through
/// one exhaustive switch over the WorldPlotCommand union (no default arm: a new union case will not compile until it is routed).
/// - Same plot: one command at a time. Different plots: in parallel.
/// - Submodules never call each other; they publish events on <see cref="Events"/> and react to them.
/// - Modules start lazily and exactly once, on the first command (or explicitly with StartAsync).
/// </summary>
public sealed class WorldPlotHost : IAsyncDisposable
{
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _gates = new();
    private readonly List<PlotModule> _modules = new();
    private readonly SemaphoreSlim _startLock = new(1, 1);
    private volatile bool _started;

    public WorldPlotHost(
        IWorldPlotStore store,
        IWorldPlotWorld world,
        IWorldPlotAdminAudit audit,
        WorldPlotOptions? options = null,
        IWorldPlotTownEconomyStore? town = null,
        IWorldPlotGateStore? gates = null)
    {
        Events = new PlotEventBus();
        var opts = options ?? new WorldPlotOptions();
        Settings = new PlotSettings(opts);
        Context = new PlotModuleContext(store, world, audit, opts, town, gates, new PlotAccess(store), Events, Settings);

        Ownership = Add(new OwnershipModule(Context));
        Building = Add(new BuildingModule(Context));
        Collaboration = Add(new CollaborationModule(Context));
        Gates = Add(new GateModule(Context));
        Dungeons = Add(new DungeonModule(Context));
        Town = Add(new TownEconomyModule(Context));
        Admin = Add(new AdminModule(Context));
        Streaming = Add(new StreamingModule(Context));   // reacts first: the world is updated ...
        Monitor = Add(new MonitorModule(Context));       // ... then the activity feed.
    }

    public PlotEventBus Events { get; }
    public PlotModuleContext Context { get; }
    public PlotSettings Settings { get; }

    public OwnershipModule Ownership { get; }
    public BuildingModule Building { get; }
    public CollaborationModule Collaboration { get; }
    public GateModule Gates { get; }
    public DungeonModule Dungeons { get; }
    public TownEconomyModule Town { get; }
    public AdminModule Admin { get; }
    public StreamingModule Streaming { get; }
    public MonitorModule Monitor { get; }

    public IReadOnlyList<PlotModule> Modules => _modules;

    private T Add<T>(T module) where T : PlotModule { _modules.Add(module); Settings.Register(module.Name); return module; }

    /// <summary>Adds your own module (for example analytics or a cache). Only possible before the host has started.</summary>
    public T AddModule<T>(Func<PlotModuleContext, T> create) where T : PlotModule
    {
        ArgumentNullException.ThrowIfNull(create);
        if (_started) throw new InvalidOperationException("Modules can only be added before the host has started.");
        return Add(create(Context));
    }

    public async ValueTask StartAsync(CancellationToken ct = default)
    {
        if (_started) return;
        await _startLock.WaitAsync(ct);
        try
        {
            if (_started) return;
            var started = new List<PlotModule>();
            try
            {
                foreach (var m in _modules) { await m.StartAsync(ct); started.Add(m); }
            }
            catch
            {
                for (var i = started.Count - 1; i >= 0; i--) { try { await started[i].StopAsync(CancellationToken.None); } catch (Exception) { } }
                throw; // start failed: stay stopped, the next command tries again
            }
            _started = true;
        }
        finally { _startLock.Release(); }
    }

    public async ValueTask StopAsync(CancellationToken ct = default)
    {
        await _startLock.WaitAsync(ct);
        try
        {
            if (!_started) return;
            for (var i = _modules.Count - 1; i >= 0; i--) { try { await _modules[i].StopAsync(ct); } catch (OperationCanceledException) { throw; } catch (Exception) { } }
            _started = false;
        }
        finally { _startLock.Release(); }
    }

    public ValueTask DisposeAsync() => StopAsync();

    public async ValueTask<WorldPlotResult> ExecuteAsync(WorldPlotCommand command, PlotActor actor, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(actor);
        await StartAsync(ct);

        var plotId = command switch { IPlotScoped scoped => scoped.PlotId, _ => null };
        var gate = plotId is null ? null : _gates.GetOrAdd(plotId, static _ => new SemaphoreSlim(1, 1));
        if (gate is not null) await gate.WaitAsync(ct);

        WorldPlotResult result;
        try
        {
            var owner = ModuleOf(command);
            result = Settings.IsEnabled(owner)
                ? await RouteAsync(command, actor, ct)
                : PlotOutcome.Reject(PlotFailure.Unavailable, $"The {owner} module is switched off by an administrator.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            result = PlotOutcome.Fault(ex.Message);
        }
        finally
        {
            gate?.Release();
        }

        await Events.PublishAsync(new PlotCommandCompleted(actor, command, result), ct);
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

    /// <summary>Which module handles a command (used for the live on/off switch). Exhaustive, like the router.</summary>
    private string ModuleOf(WorldPlotCommand command) => command switch
    {
        BuyPlot or CreatePlotParcel or AdminConfigurePlot or SetPlotForSale or SetPlotLocked or SetPlotPrice or SetPlotBounds => Ownership.Name,
        PlacePlotObject or UpsertPlotObject or MovePlotObject or DeletePlotObject or SavePlotBlueprint or LoadPlotBlueprint or RollbackPlotRevision => Building.Name,
        InvitePlotCollaborator or RemovePlotCollaborator => Collaboration.Name,
        OpenPlotScene or RefreshPlotChunk => Streaming.Name,
        AwardTownExperience or DamageTownBuilding or PlaceTownAuctionBid or SeedTownNpcBuyers or RunTownNpcAuction or SettleTownAuction or ProcessTownAuctionTick => Town.Name,
        ConfigureGateMonitor or UpsertGateRule or DeleteGateRule or RequestGateEntry => Gates.Name,
        ConfigureDungeon or RequestDungeonInstance => Dungeons.Name
    };

    private ValueTask<WorldPlotResult> RouteAsync(WorldPlotCommand command, PlotActor a, CancellationToken ct) => command switch
    {
        BuyPlot c => Ownership.BuyAsync(c, a, ct),
        CreatePlotParcel c => Ownership.CreateParcelAsync(c, a, ct),
        AdminConfigurePlot c => Ownership.ConfigureAsync(c, a, ct),
        SetPlotForSale c => Ownership.SetForSaleAsync(c, a, ct),
        SetPlotLocked c => Ownership.SetLockedAsync(c, a, ct),
        SetPlotPrice c => Ownership.SetPriceAsync(c, a, ct),
        SetPlotBounds c => Ownership.SetBoundsAsync(c, a, ct),

        PlacePlotObject c => Building.PlaceAsync(c, a, ct),
        UpsertPlotObject c => Building.UpsertAsync(c, a, ct),
        MovePlotObject c => Building.MoveAsync(c, a, ct),
        DeletePlotObject c => Building.DeleteAsync(c, a, ct),
        SavePlotBlueprint c => Building.SaveBlueprintAsync(c, a, ct),
        LoadPlotBlueprint c => Building.LoadBlueprintAsync(c, a, ct),
        RollbackPlotRevision c => Building.RollbackAsync(c, a, ct),

        InvitePlotCollaborator c => Collaboration.InviteAsync(c, a, ct),
        RemovePlotCollaborator c => Collaboration.RemoveAsync(c, a, ct),

        OpenPlotScene c => Streaming.OpenSceneAsync(c, ct),
        RefreshPlotChunk c => Streaming.RefreshChunkAsync(c, ct),

        AwardTownExperience c => Town.AwardExperienceAsync(c, a, ct),
        DamageTownBuilding c => Town.DamageBuildingAsync(c, a, ct),
        PlaceTownAuctionBid c => Town.PlaceBidAsync(c, a, ct),
        SeedTownNpcBuyers => Town.SeedNpcBuyersAsync(a, ct),
        RunTownNpcAuction c => Town.RunNpcAuctionAsync(c, a, ct),
        SettleTownAuction c => Town.SettleAuctionAsync(c, a, ct),
        ProcessTownAuctionTick => Town.ProcessTickAsync(a, ct),

        ConfigureGateMonitor c => Gates.ConfigureMonitorAsync(c, a, ct),
        UpsertGateRule c => Gates.UpsertRuleAsync(c, a, ct),
        DeleteGateRule c => Gates.DeleteRuleAsync(c, a, ct),
        RequestGateEntry c => Gates.RequestEntryAsync(c, a, ct),
        ConfigureDungeon c => Dungeons.ConfigureAsync(c, a, ct),
        RequestDungeonInstance c => Dungeons.RequestInstanceAsync(c, a, ct)
    };
}
