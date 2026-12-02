using SpacetimeDB;

// WorldPlots database subsystem. Add this source to the existing C# 15 module
// or compile it as a module assembly using the same SDK/compiler as that module.
// Reducers are intentionally scalar at the database boundary; the game uses
// the single WorldPlotCommand C# 15 union and maps each case to these reducers.
public static partial class Module
{
    [SpacetimeDB.Table(Accessor = "WorldPlotParcel", Public = true)]
    public partial struct WorldPlotParcel
    {
        [SpacetimeDB.PrimaryKey] public string PlotId;
        public string SceneId;
        public Identity Owner;
        public bool Owned;
        public float MinX, MinY, MinZ, MaxX, MaxY, MaxZ;
        public long Price;
        public bool IsLocked, IsForSale;
        public uint MaxObjects;
        public long Revision;
    }

    [SpacetimeDB.Table(Accessor = "WorldPlotObject", Public = true)]
    public partial struct WorldPlotObject
    {
        [SpacetimeDB.PrimaryKey] public string ObjectId;
        public string PlotId;
        public Identity Owner;
        public string PrefabId;
        public float X, Y, Z, RotX, RotY, RotZ, ScaleX, ScaleY, ScaleZ;
        public string JsonData;
        public long Revision;
    }

    [SpacetimeDB.Table(Accessor = "WorldPlotCollaborator", Public = true)]
    public partial struct WorldPlotCollaborator
    {
        [SpacetimeDB.PrimaryKey] public string CollaboratorKey;
        public string PlotId;
        public Identity Owner;
        public Identity Collaborator;
        public bool CanBuild;
    }

    [SpacetimeDB.Table(Accessor = "WorldPlotAdmin", Public = false)]
    public partial struct WorldPlotAdmin
    {
        [SpacetimeDB.PrimaryKey] public Identity Identity;
    }
    // Private singleton row holding the real module publisher/owner identity.
    [SpacetimeDB.Table(Accessor = "WorldPlotModuleOwner", Public = false)]
    public partial struct WorldPlotModuleOwner
    {
        [SpacetimeDB.PrimaryKey] public byte Id;
        public Identity OwnerIdentity;
    }

    [SpacetimeDB.Table(Accessor = "WorldPlotAudit", Public = true)]
    public partial struct WorldPlotAudit
    {
        [SpacetimeDB.PrimaryKey, SpacetimeDB.AutoInc] public ulong Id;
        public string PlotId;
        public Identity Actor;
        public string Action;
        public string Detail;
        public long Revision;
    }

    private static bool IsAdmin(ReducerContext ctx) =>
        ctx.Db.WorldPlotAdmin.Iter().Any(a => a.Identity == ctx.Sender);

    private static WorldPlotParcel? FindPlot(ReducerContext ctx, string plotId) =>
        ctx.Db.WorldPlotParcel.Iter().FirstOrDefault(p => p.PlotId == plotId) is var p && p.PlotId == plotId ? p : null;

    private static bool CanBuild(ReducerContext ctx, WorldPlotParcel plot)
    {
        if (IsAdmin(ctx) || (plot.Owned && plot.Owner == ctx.Sender)) return true;
        return ctx.Db.WorldPlotCollaborator.Iter().Any(c => c.PlotId == plot.PlotId && c.Collaborator == ctx.Sender && c.CanBuild);
    }

    private static void Audit(ReducerContext ctx, string plotId, string action, string detail, long revision) =>
        ctx.Db.WorldPlotAudit.Insert(new WorldPlotAudit { Id = 0, PlotId = plotId, Actor = ctx.Sender, Action = action, Detail = detail, Revision = revision });

    [SpacetimeDB.Reducer]
    public static void CreatePlot(ReducerContext ctx, string plotId, string sceneId,
        float minX, float minY, float minZ, float maxX, float maxY, float maxZ,
        long price, uint maxObjects)
    {
        if (!IsAdmin(ctx)) throw new Exception("Administrator permission required.");
        if (string.IsNullOrWhiteSpace(plotId) || string.IsNullOrWhiteSpace(sceneId)) throw new Exception("Plot and scene IDs are required.");
        if (minX >= maxX || minY >= maxY || minZ >= maxZ || price < 0 || maxObjects == 0) throw new Exception("Invalid plot configuration.");
        if (ctx.Db.WorldPlotParcel.Iter().Any(p => p.PlotId == plotId)) throw new Exception("Plot already exists.");
        ctx.Db.WorldPlotParcel.Insert(new WorldPlotParcel { PlotId = plotId, SceneId = sceneId, Owned = false, MinX = minX, MinY = minY, MinZ = minZ, MaxX = maxX, MaxY = maxY, MaxZ = maxZ, Price = price, IsLocked = false, IsForSale = true, MaxObjects = maxObjects, Revision = 1 });
        Audit(ctx, plotId, "plot_created", sceneId, 1);
    }

    [SpacetimeDB.Reducer]
    public static void PurchasePlot(ReducerContext ctx, string plotId)
    {
        var plot = FindPlot(ctx, plotId) ?? throw new Exception("Plot not found.");
        if (plot.Owned || !plot.IsForSale || plot.IsLocked) throw new Exception("Plot is not available for purchase.");
        // IMPORTANT: integrate your existing wallet debit here, in this same reducer
        // transaction, before setting Owned=true. Do not enable paid sales without it.
        plot.Owner = ctx.Sender; plot.Owned = true; plot.IsForSale = false; plot.Revision++;
        ctx.Db.WorldPlotParcel.Delete(plot); ctx.Db.WorldPlotParcel.Insert(plot);
        Audit(ctx, plotId, "purchased", "owner assigned", plot.Revision);
    }

    [SpacetimeDB.Reducer]
    public static void UpsertPlotObject(ReducerContext ctx, string plotId, string objectId, string prefabId,
        float x, float y, float z, float rotX, float rotY, float rotZ,
        float scaleX, float scaleY, float scaleZ, string jsonData, long expectedRevision)
    {
        var plot = FindPlot(ctx, plotId) ?? throw new Exception("Plot not found.");
        if (!CanBuild(ctx, plot) || plot.IsLocked) throw new Exception("Build permission denied.");
        if (x < plot.MinX || x > plot.MaxX || y < plot.MinY || y > plot.MaxY || z < plot.MinZ || z > plot.MaxZ) throw new Exception("Object is outside plot bounds.");
        if (jsonData.Length > 16384 || string.IsNullOrWhiteSpace(objectId) || string.IsNullOrWhiteSpace(prefabId)) throw new Exception("Invalid object payload.");
        var existing = ctx.Db.WorldPlotObject.Iter().FirstOrDefault(o => o.ObjectId == objectId);
        if (existing.ObjectId == objectId && existing.PlotId != plotId) throw new Exception("Object belongs to another plot.");
        var count = ctx.Db.WorldPlotObject.Iter().Count(o => o.PlotId == plotId);
        if (existing.ObjectId != objectId && count >= plot.MaxObjects) throw new Exception("Plot object limit reached.");
        if (existing.ObjectId == objectId && expectedRevision != existing.Revision) throw new Exception("Object revision conflict.");
        var nextRevision = plot.Revision + 1;
        if (existing.ObjectId == objectId) ctx.Db.WorldPlotObject.Delete(existing);
        ctx.Db.WorldPlotObject.Insert(new WorldPlotObject { ObjectId = objectId, PlotId = plotId, Owner = ctx.Sender, PrefabId = prefabId, X = x, Y = y, Z = z, RotX = rotX, RotY = rotY, RotZ = rotZ, ScaleX = scaleX, ScaleY = scaleY, ScaleZ = scaleZ, JsonData = jsonData, Revision = nextRevision });
        plot.Revision = nextRevision; ctx.Db.WorldPlotParcel.Delete(plot); ctx.Db.WorldPlotParcel.Insert(plot);
        Audit(ctx, plotId, "object_upserted", objectId, nextRevision);
    }

    [SpacetimeDB.Reducer]
    public static void DeletePlotObject(ReducerContext ctx, string plotId, string objectId, long expectedRevision)
    {
        var plot = FindPlot(ctx, plotId) ?? throw new Exception("Plot not found.");
        if (!CanBuild(ctx, plot) || plot.IsLocked) throw new Exception("Build permission denied.");
        var item = ctx.Db.WorldPlotObject.Iter().FirstOrDefault(o => o.ObjectId == objectId);
        if (item.ObjectId != objectId || item.PlotId != plotId) throw new Exception("Object not found.");
        if (item.Revision != expectedRevision) throw new Exception("Object revision conflict.");
        ctx.Db.WorldPlotObject.Delete(item); plot.Revision++;
        ctx.Db.WorldPlotParcel.Delete(plot); ctx.Db.WorldPlotParcel.Insert(plot);
        Audit(ctx, plotId, "object_deleted", objectId, plot.Revision);
    }

    [SpacetimeDB.Reducer]
    public static void InviteCollaborator(ReducerContext ctx, string plotId, Identity collaborator, bool canBuild)
    {
        var plot = FindPlot(ctx, plotId) ?? throw new Exception("Plot not found.");
        if (!IsAdmin(ctx) && (!plot.Owned || plot.Owner != ctx.Sender)) throw new Exception("Only owner or admin can invite.");
        var key = plotId + ":" + collaborator.ToString();
        var old = ctx.Db.WorldPlotCollaborator.Iter().FirstOrDefault(c => c.CollaboratorKey == key);
        if (old.CollaboratorKey == key) ctx.Db.WorldPlotCollaborator.Delete(old);
        ctx.Db.WorldPlotCollaborator.Insert(new WorldPlotCollaborator { CollaboratorKey = key, PlotId = plotId, Owner = plot.Owner, Collaborator = collaborator, CanBuild = canBuild });
        Audit(ctx, plotId, "collaborator_invited", collaborator.ToString(), plot.Revision);
    }

    [SpacetimeDB.Reducer]
    public static void RemoveCollaborator(ReducerContext ctx, string plotId, Identity collaborator)
    {
        var plot = FindPlot(ctx, plotId) ?? throw new Exception("Plot not found.");
        if (!IsAdmin(ctx) && (!plot.Owned || plot.Owner != ctx.Sender)) throw new Exception("Only owner or admin can remove collaborators.");
        var key = plotId + ":" + collaborator.ToString();
        var old = ctx.Db.WorldPlotCollaborator.Iter().FirstOrDefault(c => c.CollaboratorKey == key);
        if (old.CollaboratorKey == key) ctx.Db.WorldPlotCollaborator.Delete(old);
        Audit(ctx, plotId, "collaborator_removed", collaborator.ToString(), plot.Revision);
    }

    [SpacetimeDB.Reducer]
    public static void AdminSetPlot(ReducerContext ctx, string plotId, bool isForSale, bool isLocked, long price)
    {
        if (!IsAdmin(ctx)) throw new Exception("Administrator permission required.");
        if (price < 0) throw new Exception("Price cannot be negative.");
        var plot = FindPlot(ctx, plotId) ?? throw new Exception("Plot not found.");
        plot.IsForSale = isForSale; plot.IsLocked = isLocked; plot.Price = price; plot.Revision++;
        ctx.Db.WorldPlotParcel.Delete(plot); ctx.Db.WorldPlotParcel.Insert(plot);
        Audit(ctx, plotId, "admin_updated", $"sale={isForSale};locked={isLocked};price={price}", plot.Revision);
    }

    // On a new database SpacetimeDB supplies the publisher identity to Init.
    [SpacetimeDB.Reducer(SpacetimeDB.ReducerKind.Init)]
    public static void InitializeWorldPlotOwner(ReducerContext ctx)
    {
        if (!ctx.Db.WorldPlotModuleOwner.Iter().Any(o => o.Id == 0))
        {
            ctx.Db.WorldPlotModuleOwner.Insert(new WorldPlotModuleOwner
            {
                Id = 0,
                OwnerIdentity = ctx.Sender
            });
        }
    }
    [SpacetimeDB.Reducer]
    public static void SeedWorldPlotAdmin(ReducerContext ctx, Identity identity)
    {
        // Existing database migration: this database predates the private owner table.
        // Only the verified database publisher identity may create the first owner row.
        if (!ctx.Db.WorldPlotModuleOwner.Iter().Any(o => o.Id == 0))
        {
            if (!System.String.Equals(
                    ctx.Sender.ToString(),
                    "c2008cbaa3fae2378212f005d46fe4bc8bc83bc309760b37fa3fe93a61b886ca",
                    System.StringComparison.OrdinalIgnoreCase))
            {
                throw new System.Exception("Only the existing database owner can initialize WorldPlot administration.");
            }

            ctx.Db.WorldPlotModuleOwner.Insert(new WorldPlotModuleOwner
            {
                Id = 0,
                OwnerIdentity = ctx.Sender
            });
        }

        if (!ctx.Db.WorldPlotModuleOwner.Iter().Any(o => o.Id == 0 && o.OwnerIdentity == ctx.Sender))
            throw new System.Exception("Database owner only.");

        if (!ctx.Db.WorldPlotAdmin.Iter().Any(a => a.Identity == identity))
            ctx.Db.WorldPlotAdmin.Insert(new WorldPlotAdmin { Identity = identity });
    }
}
