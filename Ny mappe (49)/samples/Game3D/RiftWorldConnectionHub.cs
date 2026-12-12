#nullable enable

using System;
using System.IO;
using RiftWorld.Net;
using SpacetimeDB;
using SpacetimeDB.Types;

namespace Game3D;

/// <summary>
/// Coordinates all Game3D integrations around the one NetClient-owned
/// SpacetimeDB DbConnection. It does not create a connection of its own.
/// </summary>
public sealed class RiftWorldConnectionHub : IDisposable
{
    private readonly NetClient _client;
    private readonly RiftWorldAdminGameHost _adminHost;
    private readonly RiftWorldPlotPermissionGateAdmissionBridge _gateBridge; // RIFTWORLD_PLOT_GATE_PERMISSION_BRIDGE_FIELD_V1
    private readonly Action<string> _log;

    private DiskShapeJsonBridge? _diskShape;
    private DbConnection? _diskShapeConnection;
    private bool _disposed;

    private static string DiskShapeRoot =>
        Environment.GetEnvironmentVariable("RIFTWORLD_DISKSHAPE_PATH")
        ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "RiftWorld",
            "DiskShapeJson");

    public RiftWorldConnectionHub(
        NetClient client,
        Action<string>? logger = null)
    {
        _client = client ?? throw new ArgumentNullException(nameof(client));
        _log = logger ?? Console.WriteLine;

        _adminHost = new RiftWorldAdminGameHost();
        _gateBridge = // RIFTWORLD_PLOT_GATE_PERMISSION_BRIDGE_CREATE_V1
        new RiftWorldPlotPermissionGateAdmissionBridge(_client, _log);

        _client.SharedConnectionAvailable += OnConnectionAvailable;
        _client.SharedSubscriptionReady += OnSubscriptionReady;
        _client.SharedSubscriptionFailed += OnSubscriptionFailed;
        _client.SharedConnectionFailed += OnConnectionFailed;
        _client.SharedConnectionDisconnected += OnConnectionDisconnected;
    }

    /// <summary>
    /// Returns the single connection owned by NetClient.
    /// </summary>
    public DbConnection? Connection => _client.Conn;

    public bool IsConnected => _client.Conn is not null;

    public bool IsReady => _client.Ready;

    public bool IsAdmin => RiftWorldAdminSession.CanAdmin;

    /// <summary>
    /// Verifies that the player and admin integrations reference
    /// exactly the same DbConnection instance.
    /// </summary>
    public bool UsesOneConnection =>
        _client.Conn is not null
        && ReferenceEquals(
            _client.Conn,
            RiftWorldAdminSession.Connection)
        && ReferenceEquals(
            _client.Conn,
            _adminHost.Connection);

    public string PlayerStatus => _client.Status;

    public string AdminStatus => RiftWorldAdminSession.StatusText;

    public DiskShapeJsonBridge? DiskShape => _diskShape;

    /// <summary>
    /// Starts the one connection owned by NetClient.
    /// The admin host does not create another connection.
    /// </summary>
    public void Connect()
    {
        ThrowIfDisposed();
        _client.Connect();
    }

    /// <summary>
    /// Called once per engine frame.
    ///
    /// NetClient performs the only socket FrameTick.
    /// Admin services and other integrations only pump their own work.
    /// </summary>
    public void Tick()
    {
        ThrowIfDisposed();

        _client.Tick();

        _adminHost.Tick();

        _gateBridge.Tick();

        if (RiftWorldAdminSession.IsSubscribed)
        {
            _diskShape?.Tick();
        }
    }

    private void OnConnectionAvailable(
        DbConnection connection,
        string identity)
    {
        if (_disposed)
            return;

        _adminHost.AttachSharedConnection(connection, identity);

        AttachDiskShapeTo(connection);

        _log(
            "[CONNECTION HUB] Player, Admin Studio, WorldPlots "
            + "and service integrations share identity "
            + identity + ".");
    }

    private void OnSubscriptionReady(DbConnection connection)
    {
        if (_disposed)
            return;

        _adminHost.MarkSharedSubscriptionReady(connection);

        _log(
            "[CONNECTION HUB] Shared SpacetimeDB table cache is ready.");
    }

    private void OnSubscriptionFailed(
        DbConnection connection,
        string error)
    {
        if (_disposed)
            return;

        _adminHost.MarkSharedSubscriptionError(
            connection,
            error);

        _log(
            "[CONNECTION HUB] Subscription failed: " + error);
    }

    private void OnConnectionFailed(string error)
    {
        if (_disposed)
            return;

        _adminHost.MarkSharedConnectionFailed(error);

        _log(
            "[CONNECTION HUB] Connection failed: " + error);
    }

    private void OnConnectionDisconnected(
        DbConnection connection,
        string reason)
    {
        if (_disposed)
            return;

        _adminHost.MarkSharedDisconnected(
            connection,
            reason);

        _log(
            "[CONNECTION HUB] Disconnected: " + reason);
    }

    /// <summary>
    /// Attaches DiskShape to the existing shared connection.
    /// It never creates its own SpacetimeDB connection.
    /// </summary>
    private void AttachDiskShapeTo(DbConnection connection)
    {
        if (ReferenceEquals(_diskShapeConnection, connection)
            && _diskShape is not null)
        {
            return;
        }

        _diskShape?.Dispose();
        _diskShape = null;
        _diskShapeConnection = connection;

        try
        {
            string root = Path.GetFullPath(DiskShapeRoot);

            Directory.CreateDirectory(root);

            _diskShape = new DiskShapeJsonBridge(
                _adminHost,
                root,
                _log);

            RiftWorldUnifiedWorkspace.AttachDiskShape(_diskShape);

            _log(
                "[CONNECTION HUB] DiskShape attached: " + root);
        }
        catch (Exception ex)
        {
            // DiskShape is optional. Its failure must not prevent
            // the player connection or Admin Studio from starting.
            _log(
                "[CONNECTION HUB] DiskShape is unavailable: "
                + ex.GetBaseException().Message);
        }
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(
                nameof(RiftWorldConnectionHub));
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;

        _client.SharedConnectionAvailable -= OnConnectionAvailable;
        _client.SharedSubscriptionReady -= OnSubscriptionReady;
        _client.SharedSubscriptionFailed -= OnSubscriptionFailed;
        _client.SharedConnectionFailed -= OnConnectionFailed;
        _client.SharedConnectionDisconnected -= OnConnectionDisconnected;

        _gateBridge.Dispose();

        _diskShape?.Dispose();
        _diskShape = null;
        _diskShapeConnection = null;

        // The hub does not own a separate socket.
        // NetClient remains the sole connection owner.
        _adminHost.Dispose();

        _client.Logout();

        _log(
            "[CONNECTION HUB] Shared connection consumers detached.");
    }
}