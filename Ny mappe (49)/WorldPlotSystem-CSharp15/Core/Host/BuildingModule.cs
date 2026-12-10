using System.Text;

namespace RiftWorld.WorldPlots;

/// <summary>
/// Placing, moving and deleting objects, blueprints and rollback.
/// It never touches the running world itself: after a successful write it publishes an event
/// (PlotObjectSaved, PlotObjectRemoved, PlotBlueprintLoaded) and the streaming module reacts.
/// </summary>
public sealed class BuildingModule(PlotModuleContext ctx) : PlotModule(ctx)
{
    public override string Name => "Building";

    public ValueTask<WorldPlotResult> PlaceAsync(PlacePlotObject c, PlotActor a, CancellationToken ct) =>
        WriteObjectAsync(c.PlotId, c.ObjectId, c.PrefabId, c.Transform, c.JsonData, null, a, ct);

    public ValueTask<WorldPlotResult> UpsertAsync(UpsertPlotObject c, PlotActor a, CancellationToken ct) =>
        WriteObjectAsync(c.PlotId, c.ObjectId, c.PrefabId, c.Transform, c.JsonData, checked((long)c.ExpectedRevision), a, ct);

    private async ValueTask<WorldPlotResult> WriteObjectAsync(
        string plotId, string objectId, string prefabId, PlotTransform transform, string? json,
        long? expectedRevision, PlotActor a, CancellationToken ct)
    {
        var (plot, denied) = await Ctx.Access.LoadAsync(plotId, PlotNeed.Build, a, ct);
        if (denied is not null) return denied;
        if (plot!.IsLocked) return PlotOutcome.Reject(PlotFailure.Locked, "This plot is locked.");
        if (string.IsNullOrWhiteSpace(objectId) || string.IsNullOrWhiteSpace(prefabId))
            return PlotOutcome.Reject(PlotFailure.InvalidRequest, "Object and prefab IDs are required.");
        if (!transform.IsValid)
            return PlotOutcome.Reject(PlotFailure.InvalidRequest, "Transform contains invalid numbers or a non-positive scale.");
        if (!plot.Bounds.Contains(transform))
            return PlotOutcome.Reject(PlotFailure.OutsideBounds, "Object transform is outside the parcel boundary.");
        if (Encoding.UTF8.GetByteCount(json ?? "") > Ctx.Settings.MaxJsonBytes)
            return PlotOutcome.Reject(PlotFailure.PayloadTooLarge, "Object data exceeds the allowed size.");

        var existing = (await Ctx.Store.GetPlotObjectsAsync(plotId, ct)).FirstOrDefault(x => x.ObjectId == objectId);
        if (existing is null && plot.ObjectCount >= plot.MaxObjects)
            return PlotOutcome.Reject(PlotFailure.ObjectLimit, "This plot has reached its object limit.");
        if (existing is not null && expectedRevision is { } expected && expected != existing.Revision)
            return PlotOutcome.Reject(PlotFailure.Conflict, "Object revision conflict.");

        var item = new PlotObjectData(objectId, plotId, a.Identity, prefabId, transform, json ?? "{}", plot.Revision + 1);
        return await SaveAsync(item, existing?.Revision ?? 0, a, ct);
    }

    public async ValueTask<WorldPlotResult> MoveAsync(MovePlotObject c, PlotActor a, CancellationToken ct)
    {
        var (plot, denied) = await Ctx.Access.LoadAsync(c.PlotId, PlotNeed.Build, a, ct);
        if (denied is not null) return denied;
        if (plot!.IsLocked) return PlotOutcome.Reject(PlotFailure.Locked, "This plot is locked.");
        if (!c.Transform.IsValid) return PlotOutcome.Reject(PlotFailure.InvalidRequest, "Transform contains invalid numbers or a non-positive scale.");
        if (!plot.Bounds.Contains(c.Transform)) return PlotOutcome.Reject(PlotFailure.OutsideBounds, "Transform is outside parcel bounds.");

        var existing = (await Ctx.Store.GetPlotObjectsAsync(c.PlotId, ct)).FirstOrDefault(x => x.ObjectId == c.ObjectId);
        if (existing is null) return PlotOutcome.Reject(PlotFailure.ObjectNotFound, "Object was not found in this plot.");
        if (existing.Revision != c.ExpectedRevision) return PlotOutcome.Reject(PlotFailure.Conflict, "Object revision conflict.");

        return await SaveAsync(existing with { Transform = c.Transform, Revision = plot.Revision + 1 }, existing.Revision, a, ct);
    }

    public async ValueTask<WorldPlotResult> DeleteAsync(DeletePlotObject c, PlotActor a, CancellationToken ct)
    {
        var (plot, denied) = await Ctx.Access.LoadAsync(c.PlotId, PlotNeed.Build, a, ct);
        if (denied is not null) return denied;
        if (plot!.IsLocked) return PlotOutcome.Reject(PlotFailure.Locked, "This plot is locked.");

        var result = await Ctx.Store.DeleteObjectAsync(c.PlotId, c.ObjectId, c.ExpectedRevision, a, ct);
        if (result is PlotAccepted) await Ctx.Events.PublishAsync(new PlotObjectRemoved(c.PlotId, c.ObjectId), ct);
        return result;
    }

    public ValueTask<WorldPlotResult> SaveBlueprintAsync(SavePlotBlueprint c, PlotActor a, CancellationToken ct) =>
        Ctx.Access.WithAsync(c.PlotId, PlotNeed.Build, a, ct, _ => Ctx.Store.SaveBlueprintAsync(c.PlotId, c.BlueprintName, a, ct));

    public async ValueTask<WorldPlotResult> LoadBlueprintAsync(LoadPlotBlueprint c, PlotActor a, CancellationToken ct)
    {
        var (plot, denied) = await Ctx.Access.LoadAsync(c.PlotId, PlotNeed.Build, a, ct);
        if (denied is not null) return denied;
        if (plot!.IsLocked) return PlotOutcome.Reject(PlotFailure.Locked, "This plot is locked.");

        var result = await Ctx.Store.LoadBlueprintAsync(c.PlotId, c.BlueprintId, a, ct);
        if (result is PlotAccepted) await Ctx.Events.PublishAsync(new PlotBlueprintLoaded(c.PlotId, c.BlueprintId), ct);
        return result;
    }

    public ValueTask<WorldPlotResult> RollbackAsync(RollbackPlotRevision c, PlotActor a, CancellationToken ct) =>
        Ctx.Access.WithAsync(c.PlotId, PlotNeed.Owner, a, ct, _ => Ctx.Store.RollbackAsync(c.PlotId, c.TargetRevision, a, ct));

    private async ValueTask<WorldPlotResult> SaveAsync(PlotObjectData item, long expectedRevision, PlotActor a, CancellationToken ct)
    {
        var saved = await Ctx.Store.UpsertObjectAsync(item, expectedRevision, a, ct);
        if (saved is PlotAccepted) await Ctx.Events.PublishAsync(new PlotObjectSaved(item), ct);
        return saved;
    }
}
