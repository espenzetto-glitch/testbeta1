using RiftWorld.WorldPlots;

// Self-contained checks, no test framework. Exit code 1 if anything fails.
var failures = 0;
void Check(bool ok, string name)
{
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {name}");
    if (!ok) failures++;
}

var owner = new PlotActor("owner");
var stranger = new PlotActor("stranger");
var admin = new PlotActor("admin", IsAdmin: true);
var spot = new PlotTransform(1, 1, 1, 0, 0, 0, 1, 1, 1);

FakeStore NewStore() => new FakeStore(new PlotSnapshot("p1", "owner", "scene", new PlotBounds(0, 0, 0, 10, 10, 10), 100, false, false, 2, 0, 1));
WorldPlotProcessor NewProcessor(FakeStore s, FakeWorld w) => new(s, w, new FakeAudit());

// 1. Owner can place an object; the world is updated.
{
    var s = NewStore(); var w = new FakeWorld(); var p = NewProcessor(s, w);
    var r = await p.ExecuteAsync(new PlacePlotObject("p1", "o1", "Cube", spot, "{}"), owner);
    Check(r is PlotAccepted && w.Spawned == 1, "owner places object and world spawns it");
}
// 2. Stranger is refused.
{
    var s = NewStore(); var w = new FakeWorld(); var p = NewProcessor(s, w);
    var r = await p.ExecuteAsync(new PlacePlotObject("p1", "o1", "Cube", spot, "{}"), stranger);
    Check(r is PlotRejected { Reason: PlotFailure.Forbidden } && w.Spawned == 0, "stranger is rejected and nothing spawns");
}
// 3. Out of bounds, NaN and bad scale are refused.
{
    var s = NewStore(); var w = new FakeWorld(); var p = NewProcessor(s, w);
    var outside = await p.ExecuteAsync(new PlacePlotObject("p1", "o1", "Cube", spot with { X = 99 }, "{}"), owner);
    var nan = await p.ExecuteAsync(new PlacePlotObject("p1", "o1", "Cube", spot with { Y = float.NaN }, "{}"), owner);
    var flat = await p.ExecuteAsync(new PlacePlotObject("p1", "o1", "Cube", spot with { ScaleX = 0 }, "{}"), owner);
    Check(outside is PlotRejected { Reason: PlotFailure.OutsideBounds }, "outside bounds rejected");
    Check(nan is PlotRejected { Reason: PlotFailure.InvalidRequest }, "NaN transform rejected");
    Check(flat is PlotRejected { Reason: PlotFailure.InvalidRequest }, "zero scale rejected");
}
// 4. Locked plot refuses building, including delete and move.
{
    var s = NewStore(); s.Plot = s.Plot with { IsLocked = true };
    var p = NewProcessor(s, new FakeWorld());
    var place = await p.ExecuteAsync(new PlacePlotObject("p1", "o1", "Cube", spot, "{}"), owner);
    var del = await p.ExecuteAsync(new DeletePlotObject("p1", "o1", 1), owner);
    Check(place is PlotRejected { Reason: PlotFailure.Locked } && del is PlotRejected { Reason: PlotFailure.Locked }, "locked plot refuses place and delete");
}
// 5. Object limit.
{
    var s = NewStore(); var p = NewProcessor(s, new FakeWorld());
    await p.ExecuteAsync(new PlacePlotObject("p1", "a", "Cube", spot, "{}"), owner);
    await p.ExecuteAsync(new PlacePlotObject("p1", "b", "Cube", spot, "{}"), owner);
    var third = await p.ExecuteAsync(new PlacePlotObject("p1", "c", "Cube", spot, "{}"), owner);
    Check(third is PlotRejected { Reason: PlotFailure.ObjectLimit }, "third object over the limit rejected");
}
// 6. Revision conflict on move.
{
    var s = NewStore(); var p = NewProcessor(s, new FakeWorld());
    await p.ExecuteAsync(new PlacePlotObject("p1", "a", "Cube", spot, "{}"), owner);
    var stale = await p.ExecuteAsync(new MovePlotObject("p1", "a", spot with { X = 2 }, ExpectedRevision: 999), owner);
    Check(stale is PlotRejected { Reason: PlotFailure.Conflict }, "stale revision rejected");
}
// 7. Admin-only commands.
{
    var s = NewStore(); var p = NewProcessor(s, new FakeWorld());
    var denied = await p.ExecuteAsync(new SetPlotPrice("p1", 5), owner);
    var ok = await p.ExecuteAsync(new AdminConfigurePlot("p1", true, false, 50), admin);
    var neg = await p.ExecuteAsync(new SetPlotPrice("p1", -1), admin);
    Check(denied is PlotRejected { Reason: PlotFailure.AdminRequired }, "owner cannot set price");
    Check(ok is PlotAccepted && s.Plot.Price == 50 && s.Plot.IsForSale, "admin configures sale, lock and price in one command");
    Check(neg is PlotRejected { Reason: PlotFailure.InvalidRequest }, "negative price rejected");
}
// 8. Town economy without a store is Unavailable, bid needs no admin.
{
    var p = NewProcessor(NewStore(), new FakeWorld());
    var bid = await p.ExecuteAsync(new PlaceTownAuctionBid("L1", 10), stranger);
    var tick = await p.ExecuteAsync(new ProcessTownAuctionTick(), stranger);
    Check(bid is PlotRejected { Reason: PlotFailure.Unavailable }, "bid reaches the town store check (not admin-gated)");
    Check(tick is PlotRejected { Reason: PlotFailure.AdminRequired }, "tick is admin-gated");
}
// 9. Exceptions become PlotFaulted; cancellation is not swallowed.
{
    var s = NewStore(); s.Throw = true; var p = NewProcessor(s, new FakeWorld());
    var r = await p.ExecuteAsync(new BuyPlot("p1"), owner);
    Check(r is PlotFaulted, "store exception becomes PlotFaulted");

    using var cts = new CancellationTokenSource(); cts.Cancel();
    var cancelled = false;
    try { await NewProcessor(NewStore(), new FakeWorld()).ExecuteAsync(new BuyPlot("p1"), owner, cts.Token); }
    catch (OperationCanceledException) { cancelled = true; }
    Check(cancelled, "cancellation propagates");
}
// 10. Same-plot commands never overlap; different plots do.
{
    var s = NewStore(); s.Delay = TimeSpan.FromMilliseconds(40);
    var p = NewProcessor(s, new FakeWorld());
    await Task.WhenAll(Enumerable.Range(0, 6).Select(i =>
        p.ExecuteAsync(new SetPlotForSale("p1", i % 2 == 0), admin).AsTask()));
    Check(s.MaxConcurrent == 1, "commands on one plot run one at a time");
}
// 11. Sequence stops at first failure.
{
    var s = NewStore(); var p = NewProcessor(s, new FakeWorld());
    var r = await p.ExecuteSequenceAsync(new WorldPlotCommand[]
    {
        new SetPlotForSale("p1", true), new SetPlotPrice("p1", -5), new SetPlotLocked("p1", true)
    }, admin);
    Check(r is PlotRejected && !s.Plot.IsLocked, "sequence stops at first rejected command");
}
// 12. Legacy bridge round-trips.
{
    var back = WorldPlotExecution.Fail("plot_locked", "x").ToResult().ToExecution();
    Check(back.Success == false && WorldPlotExecution.Ok("y", 3).ToResult() is PlotAccepted { Revision: 3 }, "legacy bridge maps both ways");
}

// 13. Server error text maps to typed failures.
{
    PlotFailure F(string text) => SpacetimePlotStore.FromServerError(text) is PlotRejected r ? r.Reason : (PlotFailure)(-1);
    Check(F("Object revision conflict.") == PlotFailure.Conflict, "server: revision conflict");
    Check(F("Build permission denied.") == PlotFailure.Forbidden, "server: permission denied");
    Check(F("Administrator permission required.") == PlotFailure.AdminRequired, "server: admin required");
    Check(F("Object is outside plot bounds.") == PlotFailure.OutsideBounds, "server: outside bounds");
    Check(F("Plot object limit reached.") == PlotFailure.ObjectLimit, "server: object limit");
    Check(F("Plot is not available for purchase.") == PlotFailure.NotForSale, "server: not for sale");
    Check(F("unavailable: the server did not answer in time.") == PlotFailure.Unavailable, "server: timeout");
    Check(F("something new and unexpected") == PlotFailure.InvalidRequest, "server: unknown text is a rejection, not a crash");
}
// 14. Store + processor end to end with fake ports.
{
    var port = new FakePort(); var cache = new FakeCache();
    var store = new SpacetimePlotStore(port, cache);
    var p = new WorldPlotProcessor(store, new FakeWorld(), new NoOpPlotAudit(), town: store);

    var placed = await p.ExecuteAsync(new PlacePlotObject("p1", "o1", "Cube", spot, "{}"), owner);
    Check(placed is PlotAccepted && port.Calls.Contains("upsert p1 o1 expected=0"), "new object is sent with expected revision 0");

    cache.Objects.Add(new PlotObjectData("o1", "p1", "owner", "Cube", spot, "{}", 7));
    var moved = await p.ExecuteAsync(new MovePlotObject("p1", "o1", spot with { X = 3 }, 7), owner);
    Check(moved is PlotAccepted && port.Calls.Contains("upsert p1 o1 expected=7"), "move sends the object's current revision");

    port.Next = ReducerCall.Failed("Object revision conflict.");
    var clash = await p.ExecuteAsync(new MovePlotObject("p1", "o1", spot with { X = 4 }, 7), owner);
    Check(clash is PlotRejected { Reason: PlotFailure.Conflict }, "server conflict becomes a Conflict rejection");
    port.Next = ReducerCall.Ok();

    var bought = await p.ExecuteAsync(new BuyPlot("p1"), stranger);
    Check(bought is PlotAccepted && port.Calls.Contains("purchase p1"), "purchase calls the reducer");

    port.Calls.Clear();
    cache.Plot = cache.Plot with { Price = 40, IsForSale = true };
    await p.ExecuteAsync(new SetPlotLocked("p1", true), admin);
    Check(port.Calls.Contains("admin p1 sale=True locked=True price=40"), "lock keeps the current sale flag and price");
    await p.ExecuteAsync(new SetPlotPrice("p1", 90), admin);
    Check(port.Calls.Contains("sale p1 sale=True price=90"), "price keeps the current sale flag");
    port.Calls.Clear();
    await p.ExecuteAsync(new AdminConfigurePlot("p1", false, false, 5), admin);
    Check(port.Calls.SequenceEqual(new[] { "admin p1 sale=False locked=False price=5" }), "configure is one reducer call");

    var bounds = await p.ExecuteAsync(new SetPlotBounds("p1", new PlotBounds(0, 0, 0, 1, 1, 1)), admin);
    var bp = await p.ExecuteAsync(new SavePlotBlueprint("p1", "x"), owner);
    Check(bounds is PlotRejected { Reason: PlotFailure.NotSupported } && bp is PlotRejected { Reason: PlotFailure.NotSupported }, "commands without a reducer say NotSupported");

    var bid = await p.ExecuteAsync(new PlaceTownAuctionBid("L1", 25), stranger);
    var tick = await p.ExecuteAsync(new ProcessTownAuctionTick(), admin);
    Check(bid is PlotAccepted && tick is PlotAccepted && port.Calls.Contains("bid L1 25") && port.Calls.Contains("tick"), "town economy reaches its reducers");

    var missing = await p.ExecuteAsync(new SetPlotLocked("nope", true), admin);
    Check(missing is PlotRejected { Reason: PlotFailure.NotFound }, "unknown plot is NotFound");
}

// 15. Gate monitor, rules, dungeons and the activity feed.
{
    var port = new FakePort(); var cache = new FakeCache();
    var store = new SpacetimePlotStore(port, cache);
    var log = new PlotActivityLog(capacity: 5);
    var p = new WorldPlotProcessor(store, new FakeWorld(), log, town: store, gates: store);

    var on = await p.ExecuteAsync(new ConfigureGateMonitor("p1", true), owner);
    Check(on is PlotAccepted && port.Calls.Contains("gate p1 enabled=True"), "owner switches the gate monitor on");
    var denied = await p.ExecuteAsync(new ConfigureGateMonitor("p1", true), stranger);
    Check(denied is PlotRejected { Reason: PlotFailure.Forbidden }, "stranger cannot configure the gate monitor");

    var rule = await p.ExecuteAsync(new UpsertGateRule("p1", "r1", " item ", " Warden's Relic ", "DENY", "No relics", true), owner);
    Check(rule is PlotAccepted && port.Calls.Contains("rule p1 r1 item=Warden's Relic effect=deny"), "rule is trimmed and the effect is lowercased");
    var badEffect = await p.ExecuteAsync(new UpsertGateRule("p1", "r2", "item", "x", "maybe", "", true), owner);
    var noId = await p.ExecuteAsync(new UpsertGateRule("p1", "", "item", "x", "allow", "", true), owner);
    var longText = await p.ExecuteAsync(new UpsertGateRule("p1", "r3", "item", new string('x', 201), "allow", "", true), owner);
    Check(badEffect is PlotRejected { Reason: PlotFailure.InvalidRequest }, "effect other than allow/deny is rejected");
    Check(noId is PlotRejected { Reason: PlotFailure.InvalidRequest }, "rule without id is rejected");
    Check(longText is PlotRejected { Reason: PlotFailure.PayloadTooLarge }, "oversized match value is rejected");

    var del = await p.ExecuteAsync(new DeleteGateRule("p1", "r1"), owner);
    Check(del is PlotAccepted && port.Calls.Contains("delrule p1 r1"), "owner deletes a rule");

    var entry = await p.ExecuteAsync(new RequestGateEntry("p1"), stranger);
    Check(entry is PlotAccepted && port.Calls.Contains("enter p1"), "any player can request gate entry");
    var noPlot = await p.ExecuteAsync(new RequestGateEntry("nope"), stranger);
    Check(noPlot is PlotRejected { Reason: PlotFailure.NotFound }, "gate entry on an unknown plot is NotFound");

    var dungeon = await p.ExecuteAsync(new ConfigureDungeon("p1", true, "crypt", "hard", 4), owner);
    var badDungeon = await p.ExecuteAsync(new ConfigureDungeon("p1", true, "crypt", "hard", 0), owner);
    var inst = await p.ExecuteAsync(new RequestDungeonInstance("p1", "req-1"), stranger);
    var badInst = await p.ExecuteAsync(new RequestDungeonInstance("p1", " "), stranger);
    Check(dungeon is PlotAccepted && badDungeon is PlotRejected { Reason: PlotFailure.InvalidRequest }, "dungeon settings need a party size of at least 1");
    Check(inst is PlotAccepted && badInst is PlotRejected { Reason: PlotFailure.InvalidRequest }, "dungeon instance needs a request id");

    // Activity feed keeps only the newest entries, newest first, and can filter by plot.
    Check(log.Recent().Count == 5, "activity log keeps only its capacity");
    Check(log.Recent(max: 1)[0].Command == nameof(RequestDungeonInstance), "activity log lists the newest command first");
    Check(log.Recent("other-plot").Count == 0, "activity log filters by plot");

    // A store-less processor answers Unavailable instead of crashing.
    var bare = new WorldPlotProcessor(store, new FakeWorld(), new NoOpPlotAudit());
    var none = await bare.ExecuteAsync(new RequestGateEntry("p1"), stranger);
    Check(none is PlotRejected { Reason: PlotFailure.Unavailable }, "no gate store registered gives Unavailable");

    // Monitor view.
    cache.Gate = new GateMonitorSnapshot("p1", true, 3, new[] { new GateRuleData("p1", "r1", "item", "x", "deny", "", true, 1) });
    var view = store.GetMonitorView("p1");
    Check(view is { Gate.Rules.Count: 1, Plot.PlotId: "p1" } && store.GetMonitorView("nope") is null, "monitor view combines plot, gate and rules");

    // A listener that throws must not break a command.
    var noisy = new PlotActivityLog(); noisy.Recorded += _ => throw new InvalidOperationException("listener bug");
    var safe = new WorldPlotProcessor(store, new FakeWorld(), noisy);
    var still = await safe.ExecuteAsync(new BuyPlot("p1"), owner);
    Check(still is PlotAccepted, "a faulty activity listener does not break the command");
}

// 16. Host and submodules: one main module, many async submodules working through the event bus.
{
    var s = NewStore(); var w = new FakeWorld();
    var host = new WorldPlotHost(s, w, new FakeAudit());
    var names = string.Join(",", host.Modules.Select(m => m.Name));
    Check(names == "Ownership,Building,Collaboration,Gates,Dungeons,TownEconomy,Admin,Streaming,Monitor", "host lists all nine submodules");

    var saved = 0;
    using var sub = host.Events.Subscribe<PlotObjectSaved>((e, t) => { saved++; return ValueTask.CompletedTask; });
    var r = await host.ExecuteAsync(new PlacePlotObject("p1", "o1", "Cube", spot, "{}"), owner);
    Check(r is PlotAccepted && saved == 1 && w.Spawned == 1, "building publishes PlotObjectSaved and streaming spawns it");
}
{
    var s = NewStore(); var host = new WorldPlotHost(s, new FakeWorld(), new FakeAudit());
    var counter = host.AddModule(c => new CountingModule(c));
    await Task.WhenAll(Enumerable.Range(0, 8).Select(i =>
        host.ExecuteAsync(new BuyPlot("p1"), owner).AsTask()));
    Check(counter.Starts == 1 && counter.Completed == 8, "custom module starts once and sees every completed command");
    var late = false;
    try { host.AddModule(c => new CountingModule(c)); } catch (InvalidOperationException) { late = true; }
    Check(late, "AddModule after start throws");
}
{
    var s = NewStore(); var host = new WorldPlotHost(s, new ThrowingWorld(), new FakeAudit());
    Type? failedType = null;
    host.Events.HandlerFailed += (t, _) => failedType = t;
    var r = await host.ExecuteAsync(new PlacePlotObject("p1", "o1", "Cube", spot, "{}"), owner);
    Check(r is PlotAccepted && failedType == typeof(PlotObjectSaved), "a failing subscriber is reported but the command still succeeds");
}
{
    var bus = new PlotEventBus(); var n = 0;
    var d = bus.Subscribe<PlotObjectRemoved>((e, t) => { n++; return ValueTask.CompletedTask; });
    await bus.PublishAsync(new PlotObjectRemoved("p1", "o1"));
    d.Dispose();
    await bus.PublishAsync(new PlotObjectRemoved("p1", "o1"));
    Check(n == 1, "disposed subscription stops receiving events");
}
{
    var s = NewStore(); var log = new PlotActivityLog(); var host = new WorldPlotHost(s, new FakeWorld(), log);
    await host.ExecuteAsync(new PlacePlotObject("p1", "o1", "Cube", spot, "{}"), owner);
    var view = await host.Monitor.GetViewAsync("p1");
    Check(log.Recent("p1").Count == 1 && view is { Plot.PlotId: "p1" }, "monitor module records activity and builds the plot view");
}

// 17. Dynamic admin editor: live on/off switches and limits.
{
    var s = NewStore(); var host = new WorldPlotHost(s, new FakeWorld(), new FakeAudit());
    var denied = await host.Admin.SetModuleEnabledAsync("Building", false, owner);
    var unknown = await host.Admin.SetModuleEnabledAsync("Nope", false, admin);
    var self = await host.Admin.SetModuleEnabledAsync("Admin", false, admin);
    Check(denied is PlotRejected { Reason: PlotFailure.AdminRequired }, "only admins may switch modules");
    Check(unknown is PlotRejected { Reason: PlotFailure.InvalidRequest } && self is PlotRejected { Reason: PlotFailure.InvalidRequest }, "unknown module and self-disable are refused");

    PlotSettingsChanged? seen = null;
    using var sub = host.Events.Subscribe<PlotSettingsChanged>((e, t) => { seen = e; return ValueTask.CompletedTask; });
    var off = await host.Admin.SetModuleEnabledAsync("Building", false, admin);
    var blocked = await host.ExecuteAsync(new PlacePlotObject("p1", "o1", "Cube", spot, "{}"), owner);
    Check(off is PlotAccepted && blocked is PlotRejected { Reason: PlotFailure.Unavailable }, "a switched-off module refuses its commands at once");
    Check(seen is { What: "Building disabled" } && seen.State.Modules.Any(m => m.Name == "Building" && !m.Enabled), "switching announces PlotSettingsChanged with the new state");
    await host.Admin.SetModuleEnabledAsync("Building", true, admin);
    var back = await host.ExecuteAsync(new PlacePlotObject("p1", "o1", "Cube", spot, "{}"), owner);
    Check(back is PlotAccepted, "switching it on again restores it with no restart");
}
{
    var s = NewStore(); var host = new WorldPlotHost(s, new FakeWorld(), new FakeAudit());
    var big = new string('x', 600);
    var before = await host.ExecuteAsync(new PlacePlotObject("p1", "o1", "Cube", spot, big), owner);
    var low = await host.Admin.SetMaxJsonBytesAsync(300, admin);
    var after = await host.ExecuteAsync(new PlacePlotObject("p1", "o2", "Cube", spot, big), owner);
    var bad = await host.Admin.SetMaxJsonBytesAsync(5, admin);
    Check(before is PlotAccepted && low is PlotAccepted && after is PlotRejected { Reason: PlotFailure.PayloadTooLarge }, "lowering the data limit takes effect on the next command");
    Check(bad is PlotRejected { Reason: PlotFailure.InvalidRequest }, "a limit outside the allowed range is refused");
}
{
    var path = Path.Combine(Path.GetTempPath(), "plot-settings-" + Guid.NewGuid().ToString("N") + ".json");
    try
    {
        var h1 = new WorldPlotHost(NewStore(), new FakeWorld(), new FakeAudit());
        await h1.Admin.SetModuleEnabledAsync("Dungeons", false, admin);
        await h1.Admin.SetMaxJsonBytesAsync(2048, admin);
        await h1.Admin.SaveAsync(path);
        var h2 = new WorldPlotHost(NewStore(), new FakeWorld(), new FakeAudit());
        var loaded = await h2.Admin.LoadAsync(path);
        var st = h2.Admin.GetState();
        Check(loaded && st.MaxJsonBytes == 2048 && st.Modules.Any(m => m.Name == "Dungeons" && !m.Enabled), "settings survive save and load");
        Check(!await h2.Admin.LoadAsync(path + ".missing"), "loading a missing file is a clean false");
    }
    finally { File.Delete(path); }
}

// 18. Module names and the command-to-module map stay in sync with the host.
{
    var host = new WorldPlotHost(NewStore(), new FakeWorld(), new FakeAudit());
    Check(host.Modules.Select(m => m.Name).SequenceEqual(PlotModuleNames.All), "PlotModuleNames.All matches the host's modules");
    Check(PlotModuleNames.For(new RequestGateEntry("p1")) == "Gates" && PlotModuleNames.For(new BuyPlot("p1")) == "Ownership" && PlotModuleNames.For(new RefreshPlotChunk("s", 0, 0)) == "Streaming",
        "commands map to their module");
    var settings = new PlotSettings();
    foreach (var n in PlotModuleNames.All) settings.Register(n);
    settings.SetEnabled("Ownership", false);
    Check(!settings.IsEnabled(PlotModuleNames.For(new BuyPlot("p1"))) && settings.IsEnabled(PlotModuleNames.For(new PlacePlotObject("p1", "o", "c", spot, "{}"))),
        "settings used on their own (no host) switch only the named module");
}

// 19. Admin panel logic (renderer-independent): rows out, actions in.
{
    var settings = new PlotSettings();
    foreach (var n in PlotModuleNames.All) settings.Register(n);
    var log = new PlotActivityLog();
    var ui = new PlotAdminController(settings, log);
    var changed = 0; ui.SettingsChanged += () => changed++;
    // Union values wrap their case, so unwrap with 'is' patterns (OfType would not see through the union).
    static List<ModuleRow> ModulesOf(IEnumerable<PlotAdminRow> rows) { var l = new List<ModuleRow>(); foreach (var r in rows) if (r is ModuleRow m) l.Add(m); return l; }
    static List<FeedRow> FeedsOf(IEnumerable<PlotAdminRow> rows) { var l = new List<FeedRow>(); foreach (var r in rows) if (r is FeedRow f) l.Add(f); return l; }

    var rowsPlayer = ui.BuildRows(isAdmin: false);
    Check(ModulesOf(rowsPlayer).All(m => !m.Editable) && ModulesOf(rowsPlayer).Count() == 7, "players see 7 modules, none editable");
    Check(!ModulesOf(rowsPlayer).Any(m => m.Name is "Admin" or "Monitor"), "Admin and Monitor are not listed as switchable");

    var denied = ui.Apply(new ToggleModule("Building", false), owner);
    Check(denied is PlotRejected { Reason: PlotFailure.AdminRequired } && settings.IsEnabled("Building") && changed == 0, "non-admin action is refused and changes nothing");

    var off = ui.Apply(new ToggleModule("Building", false), admin);
    var rowsAdmin = ui.BuildRows(isAdmin: true);
    Check(off is PlotAccepted && changed == 1 && ModulesOf(rowsAdmin).Single(m => m.Name == "Building") is { Enabled: false, Editable: true }, "toggle updates settings and the next rows");

    Check(ui.Apply(new ToggleModule("Admin", false), admin) is PlotRejected && ui.Apply(new ToggleModule("Nope", false), admin) is PlotRejected, "protected and unknown modules are refused");
    Check(ui.Apply(new ApplyDataLimit(5), admin) is PlotRejected && ui.Apply(new ApplyDataLimit(4096), admin) is PlotAccepted && settings.MaxJsonBytes == 4096, "limit is range-checked and applied");

    await log.WriteAsync(admin, new BuyPlot("p1"), PlotOutcome.Reject(PlotFailure.Forbidden, "no"));
    var feed = FeedsOf(ui.BuildRows(true));
    Check(feed.Count == 1 && !feed[0].Ok && feed[0].Text.Contains("BuyPlot"), "activity shows up as feed rows");

    var reset = ui.Apply(new ResetPlotSettings(), admin);
    Check(reset is PlotAccepted && settings.IsEnabled("Building") && settings.MaxJsonBytes == new WorldPlotOptions().MaxJsonBytes, "reset restores modules and limit");
}

Console.WriteLine(failures == 0 ? "\nAll checks passed." : $"\n{failures} check(s) failed.");
return failures == 0 ? 0 : 1;

// ---- Fakes ---------------------------------------------------------------------------------

sealed class FakeStore(PlotSnapshot plot) : IWorldPlotStore
{
    public PlotSnapshot Plot = plot;
    public bool Throw;
    public TimeSpan Delay;
    public int MaxConcurrent;
    private int _running;
    private readonly List<PlotObjectData> _objects = new();

    private async ValueTask<WorldPlotResult> Run(Func<WorldPlotResult> work)
    {
        var now = Interlocked.Increment(ref _running);
        MaxConcurrent = Math.Max(MaxConcurrent, now);
        try
        {
            if (Throw) throw new InvalidOperationException("boom");
            if (Delay > TimeSpan.Zero) await Task.Delay(Delay);
            return work();
        }
        finally { Interlocked.Decrement(ref _running); }
    }

    public ValueTask<PlotSnapshot?> GetPlotAsync(string plotId, CancellationToken ct = default)
    {
        if (Throw) throw new InvalidOperationException("boom");
        return ValueTask.FromResult<PlotSnapshot?>(Plot with { ObjectCount = _objects.Count });
    }
    public ValueTask<IReadOnlyList<PlotObjectData>> GetPlotObjectsAsync(string plotId, CancellationToken ct = default) =>
        ValueTask.FromResult<IReadOnlyList<PlotObjectData>>(_objects.ToList());
    public ValueTask<bool> CanCollaborateBuildAsync(string plotId, string identity, CancellationToken ct = default) => ValueTask.FromResult(false);

    public ValueTask<WorldPlotResult> PurchaseAsync(string plotId, PlotActor actor, CancellationToken ct = default) =>
        Run(() => { if (Throw) throw new InvalidOperationException("boom"); return PlotOutcome.Ok("bought"); });
    public ValueTask<WorldPlotResult> UpsertObjectAsync(PlotObjectData item, long expectedRevision, PlotActor actor, CancellationToken ct = default) =>
        Run(() => { _objects.RemoveAll(o => o.ObjectId == item.ObjectId); _objects.Add(item); return PlotOutcome.Ok("saved", item.Revision); });
    public ValueTask<WorldPlotResult> DeleteObjectAsync(string plotId, string objectId, long rev, PlotActor actor, CancellationToken ct = default) =>
        Run(() => { _objects.RemoveAll(o => o.ObjectId == objectId); return PlotOutcome.Ok("deleted"); });
    public ValueTask<WorldPlotResult> InviteAsync(string plotId, string c, bool b, PlotActor actor, CancellationToken ct = default) => Run(() => PlotOutcome.Ok("invited"));
    public ValueTask<WorldPlotResult> RemoveCollaboratorAsync(string plotId, string c, PlotActor actor, CancellationToken ct = default) => Run(() => PlotOutcome.Ok("removed"));
    public ValueTask<WorldPlotResult> SaveBlueprintAsync(string plotId, string n, PlotActor actor, CancellationToken ct = default) => Run(() => PlotOutcome.Ok("saved"));
    public ValueTask<WorldPlotResult> LoadBlueprintAsync(string plotId, string id, PlotActor actor, CancellationToken ct = default) => Run(() => PlotOutcome.Ok("loaded"));
    public ValueTask<WorldPlotResult> SetForSaleAsync(string plotId, bool v, PlotActor actor, CancellationToken ct = default) => Run(() => { Plot = Plot with { IsForSale = v }; return PlotOutcome.Ok("ok"); });
    public ValueTask<WorldPlotResult> SetLockedAsync(string plotId, bool v, PlotActor actor, CancellationToken ct = default) => Run(() => { Plot = Plot with { IsLocked = v }; return PlotOutcome.Ok("ok"); });
    public ValueTask<WorldPlotResult> SetPriceAsync(string plotId, long v, PlotActor actor, CancellationToken ct = default) => Run(() => { Plot = Plot with { Price = v }; return PlotOutcome.Ok("ok"); });
    public ValueTask<WorldPlotResult> SetBoundsAsync(string plotId, PlotBounds b, PlotActor actor, CancellationToken ct = default) => Run(() => { Plot = Plot with { Bounds = b }; return PlotOutcome.Ok("ok"); });
    public ValueTask<WorldPlotResult> RollbackAsync(string plotId, long t, PlotActor actor, CancellationToken ct = default) => Run(() => PlotOutcome.Ok("rolled back"));
}

sealed class FakeWorld : IWorldPlotWorld
{
    public int Spawned;
    public ValueTask SpawnOrUpdateAsync(PlotObjectData item, CancellationToken ct = default) { Spawned++; return ValueTask.CompletedTask; }
    public ValueTask RemoveAsync(string objectId, CancellationToken ct = default) => ValueTask.CompletedTask;
    public ValueTask<IReadOnlyList<PlotObjectData>> CapturePlotAsync(string plotId, CancellationToken ct = default) => ValueTask.FromResult<IReadOnlyList<PlotObjectData>>([]);
    public ValueTask ApplyBlueprintAsync(string plotId, string blueprintId, CancellationToken ct = default) => ValueTask.CompletedTask;
    public ValueTask RefreshChunkAsync(string sceneId, int x, int z, CancellationToken ct = default) => ValueTask.CompletedTask;
}

sealed class FakeAudit : IWorldPlotAdminAudit
{
    public ValueTask WriteAsync(PlotActor actor, WorldPlotCommand command, WorldPlotResult result, CancellationToken ct = default) => ValueTask.CompletedTask;
}

sealed class FakePort : IPlotReducerPort
{
    public List<string> Calls = new();
    public ReducerCall Next = ReducerCall.Ok();
    private ValueTask<ReducerCall> Log(string call) { Calls.Add(call); return ValueTask.FromResult(Next); }

    public ValueTask<ReducerCall> CreatePlotAsync(string plotId, string sceneId, PlotBounds b, ulong price, uint max, CancellationToken ct) => Log($"create {plotId}");
    public ValueTask<ReducerCall> PurchaseAsync(string plotId, CancellationToken ct) => Log($"purchase {plotId}");
    public ValueTask<ReducerCall> UpsertObjectAsync(PlotObjectData i, ulong expected, CancellationToken ct) => Log($"upsert {i.PlotId} {i.ObjectId} expected={expected}");
    public ValueTask<ReducerCall> DeleteObjectAsync(string plotId, string objectId, ulong expected, CancellationToken ct) => Log($"delete {plotId} {objectId} expected={expected}");
    public ValueTask<ReducerCall> InviteAsync(string plotId, string id, bool canBuild, CancellationToken ct) => Log($"invite {plotId} {id}");
    public ValueTask<ReducerCall> RemoveCollaboratorAsync(string plotId, string id, CancellationToken ct) => Log($"uninvite {plotId} {id}");
    public ValueTask<ReducerCall> SetSaleAsync(string plotId, bool sale, ulong price, CancellationToken ct) => Log($"sale {plotId} sale={sale} price={price}");
    public ValueTask<ReducerCall> AdminSetPlotAsync(string plotId, bool sale, bool locked, ulong price, CancellationToken ct) => Log($"admin {plotId} sale={sale} locked={locked} price={price}");
    public ValueTask<ReducerCall> AwardTownExperienceAsync(string plotId, uint amount, CancellationToken ct) => Log($"xp {plotId} {amount}");
    public ValueTask<ReducerCall> DamageTownBuildingAsync(string plotId, uint damage, string source, CancellationToken ct) => Log($"damage {plotId} {damage}");
    public ValueTask<ReducerCall> PlaceTownBidAsync(string listingId, ulong amount, CancellationToken ct) => Log($"bid {listingId} {amount}");
    public ValueTask<ReducerCall> SeedNpcBuyersAsync(CancellationToken ct) => Log("seed");
    public ValueTask<ReducerCall> RunNpcAuctionAsync(string listingId, CancellationToken ct) => Log($"npc {listingId}");
    public ValueTask<ReducerCall> SettleAuctionAsync(string listingId, CancellationToken ct) => Log($"settle {listingId}");
    public ValueTask<ReducerCall> ProcessAuctionTickAsync(CancellationToken ct) => Log("tick");
    public ValueTask<ReducerCall> ConfigureGateMonitorAsync(string plotId, bool enabled, CancellationToken ct) => Log($"gate {plotId} enabled={enabled}");
    public ValueTask<ReducerCall> UpsertGateRuleAsync(string plotId, string ruleId, string subject, string match, string effect, string message, bool enabled, CancellationToken ct) => Log($"rule {plotId} {ruleId} {subject}={match} effect={effect}");
    public ValueTask<ReducerCall> DeleteGateRuleAsync(string plotId, string ruleId, CancellationToken ct) => Log($"delrule {plotId} {ruleId}");
    public ValueTask<ReducerCall> RequestGateEntryAsync(string plotId, CancellationToken ct) => Log($"enter {plotId}");
    public ValueTask<ReducerCall> ConfigureDungeonAsync(string plotId, bool enabled, string type, string difficulty, uint party, CancellationToken ct) => Log($"dungeon {plotId} {type} {difficulty} {party}");
    public ValueTask<ReducerCall> RequestDungeonInstanceAsync(string plotId, string requestId, CancellationToken ct) => Log($"instance {plotId} {requestId}");
}

sealed class FakeCache : IPlotCacheReader
{
    public PlotSnapshot Plot = new("p1", "owner", "scene", new PlotBounds(0, 0, 0, 10, 10, 10), 100, false, false, 5, 0, 1);
    public List<PlotObjectData> Objects = new();
    public PlotSnapshot? GetPlot(string plotId) => plotId == Plot.PlotId ? Plot : null;
    public IReadOnlyList<PlotObjectData> GetObjects(string plotId) => Objects.Where(o => o.PlotId == plotId).ToList();
    public bool CanCollaborateBuild(string plotId, string identity) => false;
    public GateMonitorSnapshot? Gate;
    public GateMonitorSnapshot? GetGateMonitor(string plotId) => Gate;
    public DungeonConfigData? GetDungeon(string plotId) => null;
    public IReadOnlyList<DungeonRequestData> GetDungeonRequests(string plotId) => [];
}

sealed class ThrowingWorld : IWorldPlotWorld
{
    public ValueTask SpawnOrUpdateAsync(PlotObjectData item, CancellationToken ct = default) => throw new InvalidOperationException("world down");
    public ValueTask RemoveAsync(string objectId, CancellationToken ct = default) => throw new InvalidOperationException("world down");
    public ValueTask<IReadOnlyList<PlotObjectData>> CapturePlotAsync(string plotId, CancellationToken ct = default) => ValueTask.FromResult<IReadOnlyList<PlotObjectData>>([]);
    public ValueTask ApplyBlueprintAsync(string plotId, string blueprintId, CancellationToken ct = default) => ValueTask.CompletedTask;
    public ValueTask RefreshChunkAsync(string sceneId, int x, int z, CancellationToken ct = default) => ValueTask.CompletedTask;
}

sealed class CountingModule(PlotModuleContext ctx) : PlotModule(ctx)
{
    public int Starts, Completed;
    public override string Name => "Counting";
    public override ValueTask StartAsync(CancellationToken ct)
    {
        Interlocked.Increment(ref Starts);
        Ctx.Events.Subscribe<PlotCommandCompleted>((e, t) => { Interlocked.Increment(ref Completed); return ValueTask.CompletedTask; });
        return ValueTask.CompletedTask;
    }
}
