#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using RiftWorld.Net;
using SharpEngine.Graphics3D;
using SpacetimeDB;
using SpacetimeDB.Types;

namespace Game3D;

/// <summary>
/// Additive ScenePortal admission bridge. It requires BOTH the existing
/// Gate Monitor reducer (inventory/object rules) and the new explicit plot
/// policy result row to approve entry. It uses NetClient's existing socket.
/// </summary>
public sealed class RiftWorldPlotPermissionGateAdmissionBridge : IDisposable
{
    private sealed class PendingAdmission
    {
        public required string PlotId { get; init; }
        public required string RequestId { get; init; }
        public required long StartedAtMilliseconds { get; init; }
        public bool LegacyDone { get; set; }
        public bool LegacyApproved { get; set; }
        public bool PolicyDone { get; set; }
        public bool PolicyApproved { get; set; }
        public string LegacyMessage { get; set; } = string.Empty;
        public string PolicyMessage { get; set; } = string.Empty;
        // RIFTWORLD_MAINCLOUD_GATE_PENDING_FIELD_V1
        public bool CloudAccessRequested { get; set; }
    }

    private readonly NetClient _client;
    private readonly Action<string> _log;
    private readonly Dictionary<string, PendingAdmission> _pendingByPlot = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PendingAdmission> _pendingByRequest = new(StringComparer.Ordinal);
    private bool _disposed;
    // RIFTWORLD_PLOT_PRESENCE_HEARTBEAT_STATE_V1
    private long _lastPresenceHeartbeatAt;

    public RiftWorldPlotPermissionGateAdmissionBridge(NetClient client, Action<string>? logger = null)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _log = logger ?? Console.WriteLine;
        ScenePortal.ServerAdmissionRequested += OnAdmissionRequested;
    }

    private void OnAdmissionRequested(ScenePortal portal)
    {
        if (_disposed || portal is null) return;
        string plotId = (portal.GatePlotId ?? string.Empty).Trim();
        if (plotId.Length == 0)
        {
            ScenePortal.CompleteServerAdmission(plotId, false, "This portal has no GatePlotId. Entry is blocked.");
            return;
        }
        if (!_client.Ready || _client.Conn is null)
        {
            ScenePortal.CompleteServerAdmission(plotId, false, "RiftWorld is not connected. Entry is blocked until the server is ready.");
            return;
        }
        if (_pendingByPlot.ContainsKey(plotId))
        {
            // ScenePortal correlates completion by plot ID, not request ID. Do not
            // complete a second event here: that could accidentally deny the first
            // in-flight transition. The first request remains authoritative.
            _log("[PLOT PERMISSIONS] Ignored duplicate in-flight admission for " + plotId + ".");
            return;
        }

        string requestId = Guid.NewGuid().ToString("N");
        var pending = new PendingAdmission
        {
            PlotId = plotId,
            RequestId = requestId,
            StartedAtMilliseconds = Environment.TickCount64
        };
        _pendingByPlot.Add(plotId, pending);
        _pendingByRequest.Add(requestId, pending);

        // Keep the pre-existing gate monitor in the path. Its transaction result
        // represents the legacy item/key/rarity/object rule decision.
        RiftWorldCommandResult legacy = RiftWorldCommandBus.Dispatch(new WorldPlotGateAdmissionCommand(plotId));
        if (!legacy.Accepted)
        {
            pending.LegacyDone = true;
            pending.LegacyApproved = false;
            pending.LegacyMessage = legacy.Message;
        }

        // New V2 reducer always writes an explicit Approved/Message row, even for
        // a denied policy decision. A committed reducer is never used as approval.
        RiftWorldCommandResult policy = RiftWorldCommandBus.Dispatch(new WorldPlotGatePolicyAdmissionCommand(plotId, requestId));
        if (!policy.Accepted)
        {
            pending.PolicyDone = true;
            pending.PolicyApproved = false;
            pending.PolicyMessage = policy.Message;
        }

        _log("[PLOT PERMISSIONS] Admission started for " + plotId + " (request " + requestId + ").");
        CompleteIfReady(pending);
    }

    /// <summary>Called from the existing shared connection hub after NetClient.Tick.</summary>
    public void Tick()
    {
        if (_disposed) return;

        // RIFTWORLD_PLOT_PRESENCE_HEARTBEAT_TICK_V1
        if (_client.Ready && _client.Conn is not null &&
            Environment.TickCount64 - _lastPresenceHeartbeatAt >= 2500)
        {
            _lastPresenceHeartbeatAt = Environment.TickCount64;
            RiftWorldCommandResult heartbeat = RiftWorldCommandBus.Dispatch(new WorldPlotGatePresenceHeartbeatCommand());
            if (!heartbeat.Accepted)
                _log("[PLOT PRESENCE] Heartbeat could not be queued: " + heartbeat.Message);
        }

        while (_client.TryDequeueWorldPlotGateEntryResult(out WorldPlotGateEntryResult legacy))
        {
            if (!_pendingByPlot.TryGetValue(legacy.PlotId, out PendingAdmission? pending) || pending.LegacyDone)
            {
                _log("[PLOT PERMISSIONS] Ignored an uncorrelated legacy gate result for " + legacy.PlotId + ".");
                continue;
            }
            pending.LegacyDone = true;
            pending.LegacyApproved = string.Equals(legacy.Outcome, "committed", StringComparison.OrdinalIgnoreCase);
            pending.LegacyMessage = string.IsNullOrWhiteSpace(legacy.Message)
                ? (pending.LegacyApproved ? "Existing Gate Monitor rules approved." : "Existing Gate Monitor rules denied or did not confirm entry.")
                : legacy.Message;
            CompleteIfReady(pending);
        }

        foreach (PendingAdmission pending in _pendingByRequest.Values.ToArray())
        {
            if (!pending.PolicyDone)
                TryReadPolicyResult(pending);

            if (pending.PolicyDone && !pending.PolicyApproved)
            {
                Complete(pending, false, pending.PolicyMessage);
                continue;
            }

            if (Environment.TickCount64 - pending.StartedAtMilliseconds > (pending.CloudAccessRequested ? 60000 : 12000)) // RIFTWORLD_MAINCLOUD_GATE_CLOUD_TIMEOUT_V1
            {
                Complete(pending, false, "The server did not return both gate decisions before the admission timeout.");
                continue;
            }

            CompleteIfReady(pending);
        }
    }

    private void TryReadPolicyResult(PendingAdmission pending)
    {
        DbConnection? connection = _client.Conn;
        if (connection is null) return;
        object? row = ReadRows(connection, "WorldPlotGateAdmissionResult")
            .FirstOrDefault(item => string.Equals(ReadString(item, "RequestId"), pending.RequestId, StringComparison.Ordinal));
        if (row is null) return;
        pending.PolicyDone = true;
        pending.PolicyApproved = ReadBool(row, "Approved");
        pending.PolicyMessage = ReadString(row, "Message", pending.PolicyApproved
            ? "The plot permission policy approved entry."
            : "The plot permission policy denied entry.");
    }

    private void CompleteIfReady(PendingAdmission pending)
    {
        if (!pending.LegacyDone || !pending.PolicyDone) return;
        bool approved = pending.LegacyApproved && pending.PolicyApproved;
        string message = !pending.PolicyApproved
            ? pending.PolicyMessage
            : !pending.LegacyApproved
                ? pending.LegacyMessage
                : "Both the plot permission policy and existing Gate Monitor rules approved entry.";

        // RIFTWORLD_MAINCLOUD_GATE_ACCESS_WAIT_V1
        if (approved && RiftWorldMainCloudSceneClient.HasCloudScene(pending.PlotId))
        {
            if (!_client.Ready || _client.Conn is null)
            {
                Complete(pending, false, "Maincloud scene access cannot be requested because the player connection is offline.");
                return;
            }
            if (!pending.CloudAccessRequested)
            {
                if (!RiftWorldMainCloudSceneClient.RequestPlotSceneAccess(_client.Conn, pending.PlotId, out string accessError))
                {
                    Complete(pending, false, "Maincloud scene access was rejected: " + accessError);
                    return;
                }
                pending.CloudAccessRequested = true;
                _log("[MAIN CLOUD SCENES] Waiting for the sender-scoped scene chunks for " + pending.PlotId + ".");
                return;
            }
            if (!RiftWorldMainCloudSceneClient.HasFullScene(pending.PlotId)) return;
        }
        Complete(pending, approved, message);
    }

    private void Complete(PendingAdmission pending, bool approved, string message)
    {
        if (!_pendingByRequest.ContainsKey(pending.RequestId)) return;
        _pendingByRequest.Remove(pending.RequestId);
        _pendingByPlot.Remove(pending.PlotId);
        bool completed = ScenePortal.CompleteServerAdmission(pending.PlotId, approved, message);
        if (!completed)
            _log("[PLOT PERMISSIONS] Ignored stale portal result for " + pending.PlotId + ".");
        else
            _log("[PLOT PERMISSIONS] " + pending.PlotId + ": " + (approved ? "APPROVED" : "DENIED") + " — " + message);
    }

    private static List<object> ReadRows(DbConnection connection, string tableName)
    {
        try
        {
            Type dbType = connection.Db.GetType();
            object? table = dbType.GetProperty(tableName, BindingFlags.Instance | BindingFlags.Public)?.GetValue(connection.Db)
                ?? dbType.GetField(tableName, BindingFlags.Instance | BindingFlags.Public)?.GetValue(connection.Db);
            if (table is null) return new List<object>();
            MethodInfo? iter = table.GetType().GetMethod("Iter", BindingFlags.Instance | BindingFlags.Public,
                binder: null, types: Type.EmptyTypes, modifiers: null);
            if (iter?.Invoke(table, null) is not IEnumerable rows) return new List<object>();
            var result = new List<object>();
            foreach (object? item in rows)
                if (item is not null) result.Add(item);
            return result;
        }
        catch (Exception ex)
        {
            _logReadError(tableName, ex);
            return new List<object>();
        }
    }

    private static void _logReadError(string tableName, Exception ex)
    {
        Console.Error.WriteLine("[PLOT PERMISSIONS] Could not read " + tableName + ": " + ex.GetBaseException().Message);
    }

    private static object? GetMember(object row, string name)
    {
        Type type = row.GetType();
        return type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public)?.GetValue(row)
            ?? type.GetField(name, BindingFlags.Instance | BindingFlags.Public)?.GetValue(row);
    }

    private static string ReadString(object row, string name, string fallback = "") =>
        Convert.ToString(GetMember(row, name), CultureInfo.InvariantCulture) ?? fallback;

    private static bool ReadBool(object row, string name) =>
        Convert.ToBoolean(GetMember(row, name) ?? false, CultureInfo.InvariantCulture);

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        ScenePortal.ServerAdmissionRequested -= OnAdmissionRequested;
        _pendingByPlot.Clear();
        _pendingByRequest.Clear();
    }
}
