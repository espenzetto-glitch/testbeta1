#nullable enable
using System;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SpacetimeDB;
using DbConnection = SpacetimeDB.Types.DbConnection;
using global::RiftWorld.Net;

namespace Game3D.RiftWorldDynamicAdmin;

/// <summary>
/// The sole workspace write adapter. It reads the shared subscription cache for
/// local least-privilege checks, then forwards approved operations to the
/// pre-existing RiftWorldCommandBus. SpacetimeDB reducers remain authoritative.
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
    {
        NetClient? player = NetClient.Current;
        DbConnection? connection = player?.Conn ?? global::Game3D.RiftWorldAdminSession.Connection;
        bool subscribed = player?.Ready == true || global::Game3D.RiftWorldAdminSession.IsSubscribed;
        string identity = !string.IsNullOrWhiteSpace(player?.Identity)
            ? player!.Identity
            : global::Game3D.RiftWorldAdminSession.Identity;
        RiftWorldAdminLiveStateSnapshot live = RiftWorldAdminLiveStateProjection.Capture(
            connection, identity, subscribed);

        if (!RiftWorldAdminEditorAccessPolicy.CanExecute(operation, live, out string reason))
            return Rejected("workspace.permission-denied", reason);

        return DispatchAuthorized(operation, live);
    }

    private static RiftWorldAdminOperationResult DispatchAuthorized(
        RiftWorldAdminOperation operation,
        RiftWorldAdminLiveStateSnapshot live)
        => operation switch
        {
            UpdateWorldRulesOperation x => Send(
                global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.AdminApplyWorldRulesCommand(
                        checked((uint)x.Waves), x.Bosses > 0, x.RespawnEnabled,
                        checked((uint)MathF.Round(x.DamageMultiplier)))),
                "world-rules", "AdminSetWorldRules"),

            SetAbilityEnabledOperation x => Send(
                global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.AdminSetAbilityEnabledCommand(x.AbilityCode, x.Enabled)),
                "abilities", "AdminSetAbilityEnabled"),

            SpawnExtraWaveOperation x => SpawnWaves(x.Count),

            UpdatePlotAccessOperation x => Send(
                x.Granted
                    ? global::Game3D.RiftWorldCommandBus.Dispatch(
                        new global::Game3D.WorldPlotGateSetMemberCommand(x.PlotId, x.PlayerIdentity, x.Permission))
                    : global::Game3D.RiftWorldCommandBus.Dispatch(
                        new global::Game3D.WorldPlotGateRemoveMemberCommand(x.PlotId, x.PlayerIdentity)),
                "world-plots", x.Granted ? "OwnerSetWorldPlotGateMember" : "OwnerRemoveWorldPlotGateMember"),

            ConfigureGateMonitorOperation x => Send(
                global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.WorldPlotGateConfigureCommand(x.PlotId, x.Enabled)),
                "gate", "OwnerConfigureWorldPlotGateMonitor"),

            UpdateGateAccessPolicyOperation x => Send(
                global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.WorldPlotGateSavePolicyCommand(
                        x.PlotId, x.Enabled, x.AccessMode, x.MinimumPlayerLevel,
                        x.AllowVisitorsToBuild, x.AllowVisitorsToUseStations, x.AllowVisitorsToOpenStorage)),
                "gate", "OwnerSaveWorldPlotGatePolicy"),

            UpsertGateRuleOperation x => Send(
                global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.WorldPlotGateUpsertRuleCommand(
                        x.PlotId, x.RuleId, x.Subject, x.MatchValue, x.Effect, x.Message, x.Enabled)),
                "gate", "OwnerUpsertWorldPlotGateRule"),

            DeleteGateRuleOperation x => Send(
                global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.WorldPlotGateDeleteRuleCommand(x.PlotId, x.RuleId)),
                "gate", "OwnerDeleteWorldPlotGateRule"),

            ConfigureDungeonOperation x => ConfigureDungeonFromJson(x),

            ConfigureWorldPlotDungeonOperation x => Send(
                global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.WorldPlotConfigureDungeonCommand(
                        x.PlotId, x.Enabled, x.DungeonType, x.Difficulty, x.MaxPartySize)),
                "dungeons", "ConfigureWorldPlotDungeon"),

            RequestDungeonInstanceOperation x => BeginDungeonAdmission(x.PlotId),

            PublishAsyncWorldEventOperation x => Send(
                global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.AdminPublishAsyncWorldEventCommand(x.EventType, x.Payload)),
                "async-idc", "PublishRiftWorldAsyncEvent"),

            AwardTownExperienceOperation x => Send(
                global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.RiftWorldTownAwardExperienceCommand(x.PlotId, x.Amount)),
                "town-economy", "AwardWorldPlotTownExperience"),

            DamageTownBuildingOperation x => Send(
                global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.RiftWorldTownDamageBuildingCommand(x.PlotId, x.Damage, x.Source)),
                "town-economy", "DamageWorldPlotTownBuilding"),

            SeedTownNpcBuyersOperation => Send(
                global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.RiftWorldTownSeedNpcBuyersCommand()),
                "town-economy", "SeedWorldPlotNpcBuyers"),

            RunTownNpcAuctionOperation x => Send(
                global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.RiftWorldTownRunNpcAuctionCommand(x.ListingId)),
                "town-economy", "RunWorldPlotTownNpcAuction"),

            SettleTownAuctionOperation x => Send(
                global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.RiftWorldTownSettleAuctionCommand(x.ListingId)),
                "town-economy", "SettleExpiredWorldPlotTownAuction"),

            PlaceTownAuctionBidOperation x => Send(
                global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.RiftWorldTownPlaceAuctionBidCommand(x.ListingId, x.Amount)),
                "town-economy", "PlaceWorldPlotTownBid"),

            ProcessTownAuctionTickOperation => Send(
                global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.RiftWorldTownProcessAuctionTickCommand()),
                "town-economy", "ProcessWorldPlotTownAuctionTick"),

            SetAdminModuleEnabledOperation x => Send(
                global::Game3D.RiftWorldCommandBus.Dispatch(
                    new global::Game3D.AdminStudioModuleSetEnabledCommand(x.ModuleId, x.Enabled)),
                "modules", "SetRiftWorldAdminStudioModuleEnabled"),
            UpdateAdminEditorConfigOperation x => UpsertEditorConfig(x, live),

            InspectPlayerOperation x => Local("players", DescribePlayer(live, x.PlayerIdentity)),
            InspectPlotOperation x => Local("world-plots", DescribePlot(live, x.PlotId)),
            RefreshMultiplayerRosterOperation => Refresh("multiplayer"),
            InspectWorldStreamOperation x => Local("worldstream", DescribeWorldStream(live, x.RegionId)),
            InspectDiskShapeOperation => Local("diskshape", "DiskShape remains attached through the existing RiftWorldConnectionHub."),
            LoadAdminActivityOperation x => Local("activity", DescribeActivity(live, x.MaximumRows)),
            RefreshAdminEditorOperation x => Refresh(x.EditorId),

            SyncWorld3DSceneOperation x => Rejected("world3d.chunked-upload-required",
                "World3D scene saves require the existing begin-upload / chunk-upload / commit sequence. Open Legacy Studio for " + x.SceneId + "."),
            ReplayAsyncIdcEventOperation => Rejected("asyncidc.replay-not-exposed",
                "The supplied backend exposes async event publishing, but no replay reducer. No replay request was sent."),
            UpdateTownAuctionOperation => Rejected("town.auction-mutation-not-exposed",
                "The supplied backend has no generic auction-edit reducer. Use the specific bid, NPC auction, settle or tick actions."),

            _ => Rejected("workspace.operation-unmapped", "No safe route exists for this workspace operation. No server action was sent.")
        };

    private static RiftWorldAdminOperationResult BeginDungeonAdmission(string plotId)
    {
        bool started = RiftWorldDungeonAdmissionCoordinator.Begin(plotId);
        return started
            ? new AdminOperationAccepted(Guid.NewGuid().ToString("N"), RiftWorldDungeonAdmissionCoordinator.Status)
            : Rejected("dungeon.gate-admission", RiftWorldDungeonAdmissionCoordinator.Status);
    }

    private static RiftWorldAdminOperationResult UpsertEditorConfig(
        UpdateAdminEditorConfigOperation operation,
        RiftWorldAdminLiveStateSnapshot live)
    {
        if (!RiftWorldAdminEditorCatalog.TryGet(operation.ModuleId, out AdminEditorDescriptor descriptor))
            return Rejected("admin.module.unknown", "The selected editor is not in the local allow-list.");

        RiftWorldAdminLiveRow? existing = live.ModuleManifest.FirstOrDefault(row =>
            string.Equals(row.Get("ModuleId"), operation.ModuleId, StringComparison.OrdinalIgnoreCase));
        string title = existing?.Get("Title", descriptor.Title) ?? descriptor.Title;
        string description = existing?.Get("Description", descriptor.Description) ?? descriptor.Description;
        string viewId = existing?.Get("ViewId", operation.ModuleId) ?? operation.ModuleId;
        uint sortOrder = existing?.GetUInt32("SortOrder") ?? checked((uint)Math.Max(0, descriptor.SortOrder));
        bool enabled = existing?.GetBool("Enabled", true) ?? true;

        return Send(
            global::Game3D.RiftWorldCommandBus.Dispatch(
                new global::Game3D.AdminStudioModuleUpsertCommand(
                    operation.ModuleId, title, description, viewId, sortOrder, enabled, operation.ConfigJson)),
            "modules", "UpsertRiftWorldAdminStudioModule", "Saved configuration for " + title + ".");
    }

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
            "dungeons", "ConfigureWorldPlotDungeon");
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
        int queued = 0;
        for (int i = 0; i < count; i++)
        {
            var result = global::Game3D.RiftWorldCommandBus.Dispatch(
                new global::Game3D.AdminSpawnExtraWaveCommand());
            if (!result.Accepted)
                return queued == 0
                    ? new AdminOperationRejected(result.Route, result.Message)
                    : new AdminOperationAccepted(Guid.NewGuid().ToString("N"),
                        "Queued " + queued + " of " + count + " wave requests before rejection: " + result.Message);
            RiftWorldAdminReducerOutcomeMonitor.RecordQueued("AdminSpawnExtraWave", "world-rules", "Extra wave request.");
            queued++;
        }
        return new AdminOperationAccepted(Guid.NewGuid().ToString("N"),
            count + " extra wave request(s) queued through the existing command bus.");
    }

    private static RiftWorldAdminOperationResult Send(
        global::Game3D.RiftWorldCommandResult result,
        string editorId,
        string reducerName,
        string? prefix = null)
    {
        string message = string.IsNullOrWhiteSpace(prefix) ? result.Message : prefix + " " + result.Message;
        if (!result.Accepted)
            return new AdminOperationRejected(result.Route, message);

        string correlation = RiftWorldAdminReducerOutcomeMonitor.RecordQueued(reducerName, editorId, message);
        return new AdminOperationAccepted(correlation, message + " Waiting for the authoritative reducer result and subscribed table update.");
    }

    private static RiftWorldAdminOperationResult Refresh(string editorId)
    {
        RiftWorldAdminLiveStateProjection.Invalidate();
        return Local(editorId, "Refreshed " + editorId + " from the existing subscribed database cache.");
    }

    private static string DescribePlayer(RiftWorldAdminLiveStateSnapshot live, string identity)
    {
        RiftWorldAdminLiveRow? player = live.Players.FirstOrDefault(row =>
            RiftWorldAdminLiveStateSnapshot.NormalizeIdentity(row.Get("Identity"))
                .Equals(RiftWorldAdminLiveStateSnapshot.NormalizeIdentity(identity), StringComparison.OrdinalIgnoreCase));
        if (player is null) return "No subscribed PlayerCharacter row was found for " + identity + ".";
        return "Player " + player.Get("Name") + ": level " + player.Get("Level") + ", XP " + player.Get("Experience") +
            ", gold " + player.Get("Gold") + ", health " + player.Get("Health") + ". Inventory " +
            live.Inventory.Count(row => SameIdentity(row.Get("Owner"), identity)) + ", learned abilities " +
            live.PlayerAbilities.Count(row => SameIdentity(row.Get("Owner"), identity)) + ".";
    }

    private static string DescribePlot(RiftWorldAdminLiveStateSnapshot live, string plotId)
    {
        RiftWorldAdminLiveRow? plot = live.FindPlot(plotId);
        if (plot is null) return "No subscribed plot row was found for " + plotId + ".";
        RiftWorldAdminLiveRow? policy = live.FindGatePolicy(plotId);
        return "Plot " + plotId + ": owned=" + plot.Get("Owned") + ", owner=" + plot.Get("Owner") +
            ", revision=" + plot.Get("Revision") + ", gate=" + (policy?.Get("AccessMode", "default") ?? "default") +
            ", members=" + live.GateMembersFor(plotId).Count + ", rules=" + live.GateRulesFor(plotId).Count + ".";
    }

    private static string DescribeWorldStream(RiftWorldAdminLiveStateSnapshot live, string regionId)
        => "WorldStream region " + regionId + ": subscribed player rows=" + live.WorldPlayers.Count +
           ", entity rows=" + live.WorldEntities.Count + ".";

    private static string DescribeActivity(RiftWorldAdminLiveStateSnapshot live, int maximumRows)
        => "Subscribed activity projection: world commands=" + Math.Min(live.WorldCommands.Count, maximumRows) +
           ", MMO events=" + Math.Min(live.MmoEvents.Count, maximumRows) +
           ", plot audits=" + live.PlotAudits.Count + ", gate audits=" + live.GateAudits.Count + ".";

    private static bool SameIdentity(string left, string right)
        => string.Equals(RiftWorldAdminLiveStateSnapshot.NormalizeIdentity(left),
            RiftWorldAdminLiveStateSnapshot.NormalizeIdentity(right), StringComparison.OrdinalIgnoreCase);

    private static RiftWorldAdminOperationResult Local(string editorId, string message)
        => new AdminOperationAccepted("local:" + editorId, message);

    private static RiftWorldAdminOperationResult Rejected(string code, string message)
        => new AdminOperationRejected(code, message);
}
