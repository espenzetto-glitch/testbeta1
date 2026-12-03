// Additive WorldPlots subsystem for the existing RiftWorld SpacetimeDB root module.
// Keep this file beside Lib.cs, Mmo.cs, MmoSupport.cs and WorldStreamRootIntegration.cs.
// It deliberately does not replace or edit any existing source file.

using System;
using System.Linq;
using SpacetimeDB;

public static partial class Module
{
    [SpacetimeDB.Table(Accessor = "WorldPlotParcel", Public = true)]
    public partial struct WorldPlotParcel
    {
        [SpacetimeDB.PrimaryKey] public string PlotId;
        public string SceneId;
        public Identity Owner;
        public bool Owned;
        public float MinX;
        public float MinY;
        public float MinZ;
        public float MaxX;
        public float MaxY;
        public float MaxZ;
        public ulong Price;
        public bool IsLocked;
        public bool IsForSale;
        public uint MaxObjects;
        public ulong Revision;
    }

    [SpacetimeDB.Table(Accessor = "WorldPlotObject", Public = true)]
    public partial struct WorldPlotObject
    {
        [SpacetimeDB.PrimaryKey] public string ObjectId;
        public string PlotId;
        public Identity Owner;
        public string PrefabId;
        public float X;
        public float Y;
        public float Z;
        public float RotX;
        public float RotY;
        public float RotZ;
        public float ScaleX;
        public float ScaleY;
        public float ScaleZ;
        public string JsonData;
        public ulong Revision;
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

    // Private by default in practice; explicitly private so client subscriptions cannot
    // enumerate the administrator list. Only reducers use this table.
    [SpacetimeDB.Table(Accessor = "WorldPlotAdmin", Public = false)]
    public partial struct WorldPlotAdmin
    {
        [SpacetimeDB.PrimaryKey] public Identity Identity;
    }

    [SpacetimeDB.Table(Accessor = "WorldPlotAudit", Public = true)]
    public partial struct WorldPlotAudit
    {
        [SpacetimeDB.PrimaryKey, SpacetimeDB.AutoInc] public ulong Id;
        public string PlotId;
        public Identity Actor;
        public string Action;
        public string Detail;
        public ulong Revision;
    }

    private static bool IsWorldPlotAdmin(ReducerContext ctx)
    {
        return ctx.Db.WorldPlotAdmin.Identity.Find(ctx.Sender) is not null;
    }

    private static WorldPlotParcel? FindWorldPlot(ReducerContext ctx, string plotId)
    {
        return ctx.Db.WorldPlotParcel.PlotId.Find(plotId);
    }

    private static bool CanBuildWorldPlot(ReducerContext ctx, WorldPlotParcel plot)
    {
        if (IsWorldPlotAdmin(ctx))
            return true;

        if (plot.Owned && plot.Owner == ctx.Sender)
            return true;

        return ctx.Db.WorldPlotCollaborator.Iter().Any(c =>
            c.PlotId == plot.PlotId &&
            c.Collaborator == ctx.Sender &&
            c.CanBuild);
    }

    private static void WriteWorldPlotAudit(
        ReducerContext ctx,
        string plotId,
        string action,
        string detail,
        ulong revision)
    {
        ctx.Db.WorldPlotAudit.Insert(new WorldPlotAudit
        {
            Id = 0,
            PlotId = plotId,
            Actor = ctx.Sender,
            Action = action,
            Detail = detail,
            Revision = revision
        });
    }

    private static void ReplaceWorldPlot(ReducerContext ctx, WorldPlotParcel plot)
    {
        ctx.Db.WorldPlotParcel.Delete(plot);
        ctx.Db.WorldPlotParcel.Insert(plot);
    }

    private static bool IsFiniteWorldPlotVector(
        float x, float y, float z,
        float rotX, float rotY, float rotZ,
        float scaleX, float scaleY, float scaleZ)
    {
        return float.IsFinite(x) && float.IsFinite(y) && float.IsFinite(z) &&
               float.IsFinite(rotX) && float.IsFinite(rotY) && float.IsFinite(rotZ) &&
               float.IsFinite(scaleX) && float.IsFinite(scaleY) && float.IsFinite(scaleZ) &&
               scaleX > 0f && scaleY > 0f && scaleZ > 0f;
    }

    // Bootstrap is intentionally restricted to the database owner. Call it once
    // with the identity that should receive WorldPlots administrator permissions.
    [SpacetimeDB.Reducer]
    public static void SeedWorldPlotAdmin(ReducerContext ctx, Identity identity)
    {
        if (ctx.Sender != ctx.DatabaseIdentity)
            throw new Exception("Only the database owner can seed WorldPlots administrators.");

        if (ctx.Db.WorldPlotAdmin.Identity.Find(identity) is null)
        {
            ctx.Db.WorldPlotAdmin.Insert(new WorldPlotAdmin { Identity = identity });
        }
    }

    [SpacetimeDB.Reducer]
    public static void CreateWorldPlot(
        ReducerContext ctx,
        string plotId,
        string sceneId,
        float minX, float minY, float minZ,
        float maxX, float maxY, float maxZ,
        ulong price,
        uint maxObjects)
    {
        if (!IsWorldPlotAdmin(ctx))
            throw new Exception("WorldPlots administrator permission required.");

        if (string.IsNullOrWhiteSpace(plotId) || string.IsNullOrWhiteSpace(sceneId))
            throw new Exception("Plot ID and scene ID are required.");

        if (!float.IsFinite(minX) || !float.IsFinite(minY) || !float.IsFinite(minZ) ||
            !float.IsFinite(maxX) || !float.IsFinite(maxY) || !float.IsFinite(maxZ) ||
            minX >= maxX || minY >= maxY || minZ >= maxZ || maxObjects == 0)
            throw new Exception("Invalid plot bounds or object limit.");

        if (FindWorldPlot(ctx, plotId) is not null)
            throw new Exception("Plot already exists.");

        const ulong initialRevision = 1;
        ctx.Db.WorldPlotParcel.Insert(new WorldPlotParcel
        {
            PlotId = plotId,
            SceneId = sceneId,
            Owned = false,
            MinX = minX,
            MinY = minY,
            MinZ = minZ,
            MaxX = maxX,
            MaxY = maxY,
            MaxZ = maxZ,
            Price = price,
            IsLocked = false,
            IsForSale = true,
            MaxObjects = maxObjects,
            Revision = initialRevision
        });

        WriteWorldPlotAudit(ctx, plotId, "plot_created", sceneId, initialRevision);
    }

    // Gold deduction and parcel ownership are part of the SAME SpacetimeDB reducer
    // transaction. If any operation throws, SpacetimeDB rolls the entire reducer back.
    [SpacetimeDB.Reducer]
    public static void PurchaseWorldPlot(ReducerContext ctx, string plotId)
    {
        var plot = FindWorldPlot(ctx, plotId)
            ?? throw new Exception("Plot not found.");

        if (!plot.IsForSale || plot.IsLocked)
            throw new Exception("Plot is not available for purchase.");
        if (plot.Owned && plot.Owner == ctx.Sender)
            throw new Exception("You already own this plot.");

        var player = ctx.Db.PlayerCharacter.Identity.Find(ctx.Sender)
            ?? throw new Exception("Player character not found.");

        if (player.Gold < plot.Price)
            throw new Exception("Not enough Gold to purchase this plot.");

        // If this is a resale, credit the previous owner in this same transaction.
        // The overflow guard prevents a silent wallet wraparound.
        if (plot.Owned)
        {
            var seller = ctx.Db.PlayerCharacter.Identity.Find(plot.Owner)
                ?? throw new Exception("Previous owner's player character was not found; sale cancelled.");
            if (ulong.MaxValue - seller.Gold < plot.Price)
                throw new Exception("Previous owner's Gold balance cannot receive this payment.");

            seller.Gold += plot.Price;
            ctx.Db.PlayerCharacter.Identity.Update(seller);
        }

        player.Gold -= plot.Price;
        ctx.Db.PlayerCharacter.Identity.Update(player);

        if (plot.Owned)
        {
            var previousCollaborators = ctx.Db.WorldPlotCollaborator.Iter()
                .Where(c => c.PlotId == plotId)
                .ToList();
            foreach (var collaborator in previousCollaborators)
                ctx.Db.WorldPlotCollaborator.Delete(collaborator);
        }

        plot.Owner = ctx.Sender;
        plot.Owned = true;
        plot.IsForSale = false;
        plot.Revision++;
        ReplaceWorldPlot(ctx, plot);

        WriteWorldPlotAudit(ctx, plotId, "plot_purchased", "Gold debited; previous owner paid when applicable; ownership assigned", plot.Revision);
    }

    [SpacetimeDB.Reducer]
    public static void UpsertWorldPlotObject(
        ReducerContext ctx,
        string plotId,
        string objectId,
        string prefabId,
        float x, float y, float z,
        float rotX, float rotY, float rotZ,
        float scaleX, float scaleY, float scaleZ,
        string jsonData,
        ulong expectedRevision)
    {
        var plot = FindWorldPlot(ctx, plotId)
            ?? throw new Exception("Plot not found.");

        if (!CanBuildWorldPlot(ctx, plot) || (plot.IsLocked && !IsWorldPlotAdmin(ctx)))
            throw new Exception("Build permission denied or plot is locked.");

        if (string.IsNullOrWhiteSpace(objectId) || string.IsNullOrWhiteSpace(prefabId))
            throw new Exception("Object ID and prefab ID are required.");

        if (jsonData is null || jsonData.Length > 16384)
            throw new Exception("Object JSON payload is invalid or exceeds 16 KB.");

        if (!IsFiniteWorldPlotVector(x, y, z, rotX, rotY, rotZ, scaleX, scaleY, scaleZ))
            throw new Exception("Object transform contains invalid values.");

        if (x < plot.MinX || x > plot.MaxX ||
            y < plot.MinY || y > plot.MaxY ||
            z < plot.MinZ || z > plot.MaxZ)
            throw new Exception("Object position is outside plot bounds.");

        var existing = ctx.Db.WorldPlotObject.ObjectId.Find(objectId);
        ulong nextRevision;

        if (existing is { } current)
        {
            if (current.PlotId != plotId)
                throw new Exception("Object belongs to another plot.");
            if (current.Revision != expectedRevision)
                throw new Exception("Object revision conflict.");

            nextRevision = current.Revision + 1;
            ctx.Db.WorldPlotObject.Delete(current);
        }
        else
        {
            if (expectedRevision != 0)
                throw new Exception("New object must use expected revision zero.");
            if (ctx.Db.WorldPlotObject.Iter().Count(o => o.PlotId == plotId) >= plot.MaxObjects)
                throw new Exception("Plot object limit reached.");

            nextRevision = 1;
        }

        ctx.Db.WorldPlotObject.Insert(new WorldPlotObject
        {
            ObjectId = objectId,
            PlotId = plotId,
            Owner = ctx.Sender,
            PrefabId = prefabId,
            X = x,
            Y = y,
            Z = z,
            RotX = rotX,
            RotY = rotY,
            RotZ = rotZ,
            ScaleX = scaleX,
            ScaleY = scaleY,
            ScaleZ = scaleZ,
            JsonData = jsonData,
            Revision = nextRevision
        });

        plot.Revision++;
        ReplaceWorldPlot(ctx, plot);
        WriteWorldPlotAudit(ctx, plotId, "object_upserted", objectId, plot.Revision);

        // RIFTWORLD_TOWN_ECONOMY_UPSERT_REFRESH_V2
        RefreshWorldPlotTownState(ctx, plotId);
    }

    [SpacetimeDB.Reducer]
    public static void DeleteWorldPlotObject(
        ReducerContext ctx,
        string plotId,
        string objectId,
        ulong expectedRevision)
    {
        var plot = FindWorldPlot(ctx, plotId)
            ?? throw new Exception("Plot not found.");

        if (!CanBuildWorldPlot(ctx, plot) || (plot.IsLocked && !IsWorldPlotAdmin(ctx)))
            throw new Exception("Build permission denied or plot is locked.");

        var item = ctx.Db.WorldPlotObject.ObjectId.Find(objectId)
            ?? throw new Exception("Object not found.");

        if (item.PlotId != plotId)
            throw new Exception("Object does not belong to this plot.");
        if (item.Revision != expectedRevision)
            throw new Exception("Object revision conflict.");

        ctx.Db.WorldPlotObject.Delete(item);
        plot.Revision++;
        ReplaceWorldPlot(ctx, plot);
        WriteWorldPlotAudit(ctx, plotId, "object_deleted", objectId, plot.Revision);

        // RIFTWORLD_TOWN_ECONOMY_DELETE_REFRESH_V2
        RefreshWorldPlotTownState(ctx, plotId);
    }

    [SpacetimeDB.Reducer]
    public static void InviteWorldPlotCollaborator(
        ReducerContext ctx,
        string plotId,
        Identity collaborator,
        bool canBuild)
    {
        var plot = FindWorldPlot(ctx, plotId)
            ?? throw new Exception("Plot not found.");

        if (!IsWorldPlotAdmin(ctx) && (!plot.Owned || plot.Owner != ctx.Sender))
            throw new Exception("Only the plot owner or a WorldPlots administrator can invite collaborators.");
        if (plot.Owned && collaborator == plot.Owner)
            throw new Exception("The plot owner does not need a collaborator entry.");

        var key = plotId + ":" + collaborator.ToString();
        var old = ctx.Db.WorldPlotCollaborator.CollaboratorKey.Find(key);
        if (old is { } existing)
            ctx.Db.WorldPlotCollaborator.Delete(existing);

        ctx.Db.WorldPlotCollaborator.Insert(new WorldPlotCollaborator
        {
            CollaboratorKey = key,
            PlotId = plotId,
            Owner = plot.Owner,
            Collaborator = collaborator,
            CanBuild = canBuild
        });

        WriteWorldPlotAudit(ctx, plotId, "collaborator_invited", collaborator.ToString(), plot.Revision);
    }

    [SpacetimeDB.Reducer]
    public static void RemoveWorldPlotCollaborator(
        ReducerContext ctx,
        string plotId,
        Identity collaborator)
    {
        var plot = FindWorldPlot(ctx, plotId)
            ?? throw new Exception("Plot not found.");

        if (!IsWorldPlotAdmin(ctx) && (!plot.Owned || plot.Owner != ctx.Sender))
            throw new Exception("Only the plot owner or a WorldPlots administrator can remove collaborators.");

        var key = plotId + ":" + collaborator.ToString();
        var old = ctx.Db.WorldPlotCollaborator.CollaboratorKey.Find(key);
        if (old is { } existing)
            ctx.Db.WorldPlotCollaborator.Delete(existing);

        WriteWorldPlotAudit(ctx, plotId, "collaborator_removed", collaborator.ToString(), plot.Revision);
    }

    [SpacetimeDB.Reducer]
    public static void SetWorldPlotSale(
        ReducerContext ctx,
        string plotId,
        bool isForSale,
        ulong price)
    {
        var plot = FindWorldPlot(ctx, plotId)
            ?? throw new Exception("Plot not found.");

        if (!IsWorldPlotAdmin(ctx) && (!plot.Owned || plot.Owner != ctx.Sender))
            throw new Exception("Only the plot owner or a WorldPlots administrator can change sale settings.");

        plot.IsForSale = isForSale;
        plot.Price = price;
        plot.Revision++;
        ReplaceWorldPlot(ctx, plot);
        WriteWorldPlotAudit(ctx, plotId, "sale_settings_changed", "sale=" + isForSale + ";price=" + price, plot.Revision);
    }

    [SpacetimeDB.Reducer]
    public static void AdminSetWorldPlot(
        ReducerContext ctx,
        string plotId,
        bool isForSale,
        bool isLocked,
        ulong price)
    {
        if (!IsWorldPlotAdmin(ctx))
            throw new Exception("WorldPlots administrator permission required.");

        var plot = FindWorldPlot(ctx, plotId)
            ?? throw new Exception("Plot not found.");

        plot.IsForSale = isForSale;
        plot.IsLocked = isLocked;
        plot.Price = price;
        plot.Revision++;
        ReplaceWorldPlot(ctx, plot);
        WriteWorldPlotAudit(ctx, plotId, "admin_updated", "sale=" + isForSale + ";locked=" + isLocked + ";price=" + price, plot.Revision);
    }
}
