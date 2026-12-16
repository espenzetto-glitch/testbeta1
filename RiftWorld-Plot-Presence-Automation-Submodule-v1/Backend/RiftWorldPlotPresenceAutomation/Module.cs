#nullable enable
using System;
using System.Globalization;
using System.Linq;
using SpacetimeDB;

namespace RiftWorld.PlotPresenceAutomation;

// RIFTWORLD_PLOT_PRESENCE_AUTOMATION_SUBMODULE_V1

/// <summary>
/// Assembly marker used by the root RiftWorld module's SpacetimeDB.Namespace attribute.
/// </summary>
public sealed class Marker { }

/// <summary>One active player-in-plot session, including the owner when physically present.</summary>
[Table(Accessor = "PresenceSession", Name = "presence_sessions")]
public partial struct PresenceSession
{
    [PrimaryKey] public string SessionId;
    public string PlotId;
    public string PlayerIdentity;
    public string DisplayName;
    public string Role;
    public string SceneId;
    public float X;
    public float Y;
    public float Z;
    public long EnteredUnixMicroseconds;
    public long LastSeenUnixMicroseconds;
}

/// <summary>Durable, bounded-history record of owner/visitor enter and leave events.</summary>
[Table(Accessor = "PresenceEvent", Name = "presence_events", Public = true)]
public partial struct PresenceEvent
{
    [PrimaryKey] public string EventId;
    public string PlotId;
    public string PlayerIdentity;
    public string DisplayName;
    public string Role;
    public string EventType;
    public string SceneId;
    public float X;
    public float Y;
    public float Z;
    public long OccurredUnixMicroseconds;
}

/// <summary>Per-plot automation rules. Only the main-module owner-checked wrappers write these rows.</summary>
[Table(Accessor = "AutomationRule", Name = "automation_rules", Public = true)]
public partial struct AutomationRule
{
    [PrimaryKey] public string RuleKey;
    public string RuleId;
    public string PlotId;
    public string EventType;
    public string ActionType;
    public string ConfigJson;
    public bool Enabled;
    public string CreatedBy;
    public string UpdatedBy;
    public long CreatedUnixMicroseconds;
    public long UpdatedUnixMicroseconds;
}

/// <summary>
/// A durable action intent emitted when a matching presence event occurs.
/// A separate game/AI/door consumer can process these later; this library does not
/// pretend that an NPC or gate action has executed merely because an intent exists.
/// </summary>
[Table(Accessor = "AutomationIntent", Name = "automation_intents", Public = true)]
public partial struct AutomationIntent
{
    [PrimaryKey] public string IntentId;
    public string EventId;
    public string PlotId;
    public string RuleId;
    public string PlayerIdentity;
    public string DisplayName;
    public string Role;
    public string EventType;
    public string ActionType;
    public string ConfigJson;
    public string Status;
    public long CreatedUnixMicroseconds;
}

/// <summary>
/// Plain helpers used from the main module's reducers. These are intentionally not
/// standalone client reducers: the root module validates plot ownership/manager rights
/// before changing rules, and calls the presence helpers from its server-authoritative
/// heartbeat reducer. All writes share the root reducer transaction.
/// </summary>
public static partial class Functions
{
    private const int MaxRuleIdLength = 96;
    private const int MaxPlotIdLength = 128;
    private const int MaxConfigJsonLength = 4096;
    private const int MaxEventHistoryRows = 2000;

    public static void TouchPresence(
        ReducerContext ctx,
        string plotId,
        string playerIdentity,
        string displayName,
        string role,
        string sceneId,
        float x,
        float y,
        float z,
        long nowUnixMicroseconds)
    {
        string sessionId = MakeSessionId(plotId, playerIdentity);
        var old = ctx.Db.PresenceSession.Iter()
            .FirstOrDefault(row => string.Equals(row.SessionId, sessionId, StringComparison.Ordinal));
        bool isNew = string.IsNullOrWhiteSpace(old.SessionId);
        long enteredAt = isNew ? nowUnixMicroseconds : old.EnteredUnixMicroseconds;

        if (!isNew)
            ctx.Db.PresenceSession.Delete(old);

        ctx.Db.PresenceSession.Insert(new PresenceSession
        {
            SessionId = sessionId,
            PlotId = plotId,
            PlayerIdentity = playerIdentity,
            DisplayName = CleanDisplayName(displayName),
            Role = NormalizeRole(role),
            SceneId = sceneId,
            X = x,
            Y = y,
            Z = z,
            EnteredUnixMicroseconds = enteredAt,
            LastSeenUnixMicroseconds = nowUnixMicroseconds
        });

        if (isNew)
        {
            string eventType = NormalizeRole(role) == "owner" ? "owner_entered" : "visitor_entered";
            RecordEvent(ctx, plotId, playerIdentity, displayName, role, eventType,
                sceneId, x, y, z, nowUnixMicroseconds);
        }
    }

    public static void LeavePresence(
        ReducerContext ctx,
        string plotId,
        string playerIdentity,
        string displayName,
        string role,
        string sceneId,
        float x,
        float y,
        float z,
        long nowUnixMicroseconds)
    {
        string sessionId = MakeSessionId(plotId, playerIdentity);
        var old = ctx.Db.PresenceSession.Iter()
            .FirstOrDefault(row => string.Equals(row.SessionId, sessionId, StringComparison.Ordinal));
        if (!string.IsNullOrWhiteSpace(old.SessionId))
        {
            // Prefer the session's last-known values for a stable exit record.
            displayName = string.IsNullOrWhiteSpace(old.DisplayName) ? displayName : old.DisplayName;
            role = string.IsNullOrWhiteSpace(old.Role) ? role : old.Role;
            sceneId = string.IsNullOrWhiteSpace(old.SceneId) ? sceneId : old.SceneId;
            x = old.X;
            y = old.Y;
            z = old.Z;
            ctx.Db.PresenceSession.Delete(old);
        }

        string eventType = NormalizeRole(role) == "owner" ? "owner_left" : "visitor_left";
        RecordEvent(ctx, plotId, playerIdentity, displayName, role, eventType,
            sceneId, x, y, z, nowUnixMicroseconds);
    }

    /// <summary>Expires sessions after the same lease used by the root occupant table.</summary>
    public static void PruneStale(ReducerContext ctx, long nowUnixMicroseconds, long leaseMicroseconds)
    {
        var expired = ctx.Db.PresenceSession.Iter()
            .Where(row => row.LastSeenUnixMicroseconds <= 0 ||
                          nowUnixMicroseconds - row.LastSeenUnixMicroseconds > leaseMicroseconds)
            .ToList();

        foreach (var row in expired)
        {
            LeavePresence(ctx, row.PlotId, row.PlayerIdentity, row.DisplayName, row.Role,
                row.SceneId, row.X, row.Y, row.Z, nowUnixMicroseconds);
        }
    }

    public static void UpsertRule(
        ReducerContext ctx,
        string plotId,
        string ruleId,
        string eventType,
        string actionType,
        string configJson,
        bool enabled,
        string updatedBy,
        long nowUnixMicroseconds)
    {
        ValidateRule(plotId, ruleId, eventType, actionType, configJson);
        string ruleKey = MakeRuleKey(plotId, ruleId);
        var old = ctx.Db.AutomationRule.Iter()
            .FirstOrDefault(row => string.Equals(row.RuleKey, ruleKey, StringComparison.Ordinal));
        long createdAt = string.IsNullOrWhiteSpace(old.RuleKey)
            ? nowUnixMicroseconds
            : old.CreatedUnixMicroseconds;
        string createdBy = string.IsNullOrWhiteSpace(old.RuleKey)
            ? updatedBy
            : old.CreatedBy;

        if (!string.IsNullOrWhiteSpace(old.RuleKey))
            ctx.Db.AutomationRule.Delete(old);

        ctx.Db.AutomationRule.Insert(new AutomationRule
        {
            RuleKey = ruleKey,
            RuleId = ruleId.Trim(),
            PlotId = plotId.Trim(),
            EventType = eventType.Trim().ToLowerInvariant(),
            ActionType = actionType.Trim().ToLowerInvariant(),
            ConfigJson = string.IsNullOrWhiteSpace(configJson) ? "{}" : configJson.Trim(),
            Enabled = enabled,
            CreatedBy = createdBy,
            UpdatedBy = updatedBy,
            CreatedUnixMicroseconds = createdAt,
            UpdatedUnixMicroseconds = nowUnixMicroseconds
        });
    }

    public static void DeleteRule(ReducerContext ctx, string plotId, string ruleId)
    {
        if (string.IsNullOrWhiteSpace(plotId) || string.IsNullOrWhiteSpace(ruleId))
            throw new Exception("Plot ID and rule ID are required.");

        string ruleKey = MakeRuleKey(plotId, ruleId);
        var old = ctx.Db.AutomationRule.Iter()
            .FirstOrDefault(row => string.Equals(row.RuleKey, ruleKey, StringComparison.Ordinal));
        if (!string.IsNullOrWhiteSpace(old.RuleKey))
            ctx.Db.AutomationRule.Delete(old);
    }

    private static void RecordEvent(
        ReducerContext ctx,
        string plotId,
        string playerIdentity,
        string displayName,
        string role,
        string eventType,
        string sceneId,
        float x,
        float y,
        float z,
        long nowUnixMicroseconds)
    {
        string normalizedRole = NormalizeRole(role);
        string eventId = plotId + "|" + playerIdentity + "|" + eventType + "|" +
                         nowUnixMicroseconds.ToString(CultureInfo.InvariantCulture);
        var duplicate = ctx.Db.PresenceEvent.Iter()
            .FirstOrDefault(row => string.Equals(row.EventId, eventId, StringComparison.Ordinal));
        if (!string.IsNullOrWhiteSpace(duplicate.EventId))
            return;

        string cleanedName = CleanDisplayName(displayName);
        ctx.Db.PresenceEvent.Insert(new PresenceEvent
        {
            EventId = eventId,
            PlotId = plotId,
            PlayerIdentity = playerIdentity,
            DisplayName = cleanedName,
            Role = normalizedRole,
            EventType = eventType,
            SceneId = sceneId,
            X = x,
            Y = y,
            Z = z,
            OccurredUnixMicroseconds = nowUnixMicroseconds
        });

        var rules = ctx.Db.AutomationRule.Iter()
            .Where(rule => rule.PlotId == plotId && rule.Enabled &&
                (rule.EventType == eventType || rule.EventType == "all_presence"))
            .ToList();

        foreach (var rule in rules)
        {
            string intentId = eventId + "|" + rule.RuleKey;
            ctx.Db.AutomationIntent.Insert(new AutomationIntent
            {
                IntentId = intentId,
                EventId = eventId,
                PlotId = plotId,
                RuleId = rule.RuleId,
                PlayerIdentity = playerIdentity,
                DisplayName = cleanedName,
                Role = normalizedRole,
                EventType = eventType,
                ActionType = rule.ActionType,
                ConfigJson = string.IsNullOrWhiteSpace(rule.ConfigJson) ? "{}" : rule.ConfigJson,
                Status = "pending",
                CreatedUnixMicroseconds = nowUnixMicroseconds
            });
        }

        // Bound the event history. Pending action intents are deliberately retained
        // until a future consumer acknowledges them.
        var allEvents = ctx.Db.PresenceEvent.Iter()
            .OrderBy(row => row.OccurredUnixMicroseconds)
            .ToList();
        int excessCount = allEvents.Count - MaxEventHistoryRows;
        if (excessCount > 0)
        {
            foreach (var row in allEvents.Take(excessCount))
                ctx.Db.PresenceEvent.Delete(row);
        }
    }

    private static void ValidateRule(string plotId, string ruleId, string eventType, string actionType, string configJson)
    {
        if (string.IsNullOrWhiteSpace(plotId) || plotId.Trim().Length > MaxPlotIdLength)
            throw new Exception("A valid plot ID is required.");
        if (string.IsNullOrWhiteSpace(ruleId) || ruleId.Trim().Length > MaxRuleIdLength)
            throw new Exception("A valid rule ID is required.");

        string normalizedEvent = (eventType ?? string.Empty).Trim().ToLowerInvariant();
        if (normalizedEvent != "owner_entered" && normalizedEvent != "owner_left" &&
            normalizedEvent != "visitor_entered" && normalizedEvent != "visitor_left" &&
            normalizedEvent != "all_presence")
            throw new Exception("Unsupported presence event type.");

        string normalizedAction = (actionType ?? string.Empty).Trim().ToLowerInvariant();
        if (normalizedAction != "log_event" && normalizedAction != "owner_notice" &&
            normalizedAction != "npc_reaction" && normalizedAction != "gate_profile")
            throw new Exception("Unsupported automation action type.");

        if ((configJson ?? string.Empty).Length > MaxConfigJsonLength)
            throw new Exception("Automation config JSON is too long.");
    }

    private static string MakeSessionId(string plotId, string playerIdentity) =>
        (plotId ?? string.Empty).Trim() + "|" + (playerIdentity ?? string.Empty).Trim().ToLowerInvariant();

    private static string MakeRuleKey(string plotId, string ruleId) =>
        (plotId ?? string.Empty).Trim() + "|" + (ruleId ?? string.Empty).Trim();

    private static string NormalizeRole(string role) =>
        string.Equals(role, "owner", StringComparison.OrdinalIgnoreCase) ? "owner" : "visitor";

    private static string CleanDisplayName(string displayName)
    {
        string value = (displayName ?? string.Empty).Trim();
        if (value.Length == 0) value = "Player";
        return value.Length > 80 ? value.Substring(0, 80) : value;
    }
}
