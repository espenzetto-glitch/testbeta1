#nullable enable
using System;
using System.Linq;
using System.Text;
using System.Text.Json;
using SpacetimeDB;

// RIFTWORLD_WORLD3D_ASYNC_IDC_GATE_MONITOR_V1
// Additive server-side Gate Monitor. WorldPlotParcel and the existing
// WorldPlot ownership/collaborator/admin authorities remain the source of truth.
public static partial class Module
{
    [SpacetimeDB.Table(Accessor = "WorldPlotGateMonitor", Public = true)]
    public partial struct WorldPlotGateMonitor
    {
        [SpacetimeDB.PrimaryKey] public string PlotId;
        public bool Enabled;
        public ulong Revision;
        public Timestamp UpdatedAt;
    }

    [SpacetimeDB.Table(Accessor = "WorldPlotGateRule", Public = true)]
    public partial struct WorldPlotGateRule
    {
        [SpacetimeDB.PrimaryKey] public string RuleKey;
        public string PlotId;
        public string RuleId;
        public string SubjectType;
        public string MatchValue;
        public string Effect;
        public string Message;
        public bool Enabled;
        public ulong Revision;
        public Timestamp UpdatedAt;
    }

    private static void RequireWorldPlotGateManager(ReducerContext ctx, WorldPlotParcel plot)
    {
        if (!IsWorldPlotAdmin(ctx) && (!plot.Owned || plot.Owner != ctx.Sender))
            throw new Exception("Only the plot owner or a WorldPlot administrator can manage this Gate Monitor.");
    }

    private static WorldPlotGateMonitor? FindWorldPlotGateMonitor(ReducerContext ctx, string plotId)
        => ctx.Db.WorldPlotGateMonitor.PlotId.Find(plotId);

    private static void ReplaceWorldPlotGateMonitor(ReducerContext ctx, WorldPlotGateMonitor row)
    {
        if (ctx.Db.WorldPlotGateMonitor.PlotId.Find(row.PlotId) is null)
            ctx.Db.WorldPlotGateMonitor.Insert(row);
        else
            ctx.Db.WorldPlotGateMonitor.PlotId.Update(row);
    }

    private static void ReplaceWorldPlotGateRule(ReducerContext ctx, WorldPlotGateRule row)
    {
        if (ctx.Db.WorldPlotGateRule.RuleKey.Find(row.RuleKey) is null)
            ctx.Db.WorldPlotGateRule.Insert(row);
        else
            ctx.Db.WorldPlotGateRule.RuleKey.Update(row);
    }

    private static bool IsWorldPlotGateSubjectType(string value)
        => value is "item" or "rarity" or "prefab" or "entity" or "tag";

    private static bool IsWorldPlotGateDenied(
        ReducerContext ctx,
        string plotId,
        string subjectType,
        string matchValue,
        out string rejectionMessage)
    {
        rejectionMessage = string.Empty;

        var matches = ctx.Db.WorldPlotGateRule.Iter()
            .Where(r => r.PlotId == plotId &&
                        r.Enabled &&
                        string.Equals(r.SubjectType, subjectType, StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(r.MatchValue, matchValue, StringComparison.OrdinalIgnoreCase))
            .ToList();

        // An explicit allow for the same subject/value is an exception to a deny.
        if (matches.Any(r => string.Equals(r.Effect, "allow", StringComparison.OrdinalIgnoreCase)))
            return false;

        var denied = matches.FirstOrDefault(r =>
            string.Equals(r.Effect, "deny", StringComparison.OrdinalIgnoreCase));
        if (string.IsNullOrWhiteSpace(denied.RuleKey))
            return false;

        rejectionMessage = string.IsNullOrWhiteSpace(denied.Message)
            ? "The Gate Monitor does not allow " + subjectType + " '" + matchValue + "'."
            : denied.Message;
        return true;
    }

    private static void RequireWorldPlotGatePrefabAllowed(
        ReducerContext ctx,
        string plotId,
        string prefabId,
        string jsonData)
    {
        var monitor = FindWorldPlotGateMonitor(ctx, plotId);
        if (monitor is null || !monitor.Value.Enabled)
            return;

        if (IsWorldPlotGateDenied(ctx, plotId, "item", prefabId, out string message) ||
            IsWorldPlotGateDenied(ctx, plotId, "prefab", prefabId, out message) ||
            IsWorldPlotGateDenied(ctx, plotId, "entity", prefabId, out message))
            throw new Exception(message);

        // Optional tags are read from a JSON string array named "tags".
        // Invalid/unknown JSON does not bypass exact prefab/entity rules.
        if (string.IsNullOrWhiteSpace(jsonData))
            return;

        try
        {
            using JsonDocument document = JsonDocument.Parse(jsonData);
            if (document.RootElement.ValueKind != JsonValueKind.Object ||
                !document.RootElement.TryGetProperty("tags", out JsonElement tags) ||
                tags.ValueKind != JsonValueKind.Array)
                return;

            foreach (JsonElement tag in tags.EnumerateArray())
            {
                if (tag.ValueKind != JsonValueKind.String)
                    continue;

                string value = tag.GetString() ?? string.Empty;
                if (value.Length > 0 && IsWorldPlotGateDenied(ctx, plotId, "tag", value, out message))
                    throw new Exception(message);
            }
        }
        catch (JsonException)
        {
            // Existing plot-object JSON is allowed to be application-specific.
            // A malformed optional tags field is ignored; exact prefab rules still apply.
        }
    }

    private static string BuildWorldPlotGateSnapshotJson(
        ReducerContext ctx,
        string plotId,
        WorldPlotGateMonitor monitor)
    {
        var rules = ctx.Db.WorldPlotGateRule.Iter()
            .Where(r => r.PlotId == plotId)
            .OrderBy(r => r.RuleId, StringComparer.Ordinal)
            .ToList();

        var json = new StringBuilder();
        json.Append("{\"plotId\":").Append(QuoteWorldPlotGateJson(plotId))
            .Append(",\"enabled\":").Append(monitor.Enabled ? "true" : "false")
            .Append(",\"revision\":").Append(monitor.Revision.ToString(System.Globalization.CultureInfo.InvariantCulture))
            .Append(",\"rules\":[");
        bool first = true;
        foreach (var rule in rules)
        {
            if (!first) json.Append(',');
            first = false;
            json.Append("{\"ruleId\":").Append(QuoteWorldPlotGateJson(rule.RuleId))
                .Append(",\"subjectType\":").Append(QuoteWorldPlotGateJson(rule.SubjectType))
                .Append(",\"matchValue\":").Append(QuoteWorldPlotGateJson(rule.MatchValue))
                .Append(",\"effect\":").Append(QuoteWorldPlotGateJson(rule.Effect))
                .Append(",\"message\":").Append(QuoteWorldPlotGateJson(rule.Message))
                .Append(",\"enabled\":").Append(rule.Enabled ? "true" : "false")
                .Append(",\"revision\":").Append(rule.Revision.ToString(System.Globalization.CultureInfo.InvariantCulture))
                .Append('}');
        }
        json.Append("]}");
        return json.ToString();
    }

    private static string QuoteWorldPlotGateJson(string value)
    {
        var builder = new StringBuilder();
        builder.Append('"');
        foreach (char ch in value ?? string.Empty)
        {
            switch (ch)
            {
                case '"': builder.Append("\\\""); break;
                case '\\': builder.Append("\\\\"); break;
                case '\b': builder.Append("\\b"); break;
                case '\f': builder.Append("\\f"); break;
                case '\n': builder.Append("\\n"); break;
                case '\r': builder.Append("\\r"); break;
                case '\t': builder.Append("\\t"); break;
                default:
                    if (ch < 0x20)
                        builder.Append("\\u").Append(((int)ch).ToString("x4", System.Globalization.CultureInfo.InvariantCulture));
                    else
                        builder.Append(ch);
                    break;
            }
        }
        builder.Append('"');
        return builder.ToString();
    }

    private static void EmitWorldPlotGateSnapshot(
        ReducerContext ctx,
        string plotId,
        WorldPlotGateMonitor monitor)
    {
        string payload = BuildWorldPlotGateSnapshotJson(ctx, plotId, monitor);
        // Gate Monitor remains authoritative in the main RiftWorld DB. This is
        // an asynchronous mirror for the World3D database/editor side.
        TryEnqueueWorld3DDocument(
            ctx, string.Empty, "plot.gate.snapshot", plotId, plotId,
            monitor.Revision, 0, 1, payload);
    }

    [SpacetimeDB.Reducer]
    public static void ConfigureWorldPlotGateMonitor(ReducerContext ctx, string plotId, bool enabled)
    {
        plotId = plotId?.Trim() ?? string.Empty;
        var plot = ctx.Db.WorldPlotParcel.PlotId.Find(plotId)
            ?? throw new Exception("WorldPlot was not found.");
        RequireWorldPlotGateManager(ctx, plot);

        var previous = FindWorldPlotGateMonitor(ctx, plotId);
        ulong nextRevision = previous is { } old
            ? checked(old.Revision + 1UL)
            : 1UL;

        ReplaceWorldPlotGateMonitor(ctx, new WorldPlotGateMonitor
        {
            PlotId = plotId,
            Enabled = enabled,
            Revision = nextRevision,
            UpdatedAt = ctx.Timestamp
        });

        plot.Revision++;
        ReplaceWorldPlot(ctx, plot);
        WriteWorldPlotAudit(ctx, plotId, "gate_monitor_configured", "enabled=" + enabled, plot.Revision);
        EmitWorldPlotGateSnapshot(ctx, plotId, FindWorldPlotGateMonitor(ctx, plotId)!.Value);
    }

    [SpacetimeDB.Reducer]
    public static void UpsertWorldPlotGateRule(
        ReducerContext ctx,
        string plotId,
        string ruleId,
        string subjectType,
        string matchValue,
        string effect,
        string message,
        bool enabled)
    {
        plotId = plotId?.Trim() ?? string.Empty;
        ruleId = ruleId?.Trim() ?? string.Empty;
        subjectType = (subjectType ?? string.Empty).Trim().ToLowerInvariant();
        matchValue = (matchValue ?? string.Empty).Trim();
        effect = (effect ?? string.Empty).Trim().ToLowerInvariant();
        message = (message ?? string.Empty).Trim();

        var plot = ctx.Db.WorldPlotParcel.PlotId.Find(plotId)
            ?? throw new Exception("WorldPlot was not found.");
        RequireWorldPlotGateManager(ctx, plot);

        if (ruleId.Length == 0 || ruleId.Length > 80 || ruleId.Contains(':'))
            throw new Exception("Rule ID must contain 1-80 characters and cannot contain ':'.");
        if (!IsWorldPlotGateSubjectType(subjectType))
            throw new Exception("Subject type must be item, rarity, prefab, entity or tag.");
        if (matchValue.Length == 0 || matchValue.Length > 96)
            throw new Exception("Match value must contain 1-96 characters.");
        if (effect != "deny" && effect != "allow")
            throw new Exception("Rule effect must be 'deny' or 'allow'.");
        if (message.Length > 256)
            throw new Exception("Rejection message cannot exceed 256 characters.");

        string ruleKey = plotId + ":" + ruleId;
        var previous = ctx.Db.WorldPlotGateRule.RuleKey.Find(ruleKey);
        ulong ruleRevision = previous is { } oldRule
            ? checked(oldRule.Revision + 1UL)
            : 1UL;

        ReplaceWorldPlotGateRule(ctx, new WorldPlotGateRule
        {
            RuleKey = ruleKey,
            PlotId = plotId,
            RuleId = ruleId,
            SubjectType = subjectType,
            MatchValue = matchValue,
            Effect = effect,
            Message = message,
            Enabled = enabled,
            Revision = ruleRevision,
            UpdatedAt = ctx.Timestamp
        });

        var monitor = FindWorldPlotGateMonitor(ctx, plotId);
        WorldPlotGateMonitor current = monitor is { } found
            ? found
            : new WorldPlotGateMonitor
            {
                PlotId = plotId,
                Enabled = false,
                Revision = 0,
                UpdatedAt = ctx.Timestamp
            };
        current.Revision = checked(current.Revision + 1UL);
        current.UpdatedAt = ctx.Timestamp;
        ReplaceWorldPlotGateMonitor(ctx, current);

        plot.Revision++;
        ReplaceWorldPlot(ctx, plot);
        WriteWorldPlotAudit(ctx, plotId, "gate_rule_upserted", ruleId + ":" + subjectType + ":" + matchValue + ":" + effect, plot.Revision);
        EmitWorldPlotGateSnapshot(ctx, plotId, current);
    }

    [SpacetimeDB.Reducer]
    public static void DeleteWorldPlotGateRule(ReducerContext ctx, string plotId, string ruleId)
    {
        plotId = plotId?.Trim() ?? string.Empty;
        ruleId = ruleId?.Trim() ?? string.Empty;

        var plot = ctx.Db.WorldPlotParcel.PlotId.Find(plotId)
            ?? throw new Exception("WorldPlot was not found.");
        RequireWorldPlotGateManager(ctx, plot);

        string ruleKey = plotId + ":" + ruleId;
        var previous = ctx.Db.WorldPlotGateRule.RuleKey.Find(ruleKey)
            ?? throw new Exception("Gate rule was not found.");
        ctx.Db.WorldPlotGateRule.Delete(previous);

        var monitor = FindWorldPlotGateMonitor(ctx, plotId);
        WorldPlotGateMonitor current = monitor is { } found
            ? found
            : new WorldPlotGateMonitor { PlotId = plotId, Enabled = false, Revision = 0, UpdatedAt = ctx.Timestamp };
        current.Revision = checked(current.Revision + 1UL);
        current.UpdatedAt = ctx.Timestamp;
        ReplaceWorldPlotGateMonitor(ctx, current);

        plot.Revision++;
        ReplaceWorldPlot(ctx, plot);
        WriteWorldPlotAudit(ctx, plotId, "gate_rule_deleted", ruleId, plot.Revision);
        EmitWorldPlotGateSnapshot(ctx, plotId, current);
    }

    // Gate-entry validation is server-side: the server checks the sender's actual
    // InventoryItem rows, not an item list supplied by the client. The scene's
    // gate trigger should call this reducer when a player attempts to enter.
    [SpacetimeDB.Reducer]
    public static void RequestWorldPlotGateEntry(ReducerContext ctx, string plotId)
    {
        plotId = plotId?.Trim() ?? string.Empty;
        var plot = ctx.Db.WorldPlotParcel.PlotId.Find(plotId)
            ?? throw new Exception("WorldPlot was not found.");
        if (ctx.Db.PlayerCharacter.Identity.Find(ctx.Sender) is not PlayerCharacter)
            throw new Exception("Enter the world before requesting plot entry.");

        var monitor = FindWorldPlotGateMonitor(ctx, plotId);
        if (monitor is null || !monitor.Value.Enabled)
        {
            WriteWorldPlotAudit(ctx, plotId, "gate_entry_allowed", "Gate Monitor disabled", plot.Revision);
            return;
        }

        foreach (var item in ctx.Db.InventoryItem.Iter().Where(i => i.Owner == ctx.Sender))
        {
            if (IsWorldPlotGateDenied(ctx, plotId, "item", item.Name, out string message))
                throw new Exception(message + " Entry denied because your inventory contains '" + item.Name + "'.");
            if (IsWorldPlotGateDenied(ctx, plotId, "rarity", item.Rarity, out message))
                throw new Exception(message + " Entry denied because your inventory contains rarity '" + item.Rarity + "'.");
        }

        WriteWorldPlotAudit(ctx, plotId, "gate_entry_allowed", ctx.Sender.ToString(), plot.Revision);
    }
}
