using RiftWorld.WorldPlots;
using RiftWorld.WorldPlots.Client;
using SpacetimeDB;
using SpacetimeDB.Types;

// Live test of the WorldPlotHost against a real SpacetimeDB.
//   dotnet run --project LiveTest                         read-only: connect, list plots, show monitor views
//   dotnet run --project LiveTest -- --plot plot-1 --write   also places and deletes one test object, requests gate entry
// Options: --uri <url> --db <name> --token <file> (reuse a saved login token)

string Arg(string name, string fallback)
{
    var i = Array.IndexOf(args, name);
    return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
}
var uri = Arg("--uri", "https://maincloud.spacetimedb.com");
var db = Arg("--db", "my-spacetime-app-xch90");
var plotId = Arg("--plot", "");
var tokenFile = Arg("--token", "");
var write = args.Contains("--write");

Console.WriteLine($"Connecting to {uri}  database {db}");
var connected = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
var subscribed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

var builder = DbConnection.Builder().WithUri(uri).WithDatabaseName(db);
if (tokenFile.Length > 0 && File.Exists(tokenFile)) builder = builder.WithToken(File.ReadAllText(tokenFile).Trim());

DbConnection conn = builder
    .OnConnect((c, id, tok) =>
    {
        connected.TrySetResult(id.ToString());
        c.SubscriptionBuilder()
            .OnApplied(_ => subscribed.TrySetResult())
            .OnError((_, e) => subscribed.TrySetException(e))
            .SubscribeToAllTables();
    })
    .OnConnectError((e, _) => connected.TrySetException(e))
    .Build();

using var stop = new CancellationTokenSource();
var pump = Task.Run(async () => { while (!stop.IsCancellationRequested) { conn.FrameTick(); await Task.Delay(15); } });

try
{
    var id = await connected.Task.WaitAsync(TimeSpan.FromSeconds(20));
    Console.WriteLine($"PASS  connected, identity {id}");
    await subscribed.Task.WaitAsync(TimeSpan.FromSeconds(30));
    Console.WriteLine("PASS  subscription applied");
}
catch (Exception ex)
{
    Console.WriteLine($"FAIL  could not connect or subscribe: {ex.Message}");
    stop.Cancel(); await pump;
    return 1;
}

var failures = 0;
void Check(bool ok, string name) { Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {name}"); if (!ok) failures++; }

var (processor, store, log) = WorldPlotClient.CreateWithMonitor(conn, new NullWorld());
var host = processor.Host;
var me = WorldPlotClient.ActorFor(conn);
log.Recorded += a => Console.WriteLine("  feed: " + a);
Console.WriteLine("Modules: " + string.Join(", ", host.Modules.Select(m => m.Name)));

var parcels = conn.Db.WorldPlotParcel.Iter().Select(p => p.PlotId).OrderBy(x => x).ToList();
Console.WriteLine($"Plots on the server: {parcels.Count}");
foreach (var p in parcels.Take(10))
{
    var v = store.GetMonitorView(p);
    Console.WriteLine($"  {p}: owner={(v?.Plot.OwnerId is { Length: > 0 } o ? o[..Math.Min(8, o.Length)] : "none")} objects={v?.Plot.ObjectCount} locked={v?.Plot.IsLocked} gate={(v?.Gate is null ? "none" : (v.Gate.Enabled ? "on" : "off") + ", " + v.Gate.Rules.Count + " rules")} dungeon={(v?.Dungeon is null ? "none" : v.Dungeon.DungeonType)}");
}
if (parcels.Count > 10) Console.WriteLine($"  ... and {parcels.Count - 10} more");

// Read-only probe through the host: an unknown plot must come back as NotFound, not a crash.
var unknown = await host.ExecuteAsync(new RequestGateEntry("no-such-plot-" + Guid.NewGuid().ToString("N")[..6]), me);
Check(unknown is PlotRejected { Reason: PlotFailure.NotFound }, "unknown plot is rejected as NotFound");

if (write)
{
    if (plotId.Length == 0 || store.GetMonitorView(plotId) is not { } view)
    {
        Console.WriteLine("FAIL  --write needs --plot <id> of an existing plot");
        failures++;
    }
    else
    {
        var b = view.Plot.Bounds;
        var spot = new PlotTransform((b.MinX + b.MaxX) / 2, (b.MinY + b.MaxY) / 2, (b.MinZ + b.MaxZ) / 2, 0, 0, 0, 1, 1, 1);
        var objectId = "livetest-" + Guid.NewGuid().ToString("N")[..8];
        Console.WriteLine($"Write test on {plotId}, object {objectId} (it is deleted again afterwards)");

        var entry = await host.ExecuteAsync(new RequestGateEntry(plotId), me);
        Console.WriteLine("  gate entry: " + entry.Describe());
        Check(entry is not PlotFaulted, "gate entry request did not fault");

        var placed = await host.ExecuteAsync(new PlacePlotObject(plotId, objectId, "Cube", spot, "{}"), me);
        Console.WriteLine("  place: " + placed.Describe());
        if (placed is PlotAccepted)
        {
            Check(true, "place accepted by the server");
            await Task.Delay(1000); // let the cache see the new row
            var obj = (await processor.Host.Context.Store.GetPlotObjectsAsync(plotId)).FirstOrDefault(o => o.ObjectId == objectId);
            Check(obj is not null, "object appears in the local cache");
            var del = await host.ExecuteAsync(new DeletePlotObject(plotId, objectId, obj?.Revision ?? 0), me);
            Console.WriteLine("  delete: " + del.Describe());
            Check(del is PlotAccepted, "test object deleted again");
        }
        else
        {
            Console.WriteLine("  (not accepted: expected if this login does not own or may not build on the plot)");
            Check(placed is PlotRejected, "server answered with a clean rejection, not a fault");
        }
    }
}

Console.WriteLine();
Console.WriteLine("Activity feed:");
foreach (var a in log.Recent(null, 20)) Console.WriteLine("  " + a);

stop.Cancel(); await pump;
conn.Disconnect();
Console.WriteLine(failures == 0 ? "\nLive test finished: no failures." : $"\nLive test finished: {failures} failure(s).");
return failures == 0 ? 0 : 1;

sealed class NullWorld : IWorldPlotWorld
{
    public ValueTask SpawnOrUpdateAsync(PlotObjectData item, CancellationToken ct = default) => ValueTask.CompletedTask;
    public ValueTask RemoveAsync(string objectId, CancellationToken ct = default) => ValueTask.CompletedTask;
    public ValueTask<IReadOnlyList<PlotObjectData>> CapturePlotAsync(string plotId, CancellationToken ct = default) => ValueTask.FromResult<IReadOnlyList<PlotObjectData>>([]);
    public ValueTask ApplyBlueprintAsync(string plotId, string blueprintId, CancellationToken ct = default) => ValueTask.CompletedTask;
    public ValueTask RefreshChunkAsync(string sceneId, int x, int z, CancellationToken ct = default) => ValueTask.CompletedTask;
}
