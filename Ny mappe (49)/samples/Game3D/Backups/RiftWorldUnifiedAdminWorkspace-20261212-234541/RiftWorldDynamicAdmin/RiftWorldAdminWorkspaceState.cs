#nullable enable
using System;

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
        UpsertGateRuleOperation => "gate",
        UpdateTownAuctionOperation => "town-economy",
        ConfigureDungeonOperation => "dungeons",
        SyncWorld3DSceneOperation => "world3d",
        ReplayAsyncIdcEventOperation => "async-idc",
        RefreshMultiplayerRosterOperation => "multiplayer",
        InspectWorldStreamOperation => "worldstream",
        InspectDiskShapeOperation => "diskshape",
        SetAdminModuleEnabledOperation => "modules",
        LoadAdminActivityOperation => "activity",
        RefreshAdminEditorOperation refresh => refresh.EditorId
    };

    public static string? Validate(RiftWorldAdminOperation operation) => operation switch
    {
        InspectPlayerOperation x => Required(x.PlayerIdentity, "Player identity", 256),
        UpdateWorldRulesOperation x => x.Waves is < 0 or > 100 ? "Waves must be between 0 and 100." :
            x.Bosses is < 0 or > 50 ? "Bosses must be between 0 and 50." :
            !float.IsFinite(x.DamageMultiplier) || x.DamageMultiplier is < 0f or > 20f ? "Damage multiplier must be between 0 and 20." : null,
        SetAbilityEnabledOperation x => Required(x.AbilityCode, "Ability code", 80),
        SpawnExtraWaveOperation x => x.Count is < 1 or > 20 ? "Wave count must be between 1 and 20." : null,
        InspectPlotOperation x => Required(x.PlotId, "Plot ID", 128),
        UpdatePlotAccessOperation x => Required(x.PlotId, "Plot ID", 128) ?? Required(x.PlayerIdentity, "Player identity", 256) ?? Required(x.Permission, "Permission", 80),
        UpsertGateRuleOperation x => Required(x.RuleId, "Rule ID", 128) ?? Required(x.Subject, "Subject", 80) ?? Required(x.MatchValue, "Match value", 256) ??
            (!string.Equals(x.Effect, "allow", StringComparison.OrdinalIgnoreCase) && !string.Equals(x.Effect, "deny", StringComparison.OrdinalIgnoreCase) ? "Gate effect must be 'allow' or 'deny'." : null),
        UpdateTownAuctionOperation x => Required(x.PlotId, "Plot ID", 128) ?? (x.StartingBid < 0 || x.BuyoutPrice < 0 ? "Auction prices cannot be negative." :
            x.BuyoutPrice > 0 && x.BuyoutPrice < x.StartingBid ? "Buyout price cannot be lower than the starting bid." : null),
        ConfigureDungeonOperation x => Required(x.DungeonId, "Dungeon ID", 128) ?? Required(x.ConfigJson, "Configuration JSON", 16384),
        SyncWorld3DSceneOperation x => Required(x.SceneId, "Scene ID", 128),
        ReplayAsyncIdcEventOperation x => Required(x.EventId, "Event ID", 256),
        RefreshMultiplayerRosterOperation => null,
        InspectWorldStreamOperation x => Required(x.RegionId, "Region ID", 128),
        InspectDiskShapeOperation x => Required(x.ShapeId, "Shape ID", 128),
        SetAdminModuleEnabledOperation x => Required(x.ModuleId, "Module ID", 80),
        LoadAdminActivityOperation x => x.MaximumRows is < 1 or > 500 ? "Activity row count must be between 1 and 500." : null,
        RefreshAdminEditorOperation x => RiftWorldAdminEditorCatalog.TryGet(x.EditorId, out _) ? null : $"Unknown editor '{x.EditorId}'."
    };

    private static string? Required(string value, string label, int maximumLength)
    {
        if (string.IsNullOrWhiteSpace(value)) return $"{label} is required.";
        if (value.Length > maximumLength) return $"{label} exceeds {maximumLength} characters.";
        return null;
    }
}
