#nullable enable
using System;
using RiftWorld.Net;
using SharpEngine.Graphics3D;

namespace Game3D;

/// <summary>
/// Completes the existing ScenePortal server-admission state machine by using
/// the player's existing NetClient connection and reducer callback queue.
/// No socket, token, subscription, or database is created here.
/// </summary>
public sealed class RiftWorldGateAdmissionBridge : IDisposable
{
    private readonly NetClient _client;
    private readonly Action<string> _log;
    private bool _disposed;

    public RiftWorldGateAdmissionBridge(NetClient client, Action<string>? logger = null)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _log = logger ?? Console.WriteLine;
        ScenePortal.ServerAdmissionRequested += OnAdmissionRequested;
    }

    private void OnAdmissionRequested(ScenePortal portal)
    {
        if (_disposed || portal is null)
            return;

        string plotId = (portal.GatePlotId ?? string.Empty).Trim();
        if (plotId.Length == 0)
        {
            ScenePortal.CompleteServerAdmission(
                plotId,
                approved: false,
                message: "This portal has no GatePlotId. Entry is blocked.");
            return;
        }

        if (!_client.Ready || _client.Conn is null)
        {
            ScenePortal.CompleteServerAdmission(
                plotId,
                approved: false,
                message: "RiftWorld is not connected. Entry is blocked until the server connection is ready.");
            return;
        }

        RiftWorldCommandResult result = RiftWorldCommandBus.Dispatch(
            new WorldPlotGateAdmissionCommand(plotId));

        if (!result.Accepted)
        {
            ScenePortal.CompleteServerAdmission(plotId, false, result.Message);
            _log("[GATE] Request blocked before reaching the server: " + result.Message);
            return;
        }

        _log("[GATE] Server admission requested for plot " + plotId + ".");
    }

    /// <summary>Call after NetClient.Tick so reducer callbacks are already queued.</summary>
    public void Tick()
    {
        if (_disposed)
            return;

        while (_client.TryDequeueWorldPlotGateEntryResult(out WorldPlotGateEntryResult result))
        {
            // The current reducer callback reports transaction status. This assumes
            // the server rejects denied admission by failing the reducer. If the live
            // backend instead commits a separate allow/deny result row, that row must
            // become the source of approval before this bridge is used in production.
            bool approved = string.Equals(result.Outcome, "committed", StringComparison.OrdinalIgnoreCase);
            string message = !string.IsNullOrWhiteSpace(result.Message)
                ? result.Message
                : approved
                    ? "The RiftWorld server approved plot entry."
                    : "The RiftWorld server did not approve plot entry.";

            if (!ScenePortal.CompleteServerAdmission(result.PlotId, approved, message))
                _log("[GATE] Ignored a stale admission response for plot " + result.PlotId + ".");
            else
                _log("[GATE] Plot " + result.PlotId + ": " + (approved ? "APPROVED" : "DENIED") + " — " + message);
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        ScenePortal.ServerAdmissionRequested -= OnAdmissionRequested;
    }
}
