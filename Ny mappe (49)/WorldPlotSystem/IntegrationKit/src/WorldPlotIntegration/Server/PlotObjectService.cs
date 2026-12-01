using RiftWorld.WorldPlots.Domain;

namespace RiftWorld.WorldPlots.Server;

public sealed class PlotObjectService
{
    private readonly IPlotTransaction _transaction;
    private readonly HashSet<string> _allowedArchetypes;
    private readonly double _maximumScale;
    private readonly int _maximumObjectsPerPlot;

    public PlotObjectService(
        IPlotTransaction transaction,
        IEnumerable<string> allowedArchetypes,
        double maximumScale = 20.0,
        int maximumObjectsPerPlot = 2000)
    {
        _transaction = transaction ?? throw new ArgumentNullException(nameof(transaction));
        _allowedArchetypes = new HashSet<string>(allowedArchetypes ?? throw new ArgumentNullException(nameof(allowedArchetypes)), StringComparer.Ordinal);
        _maximumScale = maximumScale > 0 && double.IsFinite(maximumScale) ? maximumScale : 20.0;
        _maximumObjectsPerPlot = maximumObjectsPerPlot > 0 ? maximumObjectsPerPlot : 2000;
    }

    public PlotResult<PlotObjectRecord> Place(string actorIdentity, PlacePlotObjectRequest request, long utcTicks)
    {
        if (!ValidateIdentity(actorIdentity) || request is null ||
            string.IsNullOrWhiteSpace(request.PlotId) || string.IsNullOrWhiteSpace(request.ObjectId))
            return PlotResult<PlotObjectRecord>.Fail(PlotError.InvalidRequest, "Invalid placement request.");

        var plot = _transaction.FindPlot(request.PlotId);
        if (plot is null)
            return PlotResult<PlotObjectRecord>.Fail(PlotError.NotFound, "Plot does not exist.");
        if (plot.IsLocked)
            return PlotResult<PlotObjectRecord>.Fail(PlotError.PlotLocked, "Plot is locked.");
        if (!CanBuild(actorIdentity, plot.PlotId))
            return PlotResult<PlotObjectRecord>.Fail(PlotError.NotAuthorized, "You cannot build on this plot.");
        if (!_allowedArchetypes.Contains(request.Archetype))
            return PlotResult<PlotObjectRecord>.Fail(PlotError.InvalidArchetype, "Archetype is not on the server allow-list.");
        if (!IsTransformValid(request.Position, request.Rotation, request.Scale))
            return PlotResult<PlotObjectRecord>.Fail(PlotError.InvalidRequest, "Transform contains invalid values.");
        if (!TryNormalizeProperties(request.PropertiesJson, out var propertiesJson))
            return PlotResult<PlotObjectRecord>.Fail(PlotError.InvalidRequest, "Object properties must be valid JSON and no larger than 4096 characters.");
        if (!plot.Bounds.Contains(request.Position.X, request.Position.Z))
            return PlotResult<PlotObjectRecord>.Fail(PlotError.OutsidePlotBounds, "Object must be placed inside the plot bounds.");
        if (_transaction.FindObject(request.PlotId, request.ObjectId) is not null)
            return PlotResult<PlotObjectRecord>.Fail(PlotError.DuplicateObject, "Object ID already exists in this plot.");
        if (_transaction.GetObjectCountForPlot(request.PlotId) >= _maximumObjectsPerPlot)
            return PlotResult<PlotObjectRecord>.Fail(PlotError.Conflict, "Plot object limit has been reached.");

        var item = new PlotObjectRecord(
            plot.PlotId, request.ObjectId, actorIdentity, request.Archetype,
            request.Position, Normalize(request.Rotation), request.Scale,
            plot.Bounds.ChunkX, plot.Bounds.ChunkZ,
            propertiesJson, 1);
        _transaction.InsertObject(item);
        _transaction.WriteAudit(new PlotAuditRecord(plot.PlotId, actorIdentity, "place_object", item.ObjectId, utcTicks));
        return PlotResult<PlotObjectRecord>.Ok(item, "Object placed.");
    }

    public PlotResult<PlotObjectRecord> Move(
        string actorIdentity, string plotId, string objectId,
        PlotPosition position, PlotRotation rotation, double scale, long utcTicks)
    {
        var access = GetEditableObject(actorIdentity, plotId, objectId);
        if (!access.Success || access.Value is null)
            return PlotResult<PlotObjectRecord>.Fail(access.Error, access.Message);
        var plot = _transaction.FindPlot(plotId)!;
        if (!IsTransformValid(position, rotation, scale))
            return PlotResult<PlotObjectRecord>.Fail(PlotError.InvalidRequest, "Transform contains invalid values.");
        if (!plot.Bounds.Contains(position.X, position.Z))
            return PlotResult<PlotObjectRecord>.Fail(PlotError.OutsidePlotBounds, "Object must remain inside the plot bounds.");

        var updated = access.Value with
        {
            Position = position,
            Rotation = Normalize(rotation),
            Scale = scale,
            Revision = checked(access.Value.Revision + 1)
        };
        _transaction.UpdateObject(updated);
        _transaction.WriteAudit(new PlotAuditRecord(plotId, actorIdentity, "move_object", objectId, utcTicks));
        return PlotResult<PlotObjectRecord>.Ok(updated, "Object moved.");
    }

    public PlotResult<string> Delete(string actorIdentity, string plotId, string objectId, long utcTicks)
    {
        var access = GetEditableObject(actorIdentity, plotId, objectId);
        if (!access.Success || access.Value is null)
            return PlotResult<string>.Fail(access.Error, access.Message);
        _transaction.DeleteObject(plotId, objectId);
        _transaction.WriteAudit(new PlotAuditRecord(plotId, actorIdentity, "delete_object", objectId, utcTicks));
        return PlotResult<string>.Ok(objectId, "Object deleted.");
    }

    private PlotResult<PlotObjectRecord> GetEditableObject(string actor, string plotId, string objectId)
    {
        if (!ValidateIdentity(actor) || string.IsNullOrWhiteSpace(plotId) || string.IsNullOrWhiteSpace(objectId))
            return PlotResult<PlotObjectRecord>.Fail(PlotError.InvalidRequest, "Invalid object request.");
        var plot = _transaction.FindPlot(plotId);
        if (plot is null)
            return PlotResult<PlotObjectRecord>.Fail(PlotError.NotFound, "Plot does not exist.");
        if (plot.IsLocked)
            return PlotResult<PlotObjectRecord>.Fail(PlotError.PlotLocked, "Plot is locked.");
        if (!CanBuild(actor, plotId))
            return PlotResult<PlotObjectRecord>.Fail(PlotError.NotAuthorized, "You cannot edit this plot.");
        var item = _transaction.FindObject(plotId, objectId);
        return item is null
            ? PlotResult<PlotObjectRecord>.Fail(PlotError.ObjectNotFound, "Object does not exist in this plot.")
            : PlotResult<PlotObjectRecord>.Ok(item);
    }

    private bool CanBuild(string identity, string plotId) =>
        _transaction.IsAdministrator(identity) ||
        (_transaction.GetPermission(plotId, identity) & (PlotPermission.Build | PlotPermission.Manage)) != 0;

    private bool IsTransformValid(PlotPosition position, PlotRotation rotation, double scale) =>
        position.IsFinite && rotation.IsFinite && double.IsFinite(scale) &&
        scale > 0 && scale <= _maximumScale;

    private static PlotRotation Normalize(PlotRotation value)
    {
        var length = Math.Sqrt(value.X * value.X + value.Y * value.Y + value.Z * value.Z + value.W * value.W);
        return length <= 1e-12 ? new PlotRotation(0, 0, 0, 1) :
            new PlotRotation(value.X / length, value.Y / length, value.Z / length, value.W / length);
    }

    private static bool TryNormalizeProperties(string? json, out string normalized)
    {
        normalized = "{}";
        if (string.IsNullOrWhiteSpace(json)) return true;
        if (json.Length > 4096) return false;
        try
        {
            using var document = System.Text.Json.JsonDocument.Parse(json);
            normalized = document.RootElement.GetRawText();
            return true;
        }
        catch (System.Text.Json.JsonException)
        {
            return false;
        }
    }

    private static bool ValidateIdentity(string identity) => !string.IsNullOrWhiteSpace(identity);
}
