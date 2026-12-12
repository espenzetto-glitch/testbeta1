namespace RiftWorld.Unified;

public sealed record WorldPlotState(
    string PlotId,
    string SceneId,
    string? OwnerIdentity,
    bool Owned,
    bool IsForSale,
    bool IsLocked,
    ulong PriceGold,
    int MaxObjects,
    uint Revision);

public sealed record WorldPlayerState(
    string Identity,
    ulong Gold,
    string ClassName,
    uint Level,
    IReadOnlyList<string> InventoryTags);

public sealed record WorldPlotCollaboratorState(
    string PlotId,
    string Identity,
    PlotPermission Permissions);

public sealed record WorldPlotGateMonitorState(
    string PlotId,
    bool Enabled,
    uint Revision);

public sealed record WorldPlotGateRuleState(
    string PlotId,
    string RuleId,
    string SubjectType,
    string MatchValue,
    string Effect,
    string Message,
    bool Enabled,
    uint Revision);

public readonly record struct PlotTransform(
    double X,
    double Y,
    double Z,
    double RotationX,
    double RotationY,
    double RotationZ,
    double Scale)
{
    public bool IsValid =>
        double.IsFinite(X) && double.IsFinite(Y) && double.IsFinite(Z) &&
        double.IsFinite(RotationX) && double.IsFinite(RotationY) && double.IsFinite(RotationZ) &&
        double.IsFinite(Scale) && Scale >= 0.1 && Scale <= 100.0;
}

public sealed record WorldPlotObjectState(
    string PlotId,
    string ObjectId,
    string CreatedByIdentity,
    string Archetype,
    PlotTransform Transform,
    uint Revision);
