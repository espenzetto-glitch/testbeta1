namespace RiftWorld.Unified;

[Flags]
public enum PlotPermission : byte
{
    None = 0,
    Enter = 1,
    Build = 2,
    Manage = 4
}

// The union is an in-process command envelope. Do not serialize this union as a
// SpacetimeDB table column or reducer argument; reducer calls remain typed RPCs.
public sealed record PurchaseWorldPlotCommand(string PlotId, string OperationId);
public sealed record RequestWorldPlotGateEntryCommand(string PlotId);
public sealed record ConfigureWorldPlotGateCommand(
    string PlotId,
    bool Enabled,
    bool LockPlot,
    string OperationId);
public sealed record UpsertWorldPlotGateRuleCommand(
    string PlotId,
    string RuleId,
    string SubjectType,
    string MatchValue,
    string Effect,
    string Message,
    bool Enabled,
    string OperationId);
public sealed record DeleteWorldPlotGateRuleCommand(
    string PlotId,
    string RuleId,
    string OperationId);
public sealed record InviteWorldPlotCollaboratorCommand(
    string PlotId,
    string TargetIdentity,
    PlotPermission Permissions,
    string OperationId);
public sealed record SetWorldPlotCollaboratorPermissionCommand(
    string PlotId,
    string TargetIdentity,
    PlotPermission Permissions,
    string OperationId);
public sealed record RemoveWorldPlotCollaboratorCommand(
    string PlotId,
    string TargetIdentity,
    string OperationId);
public sealed record PlaceWorldPlotObjectCommand(
    string PlotId,
    string ObjectId,
    string Archetype,
    PlotTransform Transform,
    string OperationId);
public sealed record MoveWorldPlotObjectCommand(
    string PlotId,
    string ObjectId,
    PlotTransform Transform,
    string OperationId);
public sealed record DeleteWorldPlotObjectCommand(
    string PlotId,
    string ObjectId,
    string OperationId);

public union RiftWorldCommand(
    PurchaseWorldPlotCommand,
    RequestWorldPlotGateEntryCommand,
    ConfigureWorldPlotGateCommand,
    UpsertWorldPlotGateRuleCommand,
    DeleteWorldPlotGateRuleCommand,
    InviteWorldPlotCollaboratorCommand,
    SetWorldPlotCollaboratorPermissionCommand,
    RemoveWorldPlotCollaboratorCommand,
    PlaceWorldPlotObjectCommand,
    MoveWorldPlotObjectCommand,
    DeleteWorldPlotObjectCommand);

public sealed record CommandAccepted(string Message);
public sealed record PlotPurchased(WorldPlotState Plot, ulong RemainingGold);
public sealed record GateAdmissionDecision(string PlotId, bool Approved, string Message);
public sealed record PlotUpdated(string PlotId, string Message, uint Revision);
public sealed record CommandRejected(string Code, string Message);

public union RiftWorldCommandResult(
    CommandAccepted,
    PlotPurchased,
    GateAdmissionDecision,
    PlotUpdated,
    CommandRejected);
