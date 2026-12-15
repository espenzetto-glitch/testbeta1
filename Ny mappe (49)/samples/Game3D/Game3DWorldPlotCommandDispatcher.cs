using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RiftWorld.Net;
using RiftWorld.WorldPlots;
using RiftWorldAdmin = Game3D.RiftWorldAdminSession;
using SpacetimeDB;
using SpacetimeDB.Types;
using SharpEngine.Graphics3D;
using SharpEngine.Graphics3D.Editor;
using RiftWorld.WorldPlots.Runtime;

namespace Game3D;

/// <summary>
/// Game3D adapter for the repository's existing C# 15 WorldPlotCommand union.
/// It submits to the existing generated SpacetimeDB connection(s) and uses the
/// existing SharpEngine scene editor/WorldLayout/BuildSettings APIs. It never
/// creates a new network connection or replaces WorldStreamer.
/// </summary>
public sealed class Game3DWorldPlotCommandDispatcher : IWorldPlotCommandDispatcher<WorldPlotCommand>
{
    private readonly World _world;
    private readonly Func<string, DbConnection?> _resolveBuildConnection;

    public Game3DWorldPlotCommandDispatcher(World world, Func<string, DbConnection?> resolveBuildConnection)
    {
        _world = world ?? throw new ArgumentNullException(nameof(world));
        _resolveBuildConnection = resolveBuildConnection ?? throw new ArgumentNullException(nameof(resolveBuildConnection));
    }

    public ValueTask DispatchAsync(WorldPlotCommand command, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        switch (command)
        {
            case BuyPlot c:
            {
                NetClient net = NetClient.Current is { Ready: true, Conn: not null } current
                    ? current : throw new InvalidOperationException("The normal player SpacetimeDB connection is not ready.");
                net.Conn.Reducers.PurchaseWorldPlot(c.PlotId);
                break;
            }
            case CreatePlotParcel c:
                CreatePlotSceneAndParcel(c);
                break;
            case AdminConfigurePlot c:
            {
                RequireAdmin();
                AdminConnection().Reducers.AdminSetWorldPlot(c.PlotId, c.IsForSale, c.IsLocked, c.Price);
                break;
            }
            case UpsertPlotObject c:
            {
                DbConnection connection = _resolveBuildConnection(c.PlotId)
                    ?? throw new InvalidOperationException("You do not have build permission for this plot.");
                WorldPlotObject? existing = connection.Db.WorldPlotObject.Iter()
                    .FirstOrDefault(o => string.Equals(o.ObjectId, c.ObjectId, StringComparison.Ordinal));
                if (existing is not null && !string.Equals(existing.PlotId, c.PlotId, StringComparison.Ordinal))
                    throw new InvalidOperationException("That object ID belongs to a different plot.");
                if (existing is not null && existing.Revision != c.ExpectedRevision)
                    throw new InvalidOperationException("Object revision changed. Reload the object before saving it.");
                connection.Reducers.UpsertWorldPlotObject(
                    c.PlotId, c.ObjectId, c.PrefabId,
                    c.Transform.X, c.Transform.Y, c.Transform.Z,
                    c.Transform.RotX, c.Transform.RotY, c.Transform.RotZ,
                    c.Transform.ScaleX, c.Transform.ScaleY, c.Transform.ScaleZ,
                    string.IsNullOrWhiteSpace(c.JsonData) ? "{}" : c.JsonData,
                    c.ExpectedRevision);
                break;
            }
            case MovePlotObject c:
            {
                DbConnection connection = _resolveBuildConnection(c.PlotId)
                    ?? throw new InvalidOperationException("You do not have build permission for this plot.");
                if (c.ExpectedRevision < 0) throw new InvalidOperationException("Expected revision cannot be negative.");
                WorldPlotObject? existing = connection.Db.WorldPlotObject.Iter()
                    .FirstOrDefault(o => string.Equals(o.ObjectId, c.ObjectId, StringComparison.Ordinal) &&
                                         string.Equals(o.PlotId, c.PlotId, StringComparison.Ordinal));
                if (existing is null) throw new InvalidOperationException("The plot object no longer exists.");
                if (existing.Revision != (ulong)c.ExpectedRevision)
                    throw new InvalidOperationException("Object revision changed. Reload the object before moving it.");
                PlotTransform t = c.Transform;
                connection.Reducers.UpsertWorldPlotObject(
                    c.PlotId, c.ObjectId, existing.PrefabId,
                    t.X, t.Y, t.Z, t.RotX, t.RotY, t.RotZ,
                    t.ScaleX, t.ScaleY, t.ScaleZ, existing.JsonData, (ulong)c.ExpectedRevision);
                break;
            }
            case DeletePlotObject c:
            {
                DbConnection connection = _resolveBuildConnection(c.PlotId)
                    ?? throw new InvalidOperationException("You do not have build permission for this plot.");
                if (c.ExpectedRevision < 0) throw new InvalidOperationException("Expected revision cannot be negative.");
                connection.Reducers.DeleteWorldPlotObject(c.PlotId, c.ObjectId, (ulong)c.ExpectedRevision);
                break;
            }
            case SetPlotForSale c:
            {
                RequireAdmin();
                WorldPlotParcel plot = FindAdminPlot(c.PlotId);
                AdminConnection().Reducers.AdminSetWorldPlot(c.PlotId, c.IsForSale, plot.IsLocked, plot.Price);
                break;
            }
            case SetPlotLocked c:
            {
                RequireAdmin();
                WorldPlotParcel plot = FindAdminPlot(c.PlotId);
                AdminConnection().Reducers.AdminSetWorldPlot(c.PlotId, plot.IsForSale, c.IsLocked, plot.Price);
                break;
            }
            case SetPlotPrice c:
            {
                RequireAdmin();
                if (c.Price < 0) throw new InvalidOperationException("Plot price cannot be negative.");
                WorldPlotParcel plot = FindAdminPlot(c.PlotId);
                AdminConnection().Reducers.AdminSetWorldPlot(c.PlotId, plot.IsForSale, plot.IsLocked, (ulong)c.Price);
                break;
            }
            // RIFTWORLD_TOWN_AUCTION_DISPATCH_V1
            case AwardTownExperience c:
                RequireAdmin();
                TownAuctionReducerInvoker.Invoke(AdminConnection(), "AwardWorldPlotTownExperience", c.PlotId, c.Amount);
                break;
            case DamageTownBuilding c:
                RequireAdmin();
                TownAuctionReducerInvoker.Invoke(AdminConnection(), "DamageWorldPlotTownBuilding", c.PlotId, c.Damage, c.Source);
                break;
            case PlaceTownAuctionBid c:
            {
                NetClient bidder = NetClient.Current is { Ready: true, Conn: not null } current
                    ? current : throw new InvalidOperationException("The normal player SpacetimeDB connection is not ready.");
                TownAuctionReducerInvoker.Invoke(bidder.Conn!, "PlaceWorldPlotTownBid", c.ListingId, c.Amount);
                break;
            }
            case SeedTownNpcBuyers:
                RequireAdmin();
                TownAuctionReducerInvoker.Invoke(AdminConnection(), "SeedWorldPlotNpcBuyers");
                break;
            case RunTownNpcAuction c:
                RequireAdmin();
                TownAuctionReducerInvoker.Invoke(AdminConnection(), "RunWorldPlotTownNpcAuction", c.ListingId);
                break;
            case SettleTownAuction c:
                RequireAdmin();
                TownAuctionReducerInvoker.Invoke(AdminConnection(), "SettleExpiredWorldPlotTownAuction", c.ListingId);
                break;
            case ProcessTownAuctionTick:
                RequireAdmin();
                TownAuctionReducerInvoker.Invoke(AdminConnection(), "ProcessWorldPlotTownAuctionTick");
                break;            case OpenPlotScene c:
            {
                WorldPlotParcel plot = FindAdminPlot(c.PlotId);
                if (!string.Equals(plot.SceneId, c.SceneId, StringComparison.Ordinal))
                    throw new InvalidOperationException("The plot's database scene assignment changed. Refresh the plot list.");
                if (!SceneManager.Exists(c.SceneId))
                    throw new FileNotFoundException($"Plot scene '{c.SceneId}' is missing: {SceneManager.FileFor(c.SceneId)}");
                // This uses the editor's normal unsaved-changes confirmation path.
                AdminEditor.OpenSceneFromWorldPlots(_world, c.SceneId);
                break;
            }
            default:
                throw new NotSupportedException($"The Game3D reducer adapter does not expose '{command.GetType().Name}' yet. The union case and existing store-backed processor are preserved.");
        }

        return ValueTask.CompletedTask;
    }

    private void CreatePlotSceneAndParcel(CreatePlotParcel c)
    {
        RequireAdmin();
        if (string.IsNullOrWhiteSpace(c.PlotId)) throw new InvalidOperationException("Plot ID is required.");
        if (string.IsNullOrWhiteSpace(c.SceneName)) throw new InvalidOperationException("A plot scene name is required.");
        if (c.Price < 0 || c.MaxObjects == 0) throw new InvalidOperationException("Price must be non-negative and object limit must be positive.");
        if (c.Bounds.MinX >= c.Bounds.MaxX || c.Bounds.MinY >= c.Bounds.MaxY || c.Bounds.MinZ >= c.Bounds.MaxZ)
            throw new InvalidOperationException("Every minimum plot bound must be less than its maximum.");

        DbConnection admin = AdminConnection();
        if (admin.Db.WorldPlotParcel.Iter().Any(p => string.Equals(p.PlotId, c.PlotId, StringComparison.Ordinal)))
            throw new InvalidOperationException($"Plot '{c.PlotId}' already exists.");

        // CreateSceneFile writes a native SharpEngine scene and calls WorldLayout.Ensure,
        // which takes the next free world-map cell without moving existing scenes.
        string sceneName = SceneManager.CreateSceneFile(c.SceneName);
        // RIFTWORLD_PLOT_GATE_SCENE_CREATE_HOOK_V1
        // Create the physical gate in the plot's own JSON scene before the plot row is published.
        if (!WorldPlotGateSceneBuilder.EnsureGateForSceneFile(
            sceneName, c.PlotId,
            c.Bounds.MinX, c.Bounds.MinY, c.Bounds.MinZ,
            c.Bounds.MaxX, c.Bounds.MaxY, c.Bounds.MaxZ,
            SceneManager.CurrentName,
            out string gateSceneMessage,
            out _))
            throw new InvalidOperationException(gateSceneMessage);
        Console.WriteLine("[PLOT GATES] " + gateSceneMessage);        WorldLayout.Ensure(sceneName);

        // A streamed scene must be enabled in Build Settings. Keep all existing entries.
        if (!SceneManager.Config.Scenes.Any(s =>
                string.Equals(SceneManager.NameOf(s.Path), sceneName, StringComparison.OrdinalIgnoreCase)))
        {
            SceneManager.Config.Scenes.Add(new BuildScene
            {
                Path = SceneManager.BuildPathFor(sceneName),
                Enabled = true
            });
            SceneManager.SaveConfig();
        }

        // SceneId in WorldPlotParcel is the plot's own scene, not its former parent scene.
        // If the database request fails, the generated scene is left in place intentionally;
        // deleting scene files automatically could destroy work after a transient disconnect.
        admin.Reducers.CreateWorldPlot(
            c.PlotId, sceneName,
            c.Bounds.MinX, c.Bounds.MinY, c.Bounds.MinZ, c.Bounds.MaxX, c.Bounds.MaxY, c.Bounds.MaxZ,
            c.Price, c.MaxObjects);
    }

    private static void RequireAdmin()
    {
        if (!RiftWorldAdmin.CanAdmin)
            throw new InvalidOperationException("The existing RiftWorld admin connection is not authorized.");
    }

    private static DbConnection AdminConnection() =>
        RiftWorldAdmin.Connection ?? throw new InvalidOperationException("The existing RiftWorld admin connection is unavailable.");

    private static WorldPlotParcel FindAdminPlot(string plotId)
    {
        WorldPlotParcel? plot = AdminConnection().Db.WorldPlotParcel.Iter()
            .FirstOrDefault(p => string.Equals(p.PlotId, plotId, StringComparison.Ordinal));
        return plot ?? throw new InvalidOperationException($"Plot '{plotId}' was not found in the current subscription.");
    }
}
