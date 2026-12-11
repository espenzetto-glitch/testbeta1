#nullable enable
using System;
using SpacetimeDB;
using SpacetimeDB.Types;
using SharpEngine.Graphics3D;
using RiftWorld.Net;

/// <summary>
/// Main-thread component retained for SharpEngine edit/play mode lifecycle.
/// The supplied callback is the one shared RiftWorldConnectionHub tick.
/// </summary>
public sealed class RiftWorldAdminFrameDriver : Component
{
    private Action _tick;
    public RiftWorldAdminFrameDriver(Action tick) => _tick = tick ?? throw new ArgumentNullException(nameof(tick));
    public void SetTick(Action tick) => _tick = tick ?? throw new ArgumentNullException(nameof(tick));
    public override bool RunInEditMode => true;
    public override void Update(float dt) => _tick();
}

/// <summary>
/// Admin/service adapter over NetClient's existing connection. This class no
/// longer creates a DbConnection, subscribes tables, calls FrameTick or closes
/// the socket. NetClient is the single connection owner.
/// </summary>
public sealed class RiftWorldAdminGameHost : IDisposable
{
    private DbConnection? _connection;
    private RiftWorldAdminRuntime? _runtime;
    private bool _disposed;

    public DbConnection? Connection => _connection;

    /// <summary>Attach admin callbacks and services to the player's exact socket.</summary>
    public void AttachSharedConnection(DbConnection connection, string identity)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(RiftWorldAdminGameHost));
        ArgumentNullException.ThrowIfNull(connection);

        bool sameConnection = ReferenceEquals(_connection, connection);
        if (!sameConnection)
        {
            _runtime?.Dispose();
            _runtime = null;
            _connection = connection;
        }

        Game3D.RiftWorldAdminSession.AttachSharedConnection(connection, identity);

        if (!sameConnection)
        {
            _runtime = new RiftWorldAdminRuntime(connection, Console.WriteLine, driveConnectionFrameTick: false);
            _runtime.RegisterCallbacks();
            RiftWorldAdminServiceRegistry.Install(_runtime);
        }

        Console.WriteLine("[RIFTWORLD ADMIN] Attached to the existing NetClient connection. No second socket created.");
    }

    /// <summary>Compatibility entry point; delegates to NetClient and never builds its own connection.</summary>
    public void Connect()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(RiftWorldAdminGameHost));
        NetClient client = NetClient.Current
            ?? throw new InvalidOperationException("Create NetClient before attaching the RiftWorld admin host.");

        if (client.Conn is DbConnection connection && !string.IsNullOrWhiteSpace(client.Identity))
            AttachSharedConnection(connection, client.Identity);
        else if (client.Conn is null)
            client.Connect();
        else
            Console.WriteLine("[RIFTWORLD ADMIN] Waiting for the existing player connection to authenticate.");
    }

    public void MarkSharedSubscriptionReady(DbConnection connection)
    {
        if (ReferenceEquals(_connection, connection))
            Game3D.RiftWorldAdminSession.MarkSharedSubscriptionReady(connection);
    }

    public void MarkSharedSubscriptionError(DbConnection connection, string error)
    {
        if (ReferenceEquals(_connection, connection))
            Game3D.RiftWorldAdminSession.MarkSharedSubscriptionError(connection, error);
    }

    public void MarkSharedConnectionFailed(string error) =>
        Game3D.RiftWorldAdminSession.MarkSharedConnectionFailed(error);

    public void MarkSharedDisconnected(DbConnection connection, string reason)
    {
        if (ReferenceEquals(_connection, connection))
            Game3D.RiftWorldAdminSession.MarkSharedDisconnected(connection, reason);
    }

    /// <summary>Processes admin runtime work only; NetClient performs FrameTick exactly once.</summary>
    public void Tick()
    {
        if (_disposed) return;
        _runtime?.Pump(8, 64);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _runtime?.Dispose();
        _runtime = null;

        if (_connection is not null)
        {
            Game3D.RiftWorldAdminSession.DetachSharedConnection(_connection);
            _connection = null;
        }
        // Intentionally do not call Disconnect: the NetClient owns the socket.
    }
}