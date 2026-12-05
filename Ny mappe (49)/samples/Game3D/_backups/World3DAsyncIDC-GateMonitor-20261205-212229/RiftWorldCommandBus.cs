#nullable enable
using System;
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
    AdminPublishAsyncWorldEventCommand);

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

                WorldPlotOperationCommand c => DispatchWorldPlot(c.Command),
                _ => RiftWorldCommandResult.Rejected("command", "No route is registered for " + command.GetType().Name + ".")
            };
        }
        catch (Exception ex)
        {
            return RiftWorldCommandResult.Rejected(command.GetType().Name, ex.Message);
        }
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

    private static RiftWorldCommandResult DispatchWorldPlot(WorldPlotCommand command)
    {
        WorldPlotCommandBridge<WorldPlotCommand>? bridge = _worldPlotBridge;
        if (bridge is null)
            return RiftWorldCommandResult.Rejected("WorldPlots", "The existing WorldPlotCommand bridge has not been registered yet.");

        bridge.SendAsync(command).AsTask().GetAwaiter().GetResult();
        return RiftWorldCommandResult.Queued("WorldPlots", "WorldPlotCommand " + command.GetType().Name + " was forwarded to the existing Game3D plot dispatcher.");
    }
}
