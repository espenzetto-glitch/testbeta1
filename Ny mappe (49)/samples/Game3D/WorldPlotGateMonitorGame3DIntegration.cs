#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using RiftWorld.Net;
using SharpEngine.Graphics3D.Editor;
using SpacetimeDB;
using SpacetimeDB.Types;

namespace Game3D;

// RIFTWORLD_WORLD3D_ASYNC_IDC_GATE_MONITOR_V1
public static class WorldPlotGateMonitorGame3DIntegration
{
    private static string _draftPlotId = string.Empty;
    private static bool _draftEnabled;
    private static string _ruleId = "gate-rule-001";
    private static string _subjectType = "item";
    private static string _matchValue = "Warden's Relic";
    private static string _effect = "deny";
    private static string _message = "This item is not permitted inside this plot.";
    private static bool _ruleEnabled = true;
    // RIFTWORLD_PLOT_GATE_OWNER_UI_STATE_V1
    private static readonly HashSet<string> _gateEnsureRequested = new(StringComparer.Ordinal);
    private static string _status = "Gate Monitor ready.";

    public static string GetSummary(DbConnection connection, string plotId)
    {
        object? monitor = FindRow(connection, "WorldPlotGateMonitor", "PlotId", plotId);
        bool enabled = monitor is not null && GetValue<bool>(monitor, "Enabled");
        int count = ReadRows(connection, "WorldPlotGateRule")
            .Count(row => string.Equals(GetValue<string>(row, "PlotId"), plotId, StringComparison.Ordinal) &&
                          GetValue<bool>(row, "Enabled"));
        return "GATE " + (enabled ? "ON" : "OFF") + " / " + count + " ACTIVE RULES";
    }

    public static void DrawPanel(PanelBuilder ui, WorldPlotParcel plot, DbConnection connection)
    {
        // RIFTWORLD_PLOT_GATE_OWNER_AUTH_UI_V1
        NetClient? currentPlayer = NetClient.Current;
        bool isPlotOwner = currentPlayer is { Ready: true } && plot.Owned &&
            string.Equals(plot.Owner.ToString(), currentPlayer.Identity, StringComparison.OrdinalIgnoreCase);
        bool isAdministrator = RiftWorldAdminSession.CanAdmin;
        string currentIdentity = currentPlayer?.Identity ?? string.Empty;
        // RIFTWORLD_PLOT_GATE_PERMISSION_MANAGER_CHECK_V1
        long managerCheckNow = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 1000L;
        bool isPlotManager = currentPlayer is { Ready: true } &&
            (ReadRows(connection, "WorldPlotGateMember").Any(row =>
                string.Equals(GetValue<string>(row, "PlotId"), plot.PlotId, StringComparison.Ordinal) &&
                string.Equals(GetValue<string>(row, "MemberIdentity"), currentIdentity, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(GetValue<string>(row, "Role"), "manager", StringComparison.OrdinalIgnoreCase)) ||
             ReadRows(connection, "WorldPlotGateInvitation").Any(row =>
                string.Equals(GetValue<string>(row, "PlotId"), plot.PlotId, StringComparison.Ordinal) &&
                string.Equals(GetValue<string>(row, "TargetIdentity"), currentIdentity, StringComparison.OrdinalIgnoreCase) &&
                string.Equals(GetValue<string>(row, "Role"), "manager", StringComparison.OrdinalIgnoreCase) &&
                !GetValue<bool>(row, "Revoked") && GetValue<long>(row, "ExpiresUnixMicroseconds") > managerCheckNow));
        if (!isPlotOwner && !isPlotManager && !isAdministrator)
        {
            ui.Separator();
            ui.Heading("GATE MONITOR  /  " + plot.PlotId);
            ui.Dim("Only this plot's owner, an assigned plot manager or a RiftWorld administrator can manage its Gate Monitor.");
            return;
        }

        // RIFTWORLD_PLOT_GATE_MANAGER_PANEL_ONLY_V1
        if (isPlotManager && !isPlotOwner && !isAdministrator)
        {
            WorldPlotGatePermissionAdmin.DrawPanel(ui, plot, connection);
            return;
        }

        if (_gateEnsureRequested.Add(plot.PlotId))
        {
            RiftWorldCommandResult ensure = RiftWorldCommandBus.Dispatch(new WorldPlotGateEnsureCommand(plot.PlotId));
            if (!ensure.Accepted)
            {
                _gateEnsureRequested.Remove(plot.PlotId);
                _status = "GATE SETUP: " + ensure.Message;
            }
        }
        ui.Separator();
        ui.Heading("GATE MONITOR  /  " + plot.PlotId);
        ui.Dim("Server-side entry checks and plot object restrictions. The plot owner or RiftWorld administrator manages these rules.");

        if (!string.Equals(_draftPlotId, plot.PlotId, StringComparison.Ordinal))
        {
            _draftPlotId = plot.PlotId;
            object? monitor = FindRow(connection, "WorldPlotGateMonitor", "PlotId", plot.PlotId);
            _draftEnabled = monitor is not null && GetValue<bool>(monitor, "Enabled");
        }

        ui.Toggle("Gate Monitor Enabled", ref _draftEnabled);
        if (ui.Button("SAVE GATE MONITOR SETTINGS"))
            Dispatch(new WorldPlotGateConfigureCommand(plot.PlotId, _draftEnabled));

        ui.Separator();
        ui.Heading("ADD / UPDATE GATE RULE");
        ui.Dim("Subject types: item/key (InventoryItem.Name), rarity, player (SpacetimeDB identity), prefab, entity or tag (JSON tags array). require supports item/key, rarity and player.");
        ui.Text("Rule ID", ref _ruleId);
        ui.Text("Subject Type", ref _subjectType);
        ui.Text("Exact Match Value", ref _matchValue);
        ui.Text("Effect (deny / allow / require)", ref _effect);
        ui.Text("Rejection Message", ref _message);
        ui.Toggle("Rule Enabled", ref _ruleEnabled);

        if (ui.Button("SAVE GATE RULE"))
        {
            Dispatch(new WorldPlotGateUpsertRuleCommand(
                plot.PlotId, _ruleId.Trim(), _subjectType.Trim(), _matchValue.Trim(),
                _effect.Trim(), _message.Trim(), _ruleEnabled));
        }

        if (ui.Button("DELETE RULE ID"))
            Dispatch(new WorldPlotGateDeleteRuleCommand(plot.PlotId, _ruleId.Trim()));

        ui.Separator();
        ui.Heading("PLOT GATE RULE LIST");
        var rows = ReadRows(connection, "WorldPlotGateRule")
            .Where(row => string.Equals(GetValue<string>(row, "PlotId"), plot.PlotId, StringComparison.Ordinal))
            .OrderBy(row => GetValue<string>(row, "RuleId"), StringComparer.Ordinal)
            .ToList();

        ui.Label("TOTAL RULES  " + rows.Count);
        foreach (object row in rows.Take(40))
        {
            string id = GetValue<string>(row, "RuleId");
            string enabled = GetValue<bool>(row, "Enabled") ? "ON" : "OFF";
            ui.Label(id + "  |  " +
                GetValue<string>(row, "Effect").ToUpperInvariant() + "  |  " +
                GetValue<string>(row, "SubjectType") + " = " +
                GetValue<string>(row, "MatchValue") + "  |  " + enabled);
            if (ui.Button("EDIT RULE  " + id))
            {
                _ruleId = id;
                _subjectType = GetValue<string>(row, "SubjectType");
                _matchValue = GetValue<string>(row, "MatchValue");
                _effect = GetValue<string>(row, "Effect");
                _message = GetValue<string>(row, "Message");
            }
        }

        if (ui.Button("TEST MY INVENTORY AGAINST THIS GATE"))
            Dispatch(new WorldPlotGateAdmissionCommand(plot.PlotId));

        ui.Dim(_status);
        ui.Dim("A ScenePortal with GatePlotId requests server admission on E; both existing Gate Monitor rules and the new explicit plot policy must approve entry.");
        // RIFTWORLD_PLOT_GATE_PERMISSION_PANEL_V1
        WorldPlotGatePermissionAdmin.DrawPanel(ui, plot, connection);
    }

    private static void Dispatch(RiftWorldCommand command)
    {
        RiftWorldCommandResult result = RiftWorldCommandBus.Dispatch(command);
        _status = result.Accepted ? result.Message : "GATE ERROR: " + result.Message;
    }

    private static object? FindRow(DbConnection connection, string tableName, string keyField, string keyValue)
        => ReadRows(connection, tableName).FirstOrDefault(row =>
            string.Equals(GetValue<string>(row, keyField), keyValue, StringComparison.Ordinal));

    private static List<object> ReadRows(DbConnection connection, string tableName)
    {
        Type dbType = connection.Db.GetType();
        object? table = dbType.GetProperty(tableName, BindingFlags.Instance | BindingFlags.Public)?.GetValue(connection.Db)
            ?? dbType.GetField(tableName, BindingFlags.Instance | BindingFlags.Public)?.GetValue(connection.Db);
        if (table is null)
            return new List<object>();

        MethodInfo? iter = table.GetType().GetMethod("Iter", BindingFlags.Instance | BindingFlags.Public,
            binder: null, types: Type.EmptyTypes, modifiers: null);
        if (iter?.Invoke(table, null) is not IEnumerable rows)
            return new List<object>();

        var result = new List<object>();
        foreach (object? row in rows)
            if (row is not null) result.Add(row);
        return result;
    }

    private static T GetValue<T>(object row, string name)
    {
        Type type = row.GetType();
        object? value = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public)?.GetValue(row)
            ?? type.GetField(name, BindingFlags.Instance | BindingFlags.Public)?.GetValue(row);
        if (value is T typed)
            return typed;
        return value is null ? default! : (T)Convert.ChangeType(value, typeof(T), System.Globalization.CultureInfo.InvariantCulture);
    }
}
