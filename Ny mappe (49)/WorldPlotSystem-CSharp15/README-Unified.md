# WorldPlotUnified

One WorldPlot module that replaces `WorldPlotSystem` (25-case union) and `WorldPlotSystem-CSharp15` (18-case union), using C# 15 `union` types and async throughout.

> **Status:** `Core` and `Tests` were built and all checks passed on your machine (before the store was added). The new `SpacetimePlotStore` (in `Core`) and its tests, and the whole `SpacetimeClient` project, have not been compiled by me: there is no .NET SDK in my environment. Build and run them first.

## What changed

| Before | After |
|---|---|
| Two parallel command unions, two processors, two sets of models | One `WorldPlotCommand` union (25 cases), one `WorldPlotProcessor` |
| Results as `WorldPlotExecution(bool, string code, ...)` with magic strings | `WorldPlotResult` union: `PlotAccepted` / `PlotRejected(PlotFailure, ...)` / `PlotFaulted` |
| Sync or mixed store calls | Everything is `ValueTask` + `CancellationToken` |
| Three access-check helpers | One `LoadAsync(plotId, Need.Exists/Build/Owner)` |
| Place and Upsert near-duplicate code | Both go through `WriteObjectAsync` |
| `WorldPlotRuntimeAdapter` forwarding to `IWorldPlotEngineApi` | Removed: implement `IWorldPlotWorld` directly on the engine side |

Async behaviour:
- Commands on the same plot run one at a time (per-plot gate); different plots run in parallel.
- Exceptions become `PlotFaulted`; cancellation is never swallowed.
- `ExecuteSequenceAsync` runs several commands and stops at the first failure.

Also fixed in the processor: transforms are checked for NaN, infinity and non-positive scale (the old code only checked position); bounds are validated; the `ulong` revision is cast with `checked`.

## Files

- `Core/` models, the command union, the result union, contracts, processor, `WorldPlotLegacy.cs` (bridge from the old `WorldPlotExecution`; delete when unused)
- `Admin/WorldPlotAdminService.cs` thin admin entry point
- `Tests/` 12 groups of checks with in-memory fakes; run `dotnet run --project Tests`
- `SpacetimeDB/` copied unchanged from `WorldPlotSystem-CSharp15`

## Applying it

1. Copy the `WorldPlotUnified` folder next to `Ny mappe (49)/WorldPlotSystem-CSharp15`.
2. `dotnet run --project WorldPlotUnified/Tests` (needs .NET 11 preview, as the rest of the project).
3. Point your store and engine code at `IWorldPlotStore` / `IWorldPlotWorld`. Wrap old store methods with `.ToResult()` while migrating.
4. When it works, move the two old `WorldPlotSystem*` folders out of the repo. Nothing else in the repo references their types.

## Not changed (still open)

- `SpacetimeDB/Lib.cs`: `PurchasePlot` still has no payment step, and lookups still scan whole tables. The processor does not fix server-side logic.
- The wallet and the town economy store are still interfaces with no implementation.
- The core game server module source is not in the repo.

## SpacetimeDB store (added)

- `Core/PlotClientPorts.cs`: two small interfaces, `IPlotReducerPort` (call a reducer, wait for the answer) and `IPlotCacheReader` (read the local tables).
- `Core/SpacetimePlotStore.cs`: implements `IWorldPlotStore` and `IWorldPlotTownEconomyStore` on top of those ports. Server error text becomes a typed `PlotFailure`.
- `Core/NoOpPlotAudit.cs`: the module writes its own audit rows.
- `SpacetimeClient/`: the only code that touches the generated bindings (`WorldStreamCSharpBindings`), with its own project file.
  - `GeneratedPlotReducers.cs` calls the generated reducers and waits for each answer (10 s timeout).
  - `GeneratedPlotCache.cs` reads `WorldPlotParcel`, `WorldPlotObject` and `WorldPlotCollaborator`.
  - `WorldPlotClient.cs` wires it together.

Usage:

```csharp
var plots = WorldPlotClient.Create(conn, myWorld);          // myWorld implements IWorldPlotWorld
var me = WorldPlotClient.ActorFor(conn, isAdmin: false);
var result = await plots.ExecuteAsync(new BuyPlot("plot-1"), me);
Console.WriteLine(result.Describe());
```

The store uses the live module's reducer names (`PurchaseWorldPlot`, `UpsertWorldPlotObject`, `SetWorldPlotSale`, `AdminSetWorldPlot` and so on), which differ from the `SpacetimeDB/Lib.cs` copy.
Answered with `NotSupported` because the module has no reducer for them: bounds changes, blueprints, rollback.

Also changed in `Core`: the store interface now receives the expected object revision on upsert; owner comparison ignores case and never matches an unowned parcel.

## Plot monitor (gate monitor, rules, dungeons, activity feed)

Six new cases in the `WorldPlotCommand` union (31 in total):

| Command | Who may use it | What it does |
|---|---|---|
| `ConfigureGateMonitor(plot, enabled)` | owner or admin | switch the gate monitor on or off |
| `UpsertGateRule(plot, ruleId, subjectType, matchValue, effect, message, enabled)` | owner or admin | add or change a rule; effect is `allow` or `deny` |
| `DeleteGateRule(plot, ruleId)` | owner or admin | remove a rule |
| `RequestGateEntry(plot)` | any player | ask the server to let you through the gate |
| `ConfigureDungeon(plot, enabled, type, difficulty, maxParty)` | owner or admin | dungeon settings for the plot |
| `RequestDungeonInstance(plot, requestId)` | any player | ask for a dungeon instance |

- `IWorldPlotGateStore` (in `Core`) is implemented by `SpacetimePlotStore`; the reducers used are `ConfigureWorldPlotGateMonitor`, `UpsertWorldPlotGateRule`, `DeleteWorldPlotGateRule`, `RequestWorldPlotGateEntry`, `ConfigureWorldPlotDungeon` and `RequestWorldPlotDungeonInstance`.
- `store.GetMonitorView(plotId)` returns the plot, its gate monitor with rules, the dungeon settings and the dungeon requests, read from the local cache.
- `PlotActivityLog` is the live feed: the last 200 commands and their outcomes, newest first, with a `Recorded` event.
- Rules are checked before sending: id of 1 to 64 characters, subject and match value required, effect `allow`/`deny`, text up to 200 characters. The server stays the authority.
- Whether `RequestGateEntry` lets the player through is decided by the server; "accepted" only means the request was received. Read the answer from the plot monitor view.

```csharp
var (processor, store, log) = WorldPlotClient.CreateWithMonitor(conn, myWorld);
log.Recorded += entry => Console.WriteLine(entry);
await processor.ExecuteAsync(new UpsertGateRule("plot-1", "r1", "item", "Warden's Relic", "deny", "No relics", true), me);
var view = store.GetMonitorView("plot-1");
```

## One main module, many async submodules (Core/Host)

`WorldPlotHost` is the single main module. It owns the `PlotEventBus`, one shared `PlotModuleContext` and the submodules,
and runs every `WorldPlotCommand` through one exhaustive switch (no default arm).

| Submodule | Handles | Reacts to |
|---|---|---|
| Ownership | buy, create parcel, configure, sale, lock, price, bounds | |
| Building | place, upsert, move, delete, blueprints, rollback | publishes PlotObjectSaved / Removed / BlueprintLoaded |
| Collaboration | invite, remove | |
| Gates | monitor on/off, rules, entry request | |
| Dungeons | configure, request instance | |
| TownEconomy | experience, damage, auctions | |
| Admin | `GetState`, `SetModuleEnabledAsync`, `SetMaxJsonBytesAsync`, `SaveAsync`/`LoadAsync` | publishes PlotSettingsChanged |
| Streaming | open scene, refresh chunk | the only module that touches the game world |
| Monitor | `GetViewAsync(plotId)` | PlotCommandCompleted -> activity feed / audit |

Rules: same plot runs one command at a time, different plots in parallel; modules never call each other, they publish
events; a failing event subscriber goes to `host.Events.HandlerFailed` and does not fail the command; modules start once,
lazily, on the first command. Add your own with `host.AddModule(ctx => new MyModule(ctx))` before the first command.
`WorldPlotProcessor` stays as a thin facade (`processor.Host`), so existing code and `WorldPlotClient` are unchanged.

### Dynamic admin editor (live settings)

`host.Admin` is what an admin panel talks to. Admins can switch any module on or off while the game runs (its commands then answer
`Unavailable` at once), change the object-data limit, and save/load the settings as JSON. Every change is announced on the bus as
`PlotSettingsChanged`. Gate rules, prices, locks and dungeons are edited with the normal commands, which already check admin rights.
