#nullable enable
using System;
using global::Game3D;

namespace Game3D.RiftWorldDynamicAdmin;

/// <summary>
/// Gate-first dungeon workflow. The main database returns an explicit
/// WorldPlotGateAdmissionResult (Approved/Denied); only Approved can queue the
/// existing dungeon-instance outbox reducer. The backend installer also applies
/// both the Gate policy and legacy item/deny requirements inside the reducers.
/// </summary>
public static class RiftWorldDungeonAdmissionCoordinator
{
    private sealed record PendingGate(string PlotId, string GateRequestId, string DungeonRequestId, DateTime StartedUtc);
    private static PendingGate? _pendingGate;
    private static string? _watchingDungeonRequestId;
    private static DateTime _watchStartedUtc;
    private static string _status = "No dungeon admission request is active.";

    static RiftWorldDungeonAdmissionCoordinator()
    {
        RiftWorldAdminReducerOutcomeMonitor.OutcomeReceived += OnReducerOutcome;
    }

    public static string Status => _status;
    public static event Action<string>? StatusChanged;

    public static bool Begin(string plotId)
    {
        string safePlotId = (plotId ?? string.Empty).Trim();
        if (safePlotId.Length == 0)
        {
            SetStatus("Dungeon request blocked: select a plot first.");
            return false;
        }
        if (_pendingGate is not null || _watchingDungeonRequestId is not null)
        {
            SetStatus("A Gate-to-Dungeon request is already being processed.");
            return false;
        }

        string gateRequestId = "g-" + Guid.NewGuid().ToString("N");
        string dungeonRequestId = "d-" + Guid.NewGuid().ToString("N");
        global::Game3D.RiftWorldCommandResult gateResult = global::Game3D.RiftWorldCommandBus.Dispatch(
            new global::Game3D.WorldPlotGatePolicyAdmissionCommand(safePlotId, gateRequestId));
        if (!gateResult.Accepted)
        {
            SetStatus("Gate admission request rejected before sending: " + gateResult.Message);
            return false;
        }

        _pendingGate = new PendingGate(safePlotId, gateRequestId, dungeonRequestId, DateTime.UtcNow);
        RiftWorldAdminReducerOutcomeMonitor.RecordQueued(
            "RequestWorldPlotGateAdmission", "dungeons", "Gate admission decision requested for " + safePlotId + ".");
        SetStatus("Gate admission requested. Waiting for the server's explicit Approved/Denied result.");
        return true;
    }

    public static void Tick(RiftWorldAdminLiveStateSnapshot snapshot)
    {
        PendingGate? pending = _pendingGate;
        if (pending is not null)
        {
            if ((DateTime.UtcNow - pending.StartedUtc).TotalSeconds > 25)
            {
                _pendingGate = null;
                SetStatus("Gate admission timed out. No dungeon instance was requested.");
                return;
            }

            RiftWorldAdminLiveRow? admission = snapshot.FindGateAdmission(pending.GateRequestId);
            if (admission is null) return;

            _pendingGate = null;
            if (!admission.GetBool("Approved"))
            {
                SetStatus("GATE DENIED: " + admission.Get("Message", "The server denied plot admission."));
                return;
            }

            RiftWorldAdminLiveRow? config = snapshot.FindDungeonConfig(pending.PlotId);
            if (config is null || !config.GetBool("Enabled"))
            {
                SetStatus("Gate approved, but no enabled dungeon configuration exists. No instance was requested.");
                return;
            }

            global::Game3D.RiftWorldCommandResult dungeonResult = global::Game3D.RiftWorldCommandBus.Dispatch(
                new global::Game3D.WorldPlotDungeonRequestCommand(pending.PlotId, pending.DungeonRequestId));
            if (!dungeonResult.Accepted)
            {
                SetStatus("Gate approved, but the dungeon request was rejected: " + dungeonResult.Message);
                return;
            }

            RiftWorldAdminReducerOutcomeMonitor.RecordQueued(
                "RequestWorldPlotDungeonInstance", "dungeons", "Gate approved: " + admission.Get("Message") + ".");
            _watchingDungeonRequestId = pending.DungeonRequestId;
            _watchStartedUtc = DateTime.UtcNow;
            SetStatus("GATE APPROVED. Dungeon request queued. Waiting for its subscribed status: queued / created / failed.");
            return;
        }

        if (_watchingDungeonRequestId is null) return;
        RiftWorldAdminLiveRow? request = snapshot.FindDungeonRequest(_watchingDungeonRequestId);
        if (request is null)
        {
            if ((DateTime.UtcNow - _watchStartedUtc).TotalSeconds > 45)
            {
                _watchingDungeonRequestId = null;
                SetStatus("Dungeon request status did not appear in the subscribed database cache. Check the Async IDC outbox and failure tables.");
            }
            return;
        }

        string status = request.Get("Status", "queued");
        if (string.Equals(status, "created", StringComparison.OrdinalIgnoreCase))
        {
            string createdRequestId = _watchingDungeonRequestId;
            _watchingDungeonRequestId = null;
            SetStatus("DUNGEON CREATED. The remote Dungeons database confirmed request " + createdRequestId + ".");
        }
        else if (string.Equals(status, "failed", StringComparison.OrdinalIgnoreCase))
        {
            string error = request.Get("Error", "The remote dungeon outbox returned a failure.");
            _watchingDungeonRequestId = null;
            SetStatus("DUNGEON CREATION FAILED: " + error);
        }
        else
        {
            SetStatus("Dungeon instance request status: " + status + ". Waiting for remote Dungeons result.");
        }
    }

    private static void OnReducerOutcome(RiftWorldAdminReducerOutcome outcome)
    {
        // A reducer can fail before it creates a subscribed result row. Do not leave
        // the Gate/Dungeon workflow stuck waiting for a row that will never exist.
        if (_pendingGate is not null &&
            string.Equals(outcome.ReducerName, "RequestWorldPlotGateAdmission", StringComparison.Ordinal) &&
            outcome.Status is "REJECTED" or "UNKNOWN")
        {
            string plotId = _pendingGate.PlotId;
            _pendingGate = null;
            SetStatus("Gate admission reducer " + outcome.Status.ToLowerInvariant() + " for " + plotId + ": " + outcome.Message);
            return;
        }

        if (_watchingDungeonRequestId is not null &&
            string.Equals(outcome.ReducerName, "RequestWorldPlotDungeonInstance", StringComparison.Ordinal) &&
            outcome.Status is "REJECTED" or "UNKNOWN")
        {
            string requestId = _watchingDungeonRequestId;
            _watchingDungeonRequestId = null;
            SetStatus("Dungeon request reducer " + outcome.Status.ToLowerInvariant() + " for " + requestId + ": " + outcome.Message);
        }
    }

    private static void SetStatus(string message)
    {
        _status = message;
        try { StatusChanged?.Invoke(message); } catch { }
    }
}
