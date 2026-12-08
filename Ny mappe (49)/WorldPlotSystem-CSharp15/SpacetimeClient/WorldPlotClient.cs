using SpacetimeDB.Types;

namespace RiftWorld.WorldPlots.Client;

/// <summary>
/// One call that wires everything together for a connected client:
///   var plots = WorldPlotClient.Create(conn, myWorld);
///   var result = await plots.ExecuteAsync(new BuyPlot("plot-1"), WorldPlotClient.ActorFor(conn, isAdmin: false));
///   Console.WriteLine(result.Describe());
/// myWorld is your IWorldPlotWorld (the part that spawns and removes objects in the running game).
/// </summary>
public static class WorldPlotClient
{
    public static WorldPlotProcessor Create(DbConnection conn, IWorldPlotWorld world, TimeSpan? reducerTimeout = null) =>
        CreateWithMonitor(conn, world, reducerTimeout).Processor;

    /// <summary>
    /// Same as Create, plus the plot monitor: the store (for GetMonitorView and the gate reads)
    /// and a live activity log of every command and its outcome.
    ///   var (processor, store, log) = WorldPlotClient.CreateWithMonitor(conn, myWorld);
    ///   log.Recorded += entry => Console.WriteLine(entry);
    ///   var view = store.GetMonitorView("plot-1");
    /// </summary>
    public static (WorldPlotProcessor Processor, SpacetimePlotStore Store, PlotActivityLog Log) CreateWithMonitor(
        DbConnection conn, IWorldPlotWorld world, TimeSpan? reducerTimeout = null)
    {
        var store = new SpacetimePlotStore(new GeneratedPlotReducers(conn, reducerTimeout), new GeneratedPlotCache(conn));
        var log = new PlotActivityLog();
        return (new WorldPlotProcessor(store, world, log, town: store, gates: store), store, log);
    }

    /// <summary>The acting player. The server decides real admin rights; IsAdmin only lets the client skip obvious refusals.</summary>
    public static PlotActor ActorFor(DbConnection conn, bool isAdmin = false) =>
        new((conn.Identity?.ToString() ?? "").ToLowerInvariant(), isAdmin);
}
