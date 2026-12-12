#nullable enable
using System;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Game3D.RiftWorldDynamicAdmin;

/// <summary>
/// Bridges the workspace operation union to the existing Game3D RiftWorldCommand
/// union. All writes still pass through RiftWorldCommandBus and its existing
/// player/admin authorization selection; this adapter never creates a connection.
/// </summary>
public sealed class RiftWorldAdminWorkspaceBusTransport : IRiftWorldAdminOperationTransport
{
    public ValueTask<RiftWorldAdminOperationResult> ExecuteAsync(
        RiftWorldAdminOperation operation,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            return ValueTask.FromResult(Dispatch(operation));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return ValueTask.FromResult<RiftWorldAdminOperationResult>(
                new AdminOperationRejected("workspace.transport", ex.GetBaseException().Message));
        }
    }

    private static RiftWorldAdminOperationResult Dispatch(RiftWorldAdminOperation operation)
        => operation switch
        {
            UpdateWorldRulesOperation x => Send(
                global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.AdminApplyWorldRulesCommand(
                        checked((uint)x.Waves), x.Bosses > 0, x.RespawnEnabled,
                        checked((uint)MathF.Round(x.DamageMultiplier)))),
                "world-rules"),

            SetAbilityEnabledOperation x => Send(
                global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.AdminSetAbilityEnabledCommand(x.AbilityCode, x.Enabled)),
                "abilities"),

            SpawnExtraWaveOperation x => SpawnWaves(x.Count),

            UpdatePlotAccessOperation x => Send(
                x.Granted
                    ? global::Game3D.RiftWorldCommandBus.Dispatch(
                        new global::Game3D.WorldPlotGateSetMemberCommand(x.PlotId, x.PlayerIdentity, x.Permission))
                    : global::Game3D.RiftWorldCommandBus.Dispatch(
                        new global::Game3D.WorldPlotGateRemoveMemberCommand(x.PlotId, x.PlayerIdentity)),
                "world-plots"),

            UpsertGateRuleOperation x => Send(
                global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.WorldPlotGateUpsertRuleCommand(
                        x.PlotId, x.RuleId, x.Subject, x.MatchValue, x.Effect, x.Message, x.Enabled)),
                "gate"),

            ConfigureDungeonOperation x => ConfigureDungeonFromJson(x),

            ConfigureWorldPlotDungeonOperation x => Send(
                global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.WorldPlotConfigureDungeonCommand(
                        x.PlotId, x.Enabled, x.DungeonType, x.Difficulty, x.MaxPartySize)),
                "dungeons"),

            PublishAsyncWorldEventOperation x => Send(
                global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.AdminPublishAsyncWorldEventCommand(x.EventType, x.Payload)),
                "async-idc"),

            AwardTownExperienceOperation x => Send(
                global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.RiftWorldTownAwardExperienceCommand(x.PlotId, x.Amount)),
                "town-economy"),

            DamageTownBuildingOperation x => Send(
                global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.RiftWorldTownDamageBuildingCommand(x.PlotId, x.Damage, x.Source)),
                "town-economy"),

            SeedTownNpcBuyersOperation => Send(
                global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.RiftWorldTownSeedNpcBuyersCommand()),
                "town-economy"),

            RunTownNpcAuctionOperation x => Send(
                global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.RiftWorldTownRunNpcAuctionCommand(x.ListingId)),
                "town-economy"),

            SettleTownAuctionOperation x => Send(
                global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.RiftWorldTownSettleAuctionCommand(x.ListingId)),
                "town-economy"),

            PlaceTownAuctionBidOperation x => Send(
                global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.RiftWorldTownPlaceAuctionBidCommand(x.ListingId, x.Amount)),
                "town-economy"),

            ProcessTownAuctionTickOperation => Send(
                global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.RiftWorldTownProcessAuctionTickCommand()),
                "town-economy"),

            SetAdminModuleEnabledOperation x => Send(
                global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.AdminStudioModuleSetEnabledCommand(x.ModuleId, x.Enabled)),
                "modules"),

            InspectPlayerOperation x => Local("players", "Using the existing subscribed player cache for " + x.PlayerIdentity + "."),
            InspectPlotOperation x => Local("world-plots", "Using the existing subscribed plot cache for " + x.PlotId + "."),
            RefreshMultiplayerRosterOperation => Local("multiplayer", "Multiplayer roster reads the existing NetClient subscription cache."),
            InspectWorldStreamOperation x => Local("worldstream", "WorldStream cache inspection requested for region " + x.RegionId + "."),
            InspectDiskShapeOperation x => Local("diskshape", "DiskShape remains attached through the existing connection hub."),
            LoadAdminActivityOperation x => Local("activity", "Showing the existing local activity and reducer log projection (limit " + x.MaximumRows + ")."),
            RefreshAdminEditorOperation x => Local(x.EditorId, "Refreshed the local " + x.EditorId + " editor projection."),

            SyncWorld3DSceneOperation x => Rejected("world3d.chunked-upload-required",
                "World3D scene saves require the existing begin-upload / chunk-upload / commit sequence. Open Legacy Studio to use the current scene uploader for " + x.SceneId + "."),
            ReplayAsyncIdcEventOperation x => Rejected("asyncidc.replay-not-exposed",
                "The supplied backend source exposes PublishRiftWorldAsyncEvent, but no event-replay reducer. Use Publish Event instead."),
            UpdateTownAuctionOperation => Rejected("town.auction-mutation-not-exposed",
                "The supplied backend does not expose a generic auction-edit reducer. Use the specific bid, NPC auction, settle or tick actions."),

            _ => Rejected("workspace.operation-unmapped", "No safe route exists for this workspace operation. No server action was sent.")
        };

    private static RiftWorldAdminOperationResult ConfigureDungeonFromJson(ConfigureDungeonOperation operation)
    {
        using JsonDocument document = JsonDocument.Parse(operation.ConfigJson);
        JsonElement root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            return Rejected("dungeon.config.invalid", "Dungeon configuration must be a JSON object.");

        bool enabled = ReadBool(root, "enabled", true);
        string dungeonType = ReadString(root, "dungeonType", "standard");
        string difficulty = ReadString(root, "difficulty", "normal");
        uint maxPartySize = ReadUInt(root, "maxPartySize", 4);

        return Send(
            global::Game3D.RiftWorldCommandBus.Dispatch(
                new global::Game3D.WorldPlotConfigureDungeonCommand(
                    operation.DungeonId, enabled, dungeonType, difficulty, maxPartySize)),
            "dungeons");
    }

    private static string ReadString(JsonElement root, string name, string fallback)
        => root.TryGetProperty(name, out JsonElement value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? fallback : fallback;

    private static bool ReadBool(JsonElement root, string name, bool fallback)
        => root.TryGetProperty(name, out JsonElement value) &&
           (value.ValueKind == JsonValueKind.True || value.ValueKind == JsonValueKind.False)
            ? value.GetBoolean() : fallback;

    private static uint ReadUInt(JsonElement root, string name, uint fallback)
        => root.TryGetProperty(name, out JsonElement value) && value.TryGetUInt32(out uint parsed)
            ? parsed : fallback;

    private static RiftWorldAdminOperationResult SpawnWaves(int count)
    {
        for (int i = 0; i < count; i++)
        {
            var result = global::Game3D.RiftWorldCommandBus.Dispatch(
                new global::Game3D.AdminSpawnExtraWaveCommand());
            if (!result.Accepted)
                return Send(result, "world-rules", "Stopped after " + i + " of " + count + " wave request(s).");
        }
        return new AdminOperationAccepted(Guid.NewGuid().ToString("N"),
            count + " extra wave request(s) queued through the existing command bus.");
    }

    private static RiftWorldAdminOperationResult Send(
        global::Game3D.RiftWorldCommandResult result,
        string editorId,
        string? prefix = null)
    {
        string message = string.IsNullOrWhiteSpace(prefix) ? result.Message : prefix + " " + result.Message;
        return result.Accepted
            ? new AdminOperationAccepted(Guid.NewGuid().ToString("N"), message)
            : new AdminOperationRejected(result.Route, message);
    }

    private static RiftWorldAdminOperationResult Local(string editorId, string message)
        => new AdminOperationAccepted("local:" + editorId, message);

    private static RiftWorldAdminOperationResult Rejected(string code, string message)
        => new AdminOperationRejected(code, message);
}
