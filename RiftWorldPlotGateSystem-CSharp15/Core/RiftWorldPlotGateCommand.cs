#nullable enable

namespace Game3D;

// RIFTWORLD_PLOT_GATE_CSHARP15_UNIFIED_COMMAND_V1
//
// This union groups the gate commands that already exist in RiftWorldCommandBus.
// The existing command record types are intentionally NOT redeclared here:
// they remain in RiftWorldCommandBus.cs so existing integrations keep compiling.
//
// The wrapper is one case in the existing top-level RiftWorldCommand union.
// SpacetimeDB still receives the existing strongly typed scalar reducer calls;
// this union is an in-process Game3D command boundary only.
public union RiftWorldPlotGateCommand(
    WorldPlotGateEnsureCommand,
    WorldPlotGateMigrateCommand,
    WorldPlotGateConfigureCommand,
    WorldPlotGateUpsertRuleCommand,
    WorldPlotGateDeleteRuleCommand,
    WorldPlotGateAdmissionCommand,
    WorldPlotGateSavePolicyCommand,
    WorldPlotGateSetMemberCommand,
    WorldPlotGateRemoveMemberCommand,
    WorldPlotGateCreateInvitationCommand,
    WorldPlotGateRevokeInvitationCommand,
    WorldPlotGatePolicyAdmissionCommand,
    WorldPlotGatePresenceHeartbeatCommand,
    WorldPlotGateBlockPlayerCommand,
    WorldPlotGateUnblockPlayerCommand);

// One aggregate gate operation for new callers. Legacy command record cases are
// retained in RiftWorldCommand and routed through the same dispatcher.
public sealed record RiftWorldPlotGateOperationCommand(RiftWorldPlotGateCommand Command);

public static class RiftWorldPlotGateCommandFactory
{
    public static RiftWorldCommand Wrap(RiftWorldPlotGateCommand command) =>
        new RiftWorldPlotGateOperationCommand(command);
}
