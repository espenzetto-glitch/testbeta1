#nullable enable
using System;
using System.Linq;
using System.Reflection;
using RiftWorld.Net;
using RiftWorld.WorldPlots;
using RiftWorld.WorldPlots.Runtime;
using SpacetimeDB;
using SpacetimeDB.Types;

namespace Game3D;

// One C# 15 command union for the Game3D client-side boundary.
// WorldPlotCommand remains the domain-specific union; WorldPlotOperationCommand
// nests it instead of replacing or duplicating its existing cases.
public sealed record PlayerEnterWorldCommand(string CharacterName);
public sealed record PlayerMoveWorldCommand(int X, int Y);
public sealed record PlayerAttackMonsterCommand(ulong MonsterId);
public sealed record PlayerCastAbilityCommand(string AbilityCode, ulong MonsterId);
public sealed record PlayerCastPlayerAbilityCommand(string AbilityCode, Identity TargetIdentity);
public sealed record PlayerLearnAbilityCommand(string AbilityCode);

public sealed record WorldStreamJoinWorldCommand(
    string DisplayName, string Scene, int ChunkX, int ChunkY,
    float X, float Y, float Z, float Yaw);

public sealed record WorldStreamUpdatePositionCommand(
    string Scene, int ChunkX, int ChunkY,
    float X, float Y, float Z, float Yaw, ulong Sequence);

public sealed record WorldStreamUpsertMyEntityCommand(
    string EntityId, string Scene, int ChunkX, int ChunkY,
    float X, float Y, float Z, float Yaw, string StateJson);

public sealed record AdminInitializeEditorCommand();
public sealed record AdminApplyWorldRulesCommand(uint Waves, bool BossesEnabled, bool RespawnEnabled, uint DamagePercent);
public sealed record AdminSetAbilityEnabledCommand(string AbilityCode, bool Enabled);
public sealed record AdminSpawnExtraWaveCommand();
public sealed record AdminLearnAbilityCommand(string AbilityCode);
public sealed record AdminCastAbilityCommand(string AbilityCode, ulong MonsterId);
public sealed record AdminEditRowCommand(string Table, string Key, string Changes);
public sealed record AdminDeleteRowCommand(string Table, string Key);

public sealed record WorldPlotOperationCommand(WorldPlotCommand Command);
public sealed record AdminPublishAsyncWorldEventCommand(string EventType, string Payload);

// RIFTWORLD_ADMIN_STUDIO_COMMANDS_V1
public sealed record AdminStudioModuleUpsertCommand(string ModuleId, string Title, string Description, string ViewId, uint SortOrder, bool Enabled, string ConfigJson);
public sealed record AdminStudioModuleSetEnabledCommand(string ModuleId, bool Enabled);
public sealed record AdminStudioModuleDeleteCommand(string ModuleId);

// Additive WorldPlot Gate Monitor / World3D Async IDC commands.
// RIFTWORLD_PLOT_GATE_OWNER_COMMANDS_V1
public sealed record WorldPlotGateEnsureCommand(string PlotId);
public sealed record WorldPlotGateMigrateCommand();
public sealed record WorldPlotGateConfigureCommand(string PlotId, bool Enabled);
public sealed record WorldPlotGateUpsertRuleCommand(
    string PlotId, string RuleId, string SubjectType, string MatchValue, string Effect, string Message, bool Enabled);
public sealed record WorldPlotGateDeleteRuleCommand(string PlotId, string RuleId);
public sealed record WorldPlotGateAdmissionCommand(string PlotId);
// RIFTWORLD_PLOT_GATE_PERMISSION_COMMANDS_V1
public sealed record WorldPlotGateSavePolicyCommand(string PlotId, bool Enabled, string AccessMode, uint MinimumPlayerLevel, bool AllowVisitorsToBuild, bool AllowVisitorsToUseStations, bool AllowVisitorsToOpenStorage);
public sealed record WorldPlotGateSetMemberCommand(string PlotId, string MemberIdentity, string Role);
public sealed record WorldPlotGateRemoveMemberCommand(string PlotId, string MemberIdentity);
public sealed record WorldPlotGateCreateInvitationCommand(string PlotId, string InvitationId, string TargetIdentity, uint DurationMinutes, string Role);
public sealed record WorldPlotGateRevokeInvitationCommand(string PlotId, string InvitationId);
public sealed record WorldPlotGatePolicyAdmissionCommand(string PlotId, string RequestId);
// RIFTWORLD_PLOT_PRESENCE_COMMANDS_V1
public sealed record WorldPlotGatePresenceHeartbeatCommand();
public sealed record WorldPlotGateBlockPlayerCommand(string PlotId, string PlayerIdentity, string Reason);
public sealed record WorldPlotGateUnblockPlayerCommand(string PlotId, string PlayerIdentity);
public sealed record World3DSceneBeginUploadCommand(string SessionId, string SceneId, string PlotId, uint ChunkCount);
public sealed record World3DSceneUploadChunkCommand(string SessionId, uint ChunkIndex, string Payload);
public sealed record World3DSceneCommitUploadCommand(string SessionId);

// RIFTWORLD_DYNAMIC_ADMIN_BUS_CASES_V1
public sealed record WorldPlotConfigureDungeonCommand(string PlotId, bool Enabled, string DungeonType, string Difficulty, uint MaxPartySize);
public sealed record RiftWorldTownAwardExperienceCommand(string PlotId, uint Amount);
public sealed record RiftWorldTownDamageBuildingCommand(string PlotId, uint Damage, string Source);
public sealed record RiftWorldTownPlaceAuctionBidCommand(string ListingId, ulong Amount);
public sealed record RiftWorldTownSeedNpcBuyersCommand();
public sealed record RiftWorldTownRunNpcAuctionCommand(string ListingId);
public sealed record RiftWorldTownSettleAuctionCommand(string ListingId);
public sealed record RiftWorldTownProcessAuctionTickCommand();
// RIFTWORLD_LIVE_STATE_DUNGEON_COMMAND_V1
public sealed record WorldPlotDungeonRequestCommand(string PlotId, string RequestId);
// RIFTWORLD_PLOT_PRESENCE_AUTOMATION_COMMANDS_V1
public sealed record WorldPlotPresenceAutomationUpsertRuleCommand(string PlotId, string RuleId, string EventType, string ActionType, string ConfigJson, bool Enabled);
public sealed record WorldPlotPresenceAutomationDeleteRuleCommand(string PlotId, string RuleId);

public union RiftWorldCommand(
    PlayerEnterWorldCommand,
    PlayerMoveWorldCommand,
    PlayerAttackMonsterCommand,
    PlayerCastAbilityCommand,
    PlayerCastPlayerAbilityCommand,
    PlayerLearnAbilityCommand,
    WorldStreamJoinWorldCommand,
    WorldStreamUpdatePositionCommand,
    WorldStreamUpsertMyEntityCommand,
    AdminInitializeEditorCommand,
    AdminApplyWorldRulesCommand,
    AdminSetAbilityEnabledCommand,
    AdminSpawnExtraWaveCommand,
    AdminLearnAbilityCommand,
    AdminCastAbilityCommand,
    AdminEditRowCommand,
    AdminDeleteRowCommand,
    WorldPlotOperationCommand,
    // RIFTWORLD_PLOT_GATE_CSHARP15_UNIFIED_BUS_V1
    RiftWorldPlotGateOperationCommand,
    AdminPublishAsyncWorldEventCommand,
    // RIFTWORLD_PLOT_GATE_OWNER_UNION_CASES_V1
    WorldPlotGateEnsureCommand,
    WorldPlotGateMigrateCommand,
    WorldPlotGateConfigureCommand,
    WorldPlotGateUpsertRuleCommand,
    WorldPlotGateDeleteRuleCommand,
    WorldPlotGateAdmissionCommand,
    // RIFTWORLD_PLOT_GATE_PERMISSION_UNION_V1
    WorldPlotGateSavePolicyCommand,
    WorldPlotGateSetMemberCommand,
    WorldPlotGateRemoveMemberCommand,
    WorldPlotGateCreateInvitationCommand,
    WorldPlotGateRevokeInvitationCommand,
    WorldPlotGatePolicyAdmissionCommand,
    // RIFTWORLD_PLOT_PRESENCE_UNION_V1
    WorldPlotGatePresenceHeartbeatCommand,
    WorldPlotGateBlockPlayerCommand,
    WorldPlotGateUnblockPlayerCommand,
    World3DSceneBeginUploadCommand,
    World3DSceneUploadChunkCommand,
    World3DSceneCommitUploadCommand,
    AdminStudioModuleUpsertCommand,
    AdminStudioModuleSetEnabledCommand,
        AdminStudioModuleDeleteCommand,
    WorldPlotConfigureDungeonCommand,
    RiftWorldTownAwardExperienceCommand,
    RiftWorldTownDamageBuildingCommand,
    RiftWorldTownPlaceAuctionBidCommand,
    RiftWorldTownSeedNpcBuyersCommand,
    RiftWorldTownRunNpcAuctionCommand,
    RiftWorldTownSettleAuctionCommand,
    RiftWorldTownProcessAuctionTickCommand,
    WorldPlotDungeonRequestCommand,
    WorldPlotPresenceAutomationUpsertRuleCommand,
    WorldPlotPresenceAutomationDeleteRuleCommand);

public sealed record RiftWorldCommandResult(bool Accepted, string Route, string Message)
{
    public static RiftWorldCommandResult Queued(string route, string message) => new(true, route, message);
    public static RiftWorldCommandResult Rejected(string route, string message) => new(false, route, message);
}

/// <summary>
/// The one Game3D command entry point. Player-scoped commands always use the
/// player's NetClient connection. Administrator and plot-management commands
/// use the shared RiftWorldAdminSession connection. Plot operations are forwarded
/// to the already-existing WorldPlotCommandBridge and Game3D dispatcher.
/// </summary>
public static class RiftWorldCommandBus
{
    private static WorldPlotCommandBridge<WorldPlotCommand>? _worldPlotBridge;

    public static void RegisterWorldPlotBridge(WorldPlotCommandBridge<WorldPlotCommand> bridge)
    {
        _worldPlotBridge = bridge ?? throw new ArgumentNullException(nameof(bridge));
    }

    public static RiftWorldCommandResult Dispatch(RiftWorldCommand command)
    {
        if (command is null)
            return RiftWorldCommandResult.Rejected("command", "A command is required.");

        try
        {
            return command switch
            {
                PlayerEnterWorldCommand c => WithPlayer("EnterWorld", conn => conn.Reducers.EnterWorld(c.CharacterName, "Mage")),
                PlayerMoveWorldCommand c => WithPlayer("MoveWorldPlayer", conn => conn.Reducers.MoveWorldPlayer(c.X, c.Y)),
                PlayerAttackMonsterCommand c => WithPlayer("AttackMonster", conn => conn.Reducers.AttackMonster(c.MonsterId)),
                PlayerCastAbilityCommand c => WithPlayer("CastAbility", conn => conn.Reducers.CastAbility(c.AbilityCode, c.MonsterId)),
                PlayerCastPlayerAbilityCommand c => WithPlayer("CastPlayerAbility", conn => conn.Reducers.CastPlayerAbility(c.AbilityCode, c.TargetIdentity)),
                PlayerLearnAbilityCommand c => WithPlayer("LearnAbility", conn => conn.Reducers.LearnAbility(c.AbilityCode)),

                WorldStreamJoinWorldCommand c => WithPlayer("WorldStream.JoinWorld", conn =>
                    conn.Reducers.@WorldStream.JoinWorld(c.DisplayName, c.Scene, c.ChunkX, c.ChunkY, c.X, c.Y, c.Z, c.Yaw)),
                WorldStreamUpdatePositionCommand c => WithPlayer("WorldStream.UpdateMyPosition", conn =>
                    conn.Reducers.@WorldStream.UpdateMyPosition(c.Scene, c.ChunkX, c.ChunkY, c.X, c.Y, c.Z, c.Yaw, c.Sequence)),
                WorldStreamUpsertMyEntityCommand c => WithPlayer("WorldStream.UpsertMyEntity", conn =>
                {
                    string json = string.IsNullOrWhiteSpace(c.StateJson) ? "{}" : c.StateJson;
                    try
                    {
                        conn.Reducers.@WorldStream.UpsertMyEntity(
                            c.EntityId, c.Scene, c.ChunkX, c.ChunkY, "player", "Cylinder",
                            c.X, c.Y, c.Z, c.Yaw, json);
                    }
                    catch
                    {
                        // Preserve compatibility with the earlier root-level reducer.
                        conn.Reducers.RiftWorldStreamUpsertMyEntity(
                            c.EntityId, c.Scene, c.ChunkX, c.ChunkY, "player", "Cylinder",
                            c.X, c.Y, c.Z, c.Yaw, json);
                    }
                }),

                AdminInitializeEditorCommand => WithAdmin("InitializeAdminEditor", conn => conn.Reducers.InitializeAdminEditor()),
                AdminApplyWorldRulesCommand c => WithAdmin("AdminSetWorldRules", conn =>
                    conn.Reducers.AdminSetWorldRules(c.Waves, c.BossesEnabled, c.RespawnEnabled, c.DamagePercent)),
                AdminSetAbilityEnabledCommand c => WithAdmin("AdminSetAbilityEnabled", conn =>
                    conn.Reducers.AdminSetAbilityEnabled(c.AbilityCode, c.Enabled)),
                AdminSpawnExtraWaveCommand => WithAdmin("AdminSpawnExtraWave", conn => conn.Reducers.AdminSpawnExtraWave()),
                AdminLearnAbilityCommand c => WithAdmin("LearnAbility", conn => conn.Reducers.LearnAbility(c.AbilityCode)),
                AdminCastAbilityCommand c => WithAdmin("CastAbility", conn => conn.Reducers.CastAbility(c.AbilityCode, c.MonsterId)),
                AdminEditRowCommand c => WithAdmin("AdminEditRow", conn => conn.Reducers.AdminEditRow(c.Table, c.Key, c.Changes)),
                AdminDeleteRowCommand c => WithAdmin("AdminDeleteRow", conn => conn.Reducers.AdminDeleteRow(c.Table, c.Key)),
                AdminPublishAsyncWorldEventCommand c => WithAdmin("PublishRiftWorldAsyncEvent", conn =>
                    RiftWorldAsyncIdcClient.InvokePublish(conn, c.EventType, c.Payload)),

                // RIFTWORLD_ADMIN_STUDIO_COMMAND_ROUTES_V1
                AdminStudioModuleUpsertCommand c => WithAdmin("AdminStudio.UpsertModule", conn =>
                    InvokeGeneratedReducer(conn, "UpsertRiftWorldAdminStudioModule",
                        c.ModuleId, c.Title, c.Description, c.ViewId, c.SortOrder, c.Enabled, c.ConfigJson)),
                AdminStudioModuleSetEnabledCommand c => WithAdmin("AdminStudio.SetModuleEnabled", conn =>
                    InvokeGeneratedReducer(conn, "SetRiftWorldAdminStudioModuleEnabled", c.ModuleId, c.Enabled)),
                AdminStudioModuleDeleteCommand c => WithAdmin("AdminStudio.DeleteModule", conn =>
                    InvokeGeneratedReducer(conn, "DeleteRiftWorldAdminStudioModule", c.ModuleId)),

                // RIFTWORLD_PLOT_GATE_CSHARP15_COMPAT_ROUTES_V1
                WorldPlotGateEnsureCommand c => DispatchPlotGate(new WorldPlotGateEnsureCommand(c.PlotId)),
                WorldPlotGateMigrateCommand => DispatchPlotGate(new WorldPlotGateMigrateCommand()),
                WorldPlotGateConfigureCommand c => DispatchPlotGate(new WorldPlotGateConfigureCommand(c.PlotId, c.Enabled)),
                WorldPlotGateUpsertRuleCommand c => DispatchPlotGate(new WorldPlotGateUpsertRuleCommand(
                    c.PlotId, c.RuleId, c.SubjectType, c.MatchValue, c.Effect, c.Message, c.Enabled)),
                WorldPlotGateDeleteRuleCommand c => DispatchPlotGate(new WorldPlotGateDeleteRuleCommand(c.PlotId, c.RuleId)),
                WorldPlotGateAdmissionCommand c => DispatchPlotGate(new WorldPlotGateAdmissionCommand(c.PlotId)),
                WorldPlotGateSavePolicyCommand c => DispatchPlotGate(new WorldPlotGateSavePolicyCommand(
                    c.PlotId, c.Enabled, c.AccessMode, c.MinimumPlayerLevel,
                    c.AllowVisitorsToBuild, c.AllowVisitorsToUseStations, c.AllowVisitorsToOpenStorage)),
                WorldPlotGateSetMemberCommand c => DispatchPlotGate(new WorldPlotGateSetMemberCommand(c.PlotId, c.MemberIdentity, c.Role)),
                WorldPlotGateRemoveMemberCommand c => DispatchPlotGate(new WorldPlotGateRemoveMemberCommand(c.PlotId, c.MemberIdentity)),
                WorldPlotGateCreateInvitationCommand c => DispatchPlotGate(new WorldPlotGateCreateInvitationCommand(
                    c.PlotId, c.InvitationId, c.TargetIdentity, c.DurationMinutes, c.Role)),
                WorldPlotGateRevokeInvitationCommand c => DispatchPlotGate(new WorldPlotGateRevokeInvitationCommand(c.PlotId, c.InvitationId)),
                WorldPlotGatePolicyAdmissionCommand c => DispatchPlotGate(new WorldPlotGatePolicyAdmissionCommand(c.PlotId, c.RequestId)),
                WorldPlotGatePresenceHeartbeatCommand => DispatchPlotGate(new WorldPlotGatePresenceHeartbeatCommand()),
                WorldPlotGateBlockPlayerCommand c => DispatchPlotGate(new WorldPlotGateBlockPlayerCommand(c.PlotId, c.PlayerIdentity, c.Reason)),
                WorldPlotGateUnblockPlayerCommand c => DispatchPlotGate(new WorldPlotGateUnblockPlayerCommand(c.PlotId, c.PlayerIdentity)),
                World3DSceneBeginUploadCommand c => WithPlayerOrAdmin("World3D.Scene.BeginUpload", conn =>
                    InvokeGeneratedReducer(conn, "BeginWorld3DSceneSave", c.SessionId, c.SceneId, c.PlotId, c.ChunkCount)),
                World3DSceneUploadChunkCommand c => WithPlayerOrAdmin("World3D.Scene.UploadChunk", conn =>
                    InvokeGeneratedReducer(conn, "PutWorld3DSceneSaveChunk", c.SessionId, c.ChunkIndex, c.Payload)),
                World3DSceneCommitUploadCommand c => WithPlayerOrAdmin("World3D.Scene.CommitUpload", conn =>
                    InvokeGeneratedReducer(conn, "CommitWorld3DSceneSave", c.SessionId)),

                                // RIFTWORLD_DYNAMIC_ADMIN_BUS_ROUTES_V1
                WorldPlotConfigureDungeonCommand c => WithPlayerOrAdmin("WorldPlot.Dungeon.Configure", conn =>
                    InvokeGeneratedReducer(conn, "ConfigureWorldPlotDungeon", c.PlotId, c.Enabled, c.DungeonType, c.Difficulty, c.MaxPartySize)),
                RiftWorldTownAwardExperienceCommand c => WithAdmin("TownEconomy.AwardExperience", conn =>
                    InvokeGeneratedReducer(conn, "AwardWorldPlotTownExperience", c.PlotId, c.Amount)),
                RiftWorldTownDamageBuildingCommand c => WithAdmin("TownEconomy.DamageBuilding", conn =>
                    InvokeGeneratedReducer(conn, "DamageWorldPlotTownBuilding", c.PlotId, c.Damage, c.Source)),
                RiftWorldTownPlaceAuctionBidCommand c => WithPlayer("TownEconomy.PlaceBid", conn =>
                    InvokeGeneratedReducer(conn, "PlaceWorldPlotTownBid", c.ListingId, c.Amount)),
                RiftWorldTownSeedNpcBuyersCommand => WithAdmin("TownEconomy.SeedNpcBuyers", conn =>
                    InvokeGeneratedReducer(conn, "SeedWorldPlotNpcBuyers")),
                RiftWorldTownRunNpcAuctionCommand c => WithAdmin("TownEconomy.RunNpcAuction", conn =>
                    InvokeGeneratedReducer(conn, "RunWorldPlotTownNpcAuction", c.ListingId)),
                RiftWorldTownSettleAuctionCommand c => WithAdmin("TownEconomy.SettleAuction", conn =>
                    InvokeGeneratedReducer(conn, "SettleExpiredWorldPlotTownAuction", c.ListingId)),
                RiftWorldTownProcessAuctionTickCommand => WithAdmin("TownEconomy.ProcessAuctionTick", conn =>
                    InvokeGeneratedReducer(conn, "ProcessWorldPlotTownAuctionTick")),
                WorldPlotDungeonRequestCommand c => WithPlayerOrAdmin("WorldPlot.Dungeon.RequestInstance", conn =>
                    InvokeGeneratedReducer(conn, "RequestWorldPlotDungeonInstance", c.PlotId, c.RequestId)),
                WorldPlotPresenceAutomationUpsertRuleCommand c => WithPlayerOrAdmin("WorldPlot.PresenceAutomation.UpsertRule", conn =>
                    InvokeGeneratedReducer(conn, "OwnerUpsertWorldPlotPresenceAutomationRule", c.PlotId, c.RuleId, c.EventType, c.ActionType, c.ConfigJson, c.Enabled)),
                WorldPlotPresenceAutomationDeleteRuleCommand c => WithPlayerOrAdmin("WorldPlot.PresenceAutomation.DeleteRule", conn =>
                    InvokeGeneratedReducer(conn, "OwnerDeleteWorldPlotPresenceAutomationRule", c.PlotId, c.RuleId)),
                WorldPlotOperationCommand c => DispatchWorldPlot(c.Command),
                // RIFTWORLD_PLOT_GATE_CSHARP15_UNIFIED_WRAPPER_ROUTE_V1
                RiftWorldPlotGateOperationCommand c => DispatchPlotGate(c.Command),
                _ => RiftWorldCommandResult.Rejected("command", "No route is registered for " + command.GetType().Name + ".")
            };
        }
        catch (Exception ex)
        {
            return RiftWorldCommandResult.Rejected(command.GetType().Name, ex.Message);
        }
    }

    // RIFTWORLD_PLOT_GATE_CSHARP15_UNIFIED_DISPATCHER_V1
    /// <summary>
    /// Single Game3D routing authority for monitor, policy, invitation,
    /// presence and gate-admission commands. Existing public command records
    /// remain compatibility cases and are forwarded here.
    /// </summary>
    private static RiftWorldCommandResult DispatchPlotGate(RiftWorldPlotGateCommand command)
    {
        return command switch
        {
            WorldPlotGateEnsureCommand c => WithPlayerOrAdmin("WorldPlot.Gate.Ensure", conn =>
                InvokeGeneratedReducer(conn, "EnsureWorldPlotGateMonitorForOwner", c.PlotId)),
            WorldPlotGateMigrateCommand => WithAdmin("WorldPlot.Gate.Migrate", conn =>
                InvokeGeneratedReducer(conn, "MigrateWorldPlotGateMonitors")),
            WorldPlotGateConfigureCommand c => WithPlayerOrAdmin("WorldPlot.Gate.Configure", conn =>
                InvokeGeneratedReducer(conn, "OwnerConfigureWorldPlotGateMonitor", c.PlotId, c.Enabled)),
            WorldPlotGateUpsertRuleCommand c => WithPlayerOrAdmin("WorldPlot.Gate.UpsertRule", conn =>
                InvokeGeneratedReducer(conn, "OwnerUpsertWorldPlotGateRule",
                    c.PlotId, c.RuleId, c.SubjectType, c.MatchValue, c.Effect, c.Message, c.Enabled)),
            WorldPlotGateDeleteRuleCommand c => WithPlayerOrAdmin("WorldPlot.Gate.DeleteRule", conn =>
                InvokeGeneratedReducer(conn, "OwnerDeleteWorldPlotGateRule", c.PlotId, c.RuleId)),
            WorldPlotGateAdmissionCommand c => WithPlayer("WorldPlot.Gate.Admission", conn =>
                InvokeGeneratedReducer(conn, "RequestWorldPlotGateEntry", c.PlotId)),
            WorldPlotGateSavePolicyCommand c => WithPlayerOrAdmin("WorldPlot.Gate.SavePolicy", conn =>
                InvokeGeneratedReducer(conn, "OwnerSaveWorldPlotGatePolicy", c.PlotId, c.Enabled, c.AccessMode,
                    c.MinimumPlayerLevel, c.AllowVisitorsToBuild, c.AllowVisitorsToUseStations, c.AllowVisitorsToOpenStorage)),
            WorldPlotGateSetMemberCommand c => WithPlayerOrAdmin("WorldPlot.Gate.SetMember", conn =>
                InvokeGeneratedReducer(conn, "OwnerSetWorldPlotGateMember", c.PlotId, c.MemberIdentity, c.Role)),
            WorldPlotGateRemoveMemberCommand c => WithPlayerOrAdmin("WorldPlot.Gate.RemoveMember", conn =>
                InvokeGeneratedReducer(conn, "OwnerRemoveWorldPlotGateMember", c.PlotId, c.MemberIdentity)),
            WorldPlotGateCreateInvitationCommand c => WithPlayerOrAdmin("WorldPlot.Gate.CreateInvitation", conn =>
                InvokeGeneratedReducer(conn, "OwnerCreateWorldPlotGateInvitation", c.PlotId,
                    c.InvitationId, c.TargetIdentity, c.DurationMinutes, c.Role)),
            WorldPlotGateRevokeInvitationCommand c => WithPlayerOrAdmin("WorldPlot.Gate.RevokeInvitation", conn =>
                InvokeGeneratedReducer(conn, "OwnerRevokeWorldPlotGateInvitation", c.PlotId, c.InvitationId)),
            WorldPlotGatePolicyAdmissionCommand c => WithPlayer("WorldPlot.Gate.PolicyAdmission", conn =>
                InvokeGeneratedReducer(conn, "RequestWorldPlotGateAdmission", c.PlotId, c.RequestId)),
            WorldPlotGatePresenceHeartbeatCommand => WithPlayer("WorldPlot.Gate.PresenceHeartbeat", conn =>
                InvokeGeneratedReducer(conn, "RefreshMyWorldPlotGatePresence")),
            WorldPlotGateBlockPlayerCommand c => WithPlayerOrAdmin("WorldPlot.Gate.BlockPlayer", conn =>
                InvokeGeneratedReducer(conn, "OwnerBlockWorldPlotGatePlayer", c.PlotId, c.PlayerIdentity, c.Reason)),
            WorldPlotGateUnblockPlayerCommand c => WithPlayerOrAdmin("WorldPlot.Gate.UnblockPlayer", conn =>
                InvokeGeneratedReducer(conn, "OwnerUnblockWorldPlotGatePlayer", c.PlotId, c.PlayerIdentity)),
            _ => RiftWorldCommandResult.Rejected("WorldPlot.Gate", "No route is registered for " + command.GetType().Name + ".")
        };
    }
    private static RiftWorldCommandResult WithPlayer(string route, Action<DbConnection> send)
    {
        NetClient? player = NetClient.Current;
        if (player is null || !player.Ready || player.Conn is null)
            return RiftWorldCommandResult.Rejected(route, "The normal player connection is not ready.");

        send(player.Conn);
        return RiftWorldCommandResult.Queued(route, route + " request queued on the player connection.");
    }

    private static RiftWorldCommandResult WithAdmin(string route, Action<DbConnection> send)
    {
        if (!RiftWorldAdminSession.CanAdmin)
            return RiftWorldCommandResult.Rejected(route, "The shared administrator connection is offline, unsubscribed or not authorized.");

        DbConnection? admin = RiftWorldAdminSession.Connection;
        if (admin is null)
            return RiftWorldCommandResult.Rejected(route, "The shared administrator connection is unavailable.");

        send(admin);
        return RiftWorldCommandResult.Queued(route, route + " request queued on the shared administrator connection.");
    }

    private static RiftWorldCommandResult WithPlayerOrAdmin(string route, Action<DbConnection> send)
    {
        // Prefer the authorized shared admin session when it is active. Otherwise
        // use the current player session, letting the server validate plot ownership.
        if (RiftWorldAdminSession.CanAdmin && RiftWorldAdminSession.Connection is DbConnection admin)
        {
            send(admin);
            return RiftWorldCommandResult.Queued(route, route + " request queued on the shared administrator connection.");
        }

        NetClient? player = NetClient.Current;
        if (player is null || !player.Ready || player.Conn is null)
            return RiftWorldCommandResult.Rejected(route, "Neither an authorized admin session nor a ready player connection is available.");

        send(player.Conn);
        return RiftWorldCommandResult.Queued(route, route + " request queued on the player connection.");
    }

    private static void InvokeGeneratedReducer(DbConnection connection, string reducerName, params object?[] arguments)
    {
        object reducers = connection.Reducers;
        MethodInfo? reducer = reducers.GetType()
            .GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .FirstOrDefault(method =>
                string.Equals(method.Name, reducerName, StringComparison.Ordinal) &&
                method.GetParameters().Length == arguments.Length);

        if (reducer is null)
            throw new InvalidOperationException(
                "Generated bindings do not contain reducer '" + reducerName +
                "'. Run spacetime generate after adding the new root reducers, then rebuild Game3D.");

        try
        {
            reducer.Invoke(reducers, arguments);
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            throw new InvalidOperationException(ex.InnerException.Message, ex.InnerException);
        }
    }

    private static RiftWorldCommandResult DispatchWorldPlot(WorldPlotCommand command)
    {
        WorldPlotCommandBridge<WorldPlotCommand>? bridge = _worldPlotBridge;
        if (bridge is null)
            return RiftWorldCommandResult.Rejected("WorldPlots", "The existing WorldPlotCommand bridge has not been registered yet.");

        bridge.SendAsync(command).AsTask().GetAwaiter().GetResult();
        return RiftWorldCommandResult.Queued("WorldPlots", "WorldPlotCommand " + command.GetType().Name + " was forwarded to the existing Game3D plot dispatcher.");
    }
}

