#nullable enable
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Game3D.RiftWorldDynamicAdmin;

// C# 15 union case records. These form the client-side command contract.
public sealed record SelectAdminEditorCommand(string EditorId);
public sealed record SetAdminWorkspaceSearchCommand(string SearchText);
public sealed record SetAdminWorkspaceScaleCommand(float Scale);
public sealed record RefreshSelectedAdminEditorCommand;
public sealed record ExecuteAdminOperationCommand(RiftWorldAdminOperation Operation);

public union RiftWorldAdminWorkspaceCommand(
    SelectAdminEditorCommand,
    SetAdminWorkspaceSearchCommand,
    SetAdminWorkspaceScaleCommand,
    RefreshSelectedAdminEditorCommand,
    ExecuteAdminOperationCommand);

public sealed record InspectPlayerOperation(string PlayerIdentity);
public sealed record UpdateWorldRulesOperation(int Waves, int Bosses, bool RespawnEnabled, float DamageMultiplier);
public sealed record SetAbilityEnabledOperation(string AbilityCode, bool Enabled);
public sealed record SpawnExtraWaveOperation(int Count);
public sealed record InspectPlotOperation(string PlotId);
public sealed record UpdatePlotAccessOperation(string PlotId, string PlayerIdentity, string Permission, bool Granted);
public sealed record ConfigureGateMonitorOperation(string PlotId, bool Enabled);
public sealed record UpdateGateAccessPolicyOperation(string PlotId, bool Enabled, string AccessMode, uint MinimumPlayerLevel, bool AllowVisitorsToBuild, bool AllowVisitorsToUseStations, bool AllowVisitorsToOpenStorage);
public sealed record UpsertGateRuleOperation(string RuleId, string Subject, string MatchValue, string Effect, bool Enabled, string PlotId = "plot-001", string Message = "Admission rule configured by the plot owner.");
public sealed record DeleteGateRuleOperation(string PlotId, string RuleId);
public sealed record UpdateTownAuctionOperation(string PlotId, long StartingBid, long BuyoutPrice, long EndsAtUnixSeconds);
public sealed record ConfigureDungeonOperation(string DungeonId, string ConfigJson);
public sealed record SyncWorld3DSceneOperation(string SceneId);
public sealed record ReplayAsyncIdcEventOperation(string EventId);
public sealed record RefreshMultiplayerRosterOperation;
public sealed record InspectWorldStreamOperation(string RegionId);
public sealed record InspectDiskShapeOperation(string ShapeId);
public sealed record SetAdminModuleEnabledOperation(string ModuleId, bool Enabled);
public sealed record UpdateAdminEditorConfigOperation(string ModuleId, string ConfigJson);
public sealed record LoadAdminActivityOperation(int MaximumRows);
public sealed record ConfigureWorldPlotDungeonOperation(string PlotId, bool Enabled, string DungeonType, string Difficulty, uint MaxPartySize);
public sealed record RequestDungeonInstanceOperation(string PlotId);
public sealed record PublishAsyncWorldEventOperation(string EventType, string Payload);
public sealed record AwardTownExperienceOperation(string PlotId, uint Amount);
public sealed record DamageTownBuildingOperation(string PlotId, uint Damage, string Source);
public sealed record SeedTownNpcBuyersOperation;
public sealed record RunTownNpcAuctionOperation(string ListingId);
public sealed record SettleTownAuctionOperation(string ListingId);
public sealed record PlaceTownAuctionBidOperation(string ListingId, ulong Amount);
public sealed record ProcessTownAuctionTickOperation;
public sealed record RefreshAdminEditorOperation(string EditorId);

// One typed operation union covers all sub-editors. Adapters translate these cases
// to the project's existing RiftWorld command union/reducer calls.
public union RiftWorldAdminOperation(
    InspectPlayerOperation,
    UpdateWorldRulesOperation,
    SetAbilityEnabledOperation,
    SpawnExtraWaveOperation,
    InspectPlotOperation,
    UpdatePlotAccessOperation,
    ConfigureGateMonitorOperation,
    UpdateGateAccessPolicyOperation,
    UpsertGateRuleOperation,
    DeleteGateRuleOperation,
    UpdateTownAuctionOperation,
    ConfigureDungeonOperation,
    SyncWorld3DSceneOperation,
    ReplayAsyncIdcEventOperation,
    RefreshMultiplayerRosterOperation,
    InspectWorldStreamOperation,
    InspectDiskShapeOperation,
    SetAdminModuleEnabledOperation,
    UpdateAdminEditorConfigOperation,
    LoadAdminActivityOperation,
    ConfigureWorldPlotDungeonOperation,
    RequestDungeonInstanceOperation,
    PublishAsyncWorldEventOperation,
    AwardTownExperienceOperation,
    DamageTownBuildingOperation,
    SeedTownNpcBuyersOperation,
    RunTownNpcAuctionOperation,
    SettleTownAuctionOperation,
    PlaceTownAuctionBidOperation,
    ProcessTownAuctionTickOperation,
    RefreshAdminEditorOperation);

public sealed record AdminOperationAccepted(string CorrelationId, string Message);
public sealed record AdminOperationRejected(string Code, string Message);
public sealed record AdminOperationOffline(string Message);
public sealed record AdminOperationConflict(string Message);
public sealed record AdminOperationValidationError(string Message);

public union RiftWorldAdminOperationResult(
    AdminOperationAccepted,
    AdminOperationRejected,
    AdminOperationOffline,
    AdminOperationConflict,
    AdminOperationValidationError);

public interface IRiftWorldAdminOperationTransport
{
    ValueTask<RiftWorldAdminOperationResult> ExecuteAsync(
        RiftWorldAdminOperation operation,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Safe default until the Game3D adapter is connected to the existing NetClient / command bus.
/// It performs no network writes.
/// </summary>
public sealed class OfflineAdminOperationTransport : IRiftWorldAdminOperationTransport
{
    public ValueTask<RiftWorldAdminOperationResult> ExecuteAsync(
        RiftWorldAdminOperation operation,
        CancellationToken cancellationToken = default)
        => ValueTask.FromResult<RiftWorldAdminOperationResult>(
            new AdminOperationOffline("No RiftWorld transport adapter has been registered. No server action was sent."));
}
