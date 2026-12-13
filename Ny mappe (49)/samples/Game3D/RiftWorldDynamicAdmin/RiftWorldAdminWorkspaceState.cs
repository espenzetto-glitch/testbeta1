#nullable enable
using System;
using System.Linq;
using System.Text.Json;

namespace Game3D.RiftWorldDynamicAdmin;

public sealed record RiftWorldAdminWorkspaceState(
    string SelectedEditorId,
    string SearchText,
    float UiScale,
    bool IsBusy,
    string StatusMessage,
    string? LastCorrelationId)
{
    public static RiftWorldAdminWorkspaceState Initial { get; }
        = new("overview", string.Empty, 1.0f, false, "Ready. Select a sub-editor.", null);
}

public static class RiftWorldAdminOperationRouting
{
    public static string EditorFor(RiftWorldAdminOperation operation) => operation switch
    {
        InspectPlayerOperation => "players",
        UpdateWorldRulesOperation => "world-rules",
        SetAbilityEnabledOperation => "abilities",
        SpawnExtraWaveOperation => "world-rules",
        InspectPlotOperation => "world-plots",
        UpdatePlotAccessOperation => "world-plots",
        ConfigureGateMonitorOperation => "gate",
        UpdateGateAccessPolicyOperation => "gate",
        UpsertGateRuleOperation => "gate",
        DeleteGateRuleOperation => "gate",
        UpdateTownAuctionOperation => "town-economy",
        ConfigureDungeonOperation => "dungeons",
        SyncWorld3DSceneOperation => "world3d",
        ReplayAsyncIdcEventOperation => "async-idc",
        RefreshMultiplayerRosterOperation => "multiplayer",
        InspectWorldStreamOperation => "worldstream",
        InspectDiskShapeOperation => "diskshape",
        SetAdminModuleEnabledOperation => "modules",
        UpdateAdminEditorConfigOperation => "modules",
        LoadAdminActivityOperation => "activity",
        ConfigureWorldPlotDungeonOperation => "dungeons",
        RequestDungeonInstanceOperation => "dungeons",
        PublishAsyncWorldEventOperation => "async-idc",
        AwardTownExperienceOperation => "town-economy",
        DamageTownBuildingOperation => "town-economy",
        SeedTownNpcBuyersOperation => "town-economy",
        RunTownNpcAuctionOperation => "town-economy",
        SettleTownAuctionOperation => "town-economy",
        PlaceTownAuctionBidOperation => "town-economy",
        ProcessTownAuctionTickOperation => "town-economy",
        RefreshAdminEditorOperation refresh => refresh.EditorId
    };

    public static string? Validate(RiftWorldAdminOperation operation) => operation switch
    {
        InspectPlayerOperation x => Required(x.PlayerIdentity, "Player identity", 256),
        UpdateWorldRulesOperation x => x.Waves is < 0 or > 100 ? "Waves must be between 0 and 100." :
            x.Bosses is < 0 or > 50 ? "Bosses must be between 0 and 50." :
            !float.IsFinite(x.DamageMultiplier) || x.DamageMultiplier is < 0f or > 2000f ? "Damage multiplier percent must be between 0 and 2000." : null,
        SetAbilityEnabledOperation x => Required(x.AbilityCode, "Ability code", 80),
        SpawnExtraWaveOperation x => x.Count is < 1 or > 20 ? "Wave count must be between 1 and 20." : null,
        InspectPlotOperation x => Required(x.PlotId, "Plot ID", 128),
        UpdatePlotAccessOperation x => Required(x.PlotId, "Plot ID", 128) ?? Required(x.PlayerIdentity, "Player identity", 256) ?? Required(x.Permission, "Permission", 80),
        ConfigureGateMonitorOperation x => Required(x.PlotId, "Plot ID", 128),
        UpdateGateAccessPolicyOperation x => ValidateGateAccessPolicy(x),
        UpsertGateRuleOperation x => ValidateGateRule(x),
        DeleteGateRuleOperation x => Required(x.PlotId, "Plot ID", 128) ?? Required(x.RuleId, "Rule ID", 80),
        UpdateTownAuctionOperation x => Required(x.PlotId, "Plot ID", 128) ?? (x.StartingBid < 0 || x.BuyoutPrice < 0 ? "Auction prices cannot be negative." :
            x.BuyoutPrice > 0 && x.BuyoutPrice < x.StartingBid ? "Buyout price cannot be lower than the starting bid." : null),
        ConfigureDungeonOperation x => Required(x.DungeonId, "Dungeon ID", 128) ?? Required(x.ConfigJson, "Configuration JSON", 16384),
        SyncWorld3DSceneOperation x => Required(x.SceneId, "Scene ID", 128),
        ReplayAsyncIdcEventOperation x => Required(x.EventId, "Event ID", 256),
        RefreshMultiplayerRosterOperation => null,
        InspectWorldStreamOperation x => Required(x.RegionId, "Region ID", 128),
        InspectDiskShapeOperation x => Required(x.ShapeId, "Shape ID", 128),
        SetAdminModuleEnabledOperation x => Required(x.ModuleId, "Module ID", 80),
        UpdateAdminEditorConfigOperation x => ValidateEditorConfig(x.ModuleId, x.ConfigJson),
        LoadAdminActivityOperation x => x.MaximumRows is < 1 or > 500 ? "Activity row count must be between 1 and 500." : null,
        ConfigureWorldPlotDungeonOperation x => Required(x.PlotId, "Plot ID", 128) ?? Required(x.DungeonType, "Dungeon type", 64) ?? Required(x.Difficulty, "Difficulty", 64) ?? (x.MaxPartySize is < 1 or > 64 ? "Maximum party size must be between 1 and 64." : null),
        RequestDungeonInstanceOperation x => Required(x.PlotId, "Plot ID", 128),
        PublishAsyncWorldEventOperation x => Required(x.EventType, "Event type", 80) ?? Required(x.Payload, "Event payload", 16384),
        AwardTownExperienceOperation x => Required(x.PlotId, "Plot ID", 128) ?? (x.Amount is < 1 or > 5000 ? "Town XP award must be between 1 and 5000." : null),
        DamageTownBuildingOperation x => Required(x.PlotId, "Plot ID", 128) ?? (x.Damage is < 1 or > 1000000 ? "Town damage must be between 1 and 1000000." : null) ?? Required(x.Source, "Damage source", 128),
        SeedTownNpcBuyersOperation => null,
        RunTownNpcAuctionOperation x => Required(x.ListingId, "Auction listing ID", 128),
        SettleTownAuctionOperation x => Required(x.ListingId, "Auction listing ID", 128),
        PlaceTownAuctionBidOperation x => Required(x.ListingId, "Auction listing ID", 128) ?? (x.Amount == 0 ? "Bid amount must be greater than zero." : null),
        ProcessTownAuctionTickOperation => null,
        RefreshAdminEditorOperation x => RiftWorldAdminEditorCatalog.TryGet(x.EditorId, out _) ? null : $"Unknown editor '{x.EditorId}'."
    };

    private static string? ValidateGateAccessPolicy(UpdateGateAccessPolicyOperation x)
    {
        string? plotError = Required(x.PlotId, "Plot ID", 128);
        if (plotError is not null) return plotError;
        if (!new[] { "public", "members", "invite-only", "private" }.Contains(x.AccessMode, StringComparer.OrdinalIgnoreCase))
            return "Gate access mode must be public, members, invite-only or private.";
        if (x.MinimumPlayerLevel is < 1 or > 1000)
            return "Minimum player level must be between 1 and 1000.";
        return null;
    }

    private static string? ValidateGateRule(UpsertGateRuleOperation x)
    {
        string? error = Required(x.PlotId, "Plot ID", 128) ?? Required(x.RuleId, "Rule ID", 80) ??
            Required(x.Subject, "Subject", 64) ?? Required(x.MatchValue, "Match value", 96) ??
            Required(x.Message, "Gate message", 256);
        if (error is not null) return error;
        string effect = (x.Effect ?? string.Empty).Trim();
        // Match the installed OwnerUpsertWorldPlotGateRule reducer contract exactly.
        // The backend accepts allow/deny for item, rarity, prefab, entity and tag.
        // Require/player/key semantics exist in a separate helper, but the public
        // Gate Monitor upsert reducer does not expose those variants.
        if (!new[] { "allow", "deny" }.Contains(effect, StringComparer.OrdinalIgnoreCase))
            return "This Gate Monitor reducer supports allow or deny effects.";
        if (!new[] { "item", "rarity", "prefab", "entity", "tag" }.Contains(x.Subject, StringComparer.OrdinalIgnoreCase))
            return "Gate Monitor subjects must be item, rarity, prefab, entity or tag.";
        if (x.MatchValue.Length > 96)
            return "Gate Monitor match values cannot exceed 96 characters.";
        if (x.Message.Length > 256)
            return "Gate Monitor messages cannot exceed 256 characters.";
        if (x.RuleId.Contains(':'))
            return "Gate Monitor rule IDs cannot contain ':'.";
        return null;
    }

    private static string? ValidateEditorConfig(string moduleId, string json)
    {
        string? idError = Required(moduleId, "Module ID", 80);
        if (idError is not null) return idError;
        if (string.IsNullOrWhiteSpace(json)) return "Editor configuration JSON is required.";
        if (System.Text.Encoding.UTF8.GetByteCount(json) > 8192)
            return "Editor configuration JSON exceeds 8192 bytes.";
        try
        {
            using JsonDocument document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object)
                return "Editor configuration must be a JSON object.";
            JsonElement root = document.RootElement;
            if (root.TryGetProperty("readOnly", out JsonElement readOnly) && readOnly.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                return "readOnly must be true or false.";
            if (root.TryGetProperty("requireConfirmation", out JsonElement confirm) && confirm.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                return "requireConfirmation must be true or false.";
            if (root.TryGetProperty("refreshIntervalMs", out JsonElement refresh) &&
                (!refresh.TryGetInt32(out int interval) || interval is < 200 or > 10000))
                return "refreshIntervalMs must be between 200 and 10000.";
            if (root.TryGetProperty("defaultPlotId", out JsonElement plot) &&
                (plot.ValueKind != JsonValueKind.String || (plot.GetString()?.Length ?? 0) > 128))
                return "defaultPlotId must be a string of at most 128 characters.";
            if (root.TryGetProperty("permissionProfile", out JsonElement permission))
            {
                if (permission.ValueKind != JsonValueKind.String ||
                    !new[] { "standard", "read-only", "admin-only" }.Contains(permission.GetString() ?? string.Empty, StringComparer.OrdinalIgnoreCase))
                    return "permissionProfile must be standard, read-only or admin-only.";
            }
            return null;
        }
        catch (JsonException ex)
        {
            return "Editor configuration JSON is invalid: " + ex.Message;
        }
    }

    private static string? Required(string value, string label, int maximumLength)
    {
        if (string.IsNullOrWhiteSpace(value)) return $"{label} is required.";
        if (value.Length > maximumLength) return $"{label} exceeds {maximumLength} characters.";
        return null;
    }
}
