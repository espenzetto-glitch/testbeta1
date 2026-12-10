namespace RiftWorld.WorldPlots;

/// <summary>One gate rule. Effect is "allow" or "deny".</summary>
public sealed record GateRuleData(
    string PlotId, string RuleId, string SubjectType, string MatchValue,
    string Effect, string Message, bool Enabled, long Revision);

/// <summary>The gate monitor of one plot: on or off, plus its rules.</summary>
public sealed record GateMonitorSnapshot(string PlotId, bool Enabled, long Revision, IReadOnlyList<GateRuleData> Rules);

public sealed record DungeonConfigData(string PlotId, bool Enabled, string DungeonType, string Difficulty, uint MaxPartySize);

/// <summary>A request for a dungeon instance and how the server answered it (Status/Error are the server's own text).</summary>
public sealed record DungeonRequestData(string RequestId, string PlotId, string RequestedBy, string Status, string Error);

public static class GateEffect
{
    public const string Allow = "allow";
    public const string Deny = "deny";
    public const string Require = "require";
    public static bool IsValid(string? effect) => effect is Allow or Deny or Require;
}

/// <summary>Everything the plot monitor shows about one plot, read from the local cache.</summary>
public sealed record PlotMonitorView(
    PlotSnapshot Plot,
    GateMonitorSnapshot? Gate,
    DungeonConfigData? Dungeon,
    IReadOnlyList<DungeonRequestData> DungeonRequests);
