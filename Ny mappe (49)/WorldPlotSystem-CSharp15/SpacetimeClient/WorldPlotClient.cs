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
    public static WorldPlotProcessor Create(DbConnection conn, IWorldPlotWorld world, TimeSpan? reducerTimeout = null)
    {
        var store = new SpacetimePlotStore(new GeneratedPlotReducers(conn, reducerTimeout), new GeneratedPlotCache(conn));
        return new WorldPlotProcessor(store, world, new NoOpPlotAudit(), town: store);
    }

    /// <summary>The acting player. The server decides real admin rights; IsAdmin only lets the client skip obvious refusals.</summary>
    public static PlotActor ActorFor(DbConnection conn, bool isAdmin = false) =>
        new((conn.Identity?.ToString() ?? "").ToLowerInvariant(), isAdmin);
}
