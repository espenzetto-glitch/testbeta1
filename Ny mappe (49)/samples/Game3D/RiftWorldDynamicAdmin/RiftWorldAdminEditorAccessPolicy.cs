#nullable enable
using System;
using System.Linq;
using System.Text.Json;
using global::RiftWorld.Net;

namespace Game3D.RiftWorldDynamicAdmin;

public sealed record RiftWorldAdminEditorRuntimeSettings(
    string EditorId,
    bool ReadOnly,
    bool RequireConfirmation,
    int RefreshIntervalMilliseconds,
    string DefaultPlotId,
    string PermissionProfile);

public sealed record RiftWorldAdminEditorCapability(
    bool CanRead,
    bool CanWrite,
    string ReadPermission,
    string WritePermission,
    string Explanation,
    RiftWorldAdminEditorRuntimeSettings Settings);

/// <summary>
/// Local least-privilege policy for the workspace. This is a UI safety layer only;
/// the existing SpacetimeDB reducers remain the final authorization authority.
/// Server module ConfigJson may tighten access, but cannot grant a permission.
/// </summary>
public static class RiftWorldAdminEditorAccessPolicy
{
    public static RiftWorldAdminEditorCapability ForEditor(string editorId, RiftWorldAdminLiveStateSnapshot state)
    {
        string readPermission = editorId switch
        {
            "players" or "multiplayer" => "players.read",
            "world-plots" => "plots.read",
            "gate" => "gate.read",
            "dungeons" => "dungeons.read",
            "town-economy" => "economy.read",
            "worldstream" => "worldstream.read",
            "diskshape" => "diskshape.read",
            "activity" => "admin.audit.read",
            "modules" => "admin.modules.read",
            _ => "admin.read"
        };
        string writePermission = editorId switch
        {
            "world-rules" => "world.rules.write",
            "abilities" => "abilities.write",
            "world-plots" => "plots.permissions.write",
            "gate" => "gate.rules.write",
            "dungeons" => "dungeons.write",
            "town-economy" => "economy.bid / economy.admin",
            "async-idc" => "asyncidc.publish",
            "modules" => "admin.modules.write",
            "world3d" => "world3d.write",
            _ => "read-only"
        };

        RiftWorldAdminEditorRuntimeSettings settings = ReadSettings(editorId, state);
        bool configuredAdminOnly = settings.PermissionProfile.Equals("admin-only", StringComparison.OrdinalIgnoreCase);
        bool adminOnlyRead = (editorId is "activity" or "modules") || configuredAdminOnly;
        bool canRead = state.Connected && (!adminOnlyRead || state.IsAdmin);
        bool hasPotentialWrite = state.IsAdmin || (editorId switch
        {
            // The existing backend owner-gate reducers authorize plot owner/admin,
            // not Gate managers. Keep the local control consistent with that authority.
            "world-plots" or "gate" => state.Plots.Any(p => CanManagePlot(p.Get("PlotId"), state, allowManager: true)),
            "dungeons" => state.Plots.Any(p => CanManagePlot(p.Get("PlotId"), state, allowManager: false)),
            "town-economy" => state.Players.Any(p => Same(p.Get("Identity"), state.Identity)) &&
                state.AuctionListings.Any(a => !a.GetBool("IsClosed") && !a.GetBool("WasSettled")),
            "world-rules" or "abilities" or "async-idc" or "modules" => false,
            _ => false
        });
        if (settings.PermissionProfile.Equals("read-only", StringComparison.OrdinalIgnoreCase))
            hasPotentialWrite = false;
        if (settings.PermissionProfile.Equals("admin-only", StringComparison.OrdinalIgnoreCase) && !state.IsAdmin)
            hasPotentialWrite = false;
        bool canWrite = canRead && hasPotentialWrite && !settings.ReadOnly && writePermission != "read-only";
        string explanation = !state.Connected ? "Waiting for the shared SpacetimeDB subscription." :
            adminOnlyRead && !state.IsAdmin ? "This editor requires the RiftWorld administrator session." :
            settings.ReadOnly ? "This editor is configured as read-only." :
            canWrite ? "The local permission profile allows this editor; the server still validates every reducer." :
            "Read access is available. Write access requires an administrator or the relevant plot ownership permission.";
        return new RiftWorldAdminEditorCapability(canRead, canWrite, readPermission, writePermission, explanation, settings);
    }

    public static bool CanExecute(RiftWorldAdminOperation operation, RiftWorldAdminLiveStateSnapshot state, out string reason)
    {
        reason = string.Empty;
        if (!state.Connected)
        {
            reason = "The shared SpacetimeDB subscription is not ready. No command was sent.";
            return false;
        }

        string editorId = RiftWorldAdminOperationRouting.EditorFor(operation);
        RiftWorldAdminEditorRuntimeSettings settings = ReadSettings(editorId, state);
        if ((editorId == "activity" || editorId == "modules" ||
             settings.PermissionProfile.Equals("admin-only", StringComparison.OrdinalIgnoreCase)) && !state.IsAdmin)
        {
            reason = "The " + editorId + " editor requires the RiftWorld administrator session.";
            return false;
        }
        if (settings.ReadOnly && IsWriteOperation(operation))
        {
            reason = "The " + editorId + " editor is configured as read-only.";
            return false;
        }
        if (settings.PermissionProfile.Equals("read-only", StringComparison.OrdinalIgnoreCase) && IsWriteOperation(operation))
        {
            reason = "The " + editorId + " permission profile is read-only.";
            return false;
        }
        bool allowed = operation switch
        {
            InspectPlayerOperation x => state.IsAdmin || Same(x.PlayerIdentity, state.Identity),
            InspectPlotOperation x => state.IsAdmin || state.FindPlot(x.PlotId) is not null,
            RefreshMultiplayerRosterOperation or InspectWorldStreamOperation or InspectDiskShapeOperation => true,
            LoadAdminActivityOperation => state.IsAdmin,
            RefreshAdminEditorOperation x => state.IsAdmin || (x.EditorId != "activity" && x.EditorId != "modules"),

            UpdateWorldRulesOperation or SetAbilityEnabledOperation or SpawnExtraWaveOperation or
                PublishAsyncWorldEventOperation or SetAdminModuleEnabledOperation or UpdateAdminEditorConfigOperation or
                AwardTownExperienceOperation or DamageTownBuildingOperation or SeedTownNpcBuyersOperation or
                RunTownNpcAuctionOperation or SettleTownAuctionOperation or ProcessTownAuctionTickOperation
                => state.IsAdmin,

            UpdatePlotAccessOperation x => CanManagePlot(x.PlotId, state, allowManager: true) &&
                (!x.Granted || !string.Equals(x.Permission, "manager", StringComparison.OrdinalIgnoreCase) || state.IsAdmin ||
                 (state.FindPlot(x.PlotId) is RiftWorldAdminLiveRow grantPlot && IsOwner(grantPlot, state.Identity))),
            UpdateGateAccessPolicyOperation x => CanManagePlot(x.PlotId, state, allowManager: true),
            ConfigureGateMonitorOperation x => CanManagePlot(x.PlotId, state, allowManager: false),
            UpsertGateRuleOperation x => CanManagePlot(x.PlotId, state, allowManager: false),
            DeleteGateRuleOperation x => CanManagePlot(x.PlotId, state, allowManager: false),
            ConfigureWorldPlotDungeonOperation x => CanManagePlot(x.PlotId, state, allowManager: false),
            RequestDungeonInstanceOperation x => CanManagePlot(x.PlotId, state, allowManager: false),
            PlaceTownAuctionBidOperation x => state.Players.Any(p => Same(p.Get("Identity"), state.Identity)) &&
                state.AuctionListings.Any(r => Same(r.Get("ListingId"), x.ListingId) && !r.GetBool("IsClosed") && !r.GetBool("WasSettled")),
            SyncWorld3DSceneOperation => false,
            ReplayAsyncIdcEventOperation => false,
            UpdateTownAuctionOperation => false,
            _ => false
        };

        if (allowed) return true;
        reason = operation switch
        {
            UpdatePlotAccessOperation x => "Only the plot owner, an authorized plot manager or a RiftWorld administrator can change membership for " + x.PlotId + ".",
            UpdateGateAccessPolicyOperation x => "Only the plot owner, an authorized plot manager or a RiftWorld administrator can change modern Gate access policy for " + x.PlotId + ".",
            ConfigureGateMonitorOperation x => "Only the plot owner or a RiftWorld administrator can enable or disable the legacy Gate Monitor for " + x.PlotId + ".",
            UpsertGateRuleOperation x => "Only the plot owner or a RiftWorld administrator can edit legacy Gate Monitor rules for " + x.PlotId + ".",
            DeleteGateRuleOperation x => "Only the plot owner or a RiftWorld administrator can delete legacy Gate Monitor rules for " + x.PlotId + ".",
            ConfigureWorldPlotDungeonOperation x => "Only the plot owner or a RiftWorld administrator can configure the dungeon for " + x.PlotId + ".",
            RequestDungeonInstanceOperation x => "Only the plot owner or a RiftWorld administrator can request a dungeon instance for " + x.PlotId + ".",
            PlaceTownAuctionBidOperation => "Bidding requires your registered character and an active auction listing in the subscribed cache.",
            SyncWorld3DSceneOperation => "Use the existing Legacy Studio chunked scene uploader.",
            ReplayAsyncIdcEventOperation => "No event-replay reducer is present in the supplied backend contract.",
            UpdateTownAuctionOperation => "No generic auction-edit reducer is exposed by the supplied backend.",
            _ => "This operation is not permitted by the local editor policy. The server remains authoritative."
        };
        return false;
    }

    public static bool CanManagePlot(string plotId, RiftWorldAdminLiveStateSnapshot state, bool allowManager)
    {
        if (state.IsAdmin) return true;
        RiftWorldAdminLiveRow? plot = state.FindPlot(plotId);
        if (plot is null || !plot.GetBool("Owned")) return false;
        if (Same(plot.Get("Owner"), state.Identity)) return true;
        if (!allowManager) return false;

        bool memberManager = state.GateMembersFor(plotId).Any(row =>
            Same(row.Get("MemberIdentity"), state.Identity) &&
            string.Equals(row.Get("Role"), "manager", StringComparison.OrdinalIgnoreCase));
        if (memberManager) return true;

        long nowMicroseconds = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 1000L;
        return state.GateInvitationsFor(plotId).Any(row =>
            Same(row.Get("TargetIdentity"), state.Identity) &&
            string.Equals(row.Get("Role"), "manager", StringComparison.OrdinalIgnoreCase) &&
            !row.GetBool("Revoked") &&
            long.TryParse(row.Get("ExpiresUnixMicroseconds"), out long expires) && expires > nowMicroseconds);
    }

    public static bool IsWriteOperation(RiftWorldAdminOperation operation)
        => operation is not (InspectPlayerOperation or InspectPlotOperation or RefreshMultiplayerRosterOperation or
            InspectWorldStreamOperation or InspectDiskShapeOperation or LoadAdminActivityOperation or RefreshAdminEditorOperation);

    public static RiftWorldAdminEditorRuntimeSettings SettingsForEditor(string editorId, RiftWorldAdminLiveStateSnapshot state)
        => ReadSettings(editorId, state);

    private static RiftWorldAdminEditorRuntimeSettings ReadSettings(string editorId, RiftWorldAdminLiveStateSnapshot state)
    {
        RiftWorldAdminLiveRow? module = state.ModuleManifest.FirstOrDefault(row =>
            string.Equals(row.Get("ModuleId"), editorId, StringComparison.OrdinalIgnoreCase));
        bool readOnly = false;
        bool confirmation = false;
        int refreshMs = 300;
        string defaultPlot = string.Empty;
        string profile = "standard";
        string json = module?.Get("ConfigJson", "{}") ?? "{}";
        try
        {
            using JsonDocument document = JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
            if (document.RootElement.ValueKind == JsonValueKind.Object)
            {
                JsonElement root = document.RootElement;
                if (root.TryGetProperty("readOnly", out JsonElement ro) && ro.ValueKind is JsonValueKind.True or JsonValueKind.False)
                    readOnly = ro.GetBoolean();
                if (root.TryGetProperty("requireConfirmation", out JsonElement confirm) && confirm.ValueKind is JsonValueKind.True or JsonValueKind.False)
                    confirmation = confirm.GetBoolean();
                if (root.TryGetProperty("refreshIntervalMs", out JsonElement refresh) && refresh.TryGetInt32(out int parsed))
                    refreshMs = Math.Clamp(parsed, 200, 10000);
                if (root.TryGetProperty("defaultPlotId", out JsonElement plot) && plot.ValueKind == JsonValueKind.String)
                    defaultPlot = (plot.GetString() ?? string.Empty).Trim();
                if (root.TryGetProperty("permissionProfile", out JsonElement perm) && perm.ValueKind == JsonValueKind.String)
                    profile = (perm.GetString() ?? "standard").Trim();
            }
        }
        catch
        {
            // Invalid optional UI settings fall back to safe read/write defaults; they never grant server rights.
        }
        if (!new[] { "standard", "read-only", "admin-only" }.Contains(profile, StringComparer.OrdinalIgnoreCase))
            profile = "standard";
        return new RiftWorldAdminEditorRuntimeSettings(editorId, readOnly, confirmation, refreshMs, defaultPlot, profile);
    }

    private static bool IsOwner(RiftWorldAdminLiveRow plot, string identity)
        => plot.GetBool("Owned") && Same(plot.Get("Owner"), identity);

    private static bool Same(string left, string right)
        => string.Equals(RiftWorldAdminLiveStateSnapshot.NormalizeIdentity(left),
            RiftWorldAdminLiveStateSnapshot.NormalizeIdentity(right), StringComparison.OrdinalIgnoreCase);
}
