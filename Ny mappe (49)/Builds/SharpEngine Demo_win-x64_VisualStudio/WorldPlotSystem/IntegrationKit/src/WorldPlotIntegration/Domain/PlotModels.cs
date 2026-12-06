namespace RiftWorld.WorldPlots.Domain;

[Flags]
public enum PlotPermission : byte
{
    None = 0,
    Build = 1,
    Manage = 2
}

public enum PlotError
{
    None,
    NotFound,
    NotForSale,
    AlreadyOwned,
    InsufficientGold,
    InvalidRequest,
    PlotLocked,
    NotAuthorized,
    OutsidePlotBounds,
    ObjectNotFound,
    DuplicateObject,
    InvalidArchetype,
    AdministratorRequired,
    Conflict
}

public sealed record PlotResult<T>(bool Success, T? Value, PlotError Error, string Message)
{
    public static PlotResult<T> Ok(T value, string message = "OK") =>
        new(true, value, PlotError.None, message);

    public static PlotResult<T> Fail(PlotError error, string message) =>
        new(false, default, error, message);
}

public readonly record struct PlotChunkKey(int X, int Z);

public readonly record struct PlotPosition(double X, double Y, double Z)
{
    public bool IsFinite => double.IsFinite(X) && double.IsFinite(Y) && double.IsFinite(Z);
}

public readonly record struct PlotRotation(double X, double Y, double Z, double W)
{
    public bool IsFinite => double.IsFinite(X) && double.IsFinite(Y) &&
                            double.IsFinite(Z) && double.IsFinite(W);
}

public sealed record PlotBounds(
    double MinX,
    double MinZ,
    double MaxX,
    double MaxZ,
    int ChunkX,
    int ChunkZ)
{
    public bool IsValid => double.IsFinite(MinX) && double.IsFinite(MinZ) &&
                           double.IsFinite(MaxX) && double.IsFinite(MaxZ) &&
                           MinX < MaxX && MinZ < MaxZ;

    public bool Contains(double x, double z) =>
        IsValid && double.IsFinite(x) && double.IsFinite(z) &&
        x >= MinX && x <= MaxX && z >= MinZ && z <= MaxZ;
}

public sealed record PlotDefinition(
    string PlotId,
    string OwnerIdentity,
    long PriceGold,
    bool IsForSale,
    bool IsLocked,
    PlotBounds Bounds,
    ulong Revision);

public sealed record PlotObjectRecord(
    string PlotId,
    string ObjectId,
    string OwnerIdentity,
    string Archetype,
    PlotPosition Position,
    PlotRotation Rotation,
    double Scale,
    int ChunkX,
    int ChunkZ,
    string PropertiesJson,
    ulong Revision);

public sealed record PlotCollaboratorRecord(
    string PlotId,
    string Identity,
    PlotPermission Permission);

public sealed record PlotAuditRecord(
    string PlotId,
    string ActorIdentity,
    string Action,
    string Details,
    long UtcTicks);

public sealed record PlotBlueprintRecord(
    string PlotId,
    string BlueprintId,
    string Name,
    string AuthorIdentity,
    IReadOnlyList<PlotObjectRecord> Objects,
    long CreatedUtcTicks);

public sealed record PlotRevisionSnapshot(
    string PlotId,
    ulong Revision,
    PlotDefinition Definition,
    IReadOnlyList<PlotObjectRecord> Objects,
    long CreatedUtcTicks);

public sealed record PlacePlotObjectRequest(
    string PlotId,
    string ObjectId,
    string Archetype,
    PlotPosition Position,
    PlotRotation Rotation,
    double Scale,
    string PropertiesJson);
