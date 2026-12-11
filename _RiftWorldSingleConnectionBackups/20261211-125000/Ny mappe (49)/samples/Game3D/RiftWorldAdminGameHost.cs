#nullable enable
using System;
using System.IO;
using SpacetimeDB;
using SpacetimeDB.Types;
using SharpEngine.Graphics3D;

/// <summary>
/// Drives the SpacetimeDB connection on the SharpEngine main/update thread.
/// RunInEditMode keeps the connection alive while the editor is open.
/// </summary>
public sealed class RiftWorldAdminFrameDriver : Component
{
    private readonly Action _tick;
    public RiftWorldAdminFrameDriver(Action tick) => _tick = tick ?? throw new ArgumentNullException(nameof(tick));
    public override bool RunInEditMode => true;
    public override void Update(float dt) => _tick();
}

/// <summary>
/// Game3D-owned connection to the same RiftWorld database as RiftWorldLiveClient.
/// The separate console application cannot share its in-memory DbConnection;
/// this host reuses its saved client token so the game can retain the same identity.
/// </summary>
public sealed class RiftWorldAdminGameHost : IDisposable
{
    private const string DefaultServerUri = "https://maincloud.spacetimedb.com";
    private const string DefaultDatabase = "my-spacetime-app-xch90";
    private DbConnection? _connection;
    private RiftWorldAdminRuntime? _runtime;
    private bool _disposed;

    private static string ServerUri => Environment.GetEnvironmentVariable("RIFTWORLD_SERVER_URI") ?? DefaultServerUri;
    private static string Database => Environment.GetEnvironmentVariable("RIFTWORLD_DATABASE") ?? DefaultDatabase;
    private static string AuthTokenPath =>
        Environment.GetEnvironmentVariable("RIFTWORLD_ADMIN_TOKEN_PATH")
        ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "RiftWorld", "spacetime-client-token.txt");

    public void Connect()
    {
        if (_connection is not null) throw new InvalidOperationException("RiftWorld Game3D connection has already been created.");
        Console.WriteLine("[RIFTWORLD] Connecting Game3D to " + ServerUri + " / " + Database);

        var builder = DbConnection.Builder()
            .WithUri(ServerUri)
            .WithDatabaseName(Database)
            .WithAutomaticReconnect();

        string? savedToken = LoadAuthToken();
        if (!string.IsNullOrWhiteSpace(savedToken))
        {
            builder = builder.WithToken(savedToken);
            Console.WriteLine("[RIFTWORLD AUTH] Reusing the saved RiftWorld client identity token.");
        }
        else
        {
            Console.WriteLine("[RIFTWORLD AUTH] No saved client token was found. The server may assign a new identity.");
        }

        _connection = builder
            .OnConnect((conn, identity, token) =>
            {
                SaveAuthToken(token);
                Game3D.RiftWorldAdminSession.AttachSharedConnection(conn, identity.ToString());
                Console.WriteLine("[RIFTWORLD CONNECTED] Identity: " + identity);

                _runtime = new RiftWorldAdminRuntime(conn, Console.WriteLine, driveConnectionFrameTick: false);
                _runtime.RegisterCallbacks();
                RiftWorldAdminServiceRegistry.Install(_runtime);

                // Game3D owns this single all-table subscription. Do not add a second one elsewhere.
                conn.SubscriptionBuilder()
                    .OnApplied(_ =>
                    {
                        Console.WriteLine("[RIFTWORLD] Subscription ready; MMO/admin cache synchronized.");
                        Game3D.RiftWorldAdminSession.MarkSharedSubscriptionReady(conn);
                    })
                    .OnError((_, error) =>
                    {
                        Console.WriteLine("[RIFTWORLD SUBSCRIPTION ERROR] " + error.Message);
                        Game3D.RiftWorldAdminSession.MarkSharedSubscriptionError(conn, error.Message);
                    })
                    .SubscribeToAllTables();
            })
            .OnAutomaticReconnect((conn, identity, token) =>
            {
                SaveAuthToken(token);
                Game3D.RiftWorldAdminSession.AttachSharedConnection(conn, identity.ToString());
                Console.WriteLine("[RIFTWORLD RECONNECTED] Identity: " + identity + "; subscriptions are restored by the SDK.");
            })
            .OnConnectError((error, next) =>
            {
                Console.WriteLine("[RIFTWORLD CONNECTION ERROR] " + error.Message);
                Game3D.RiftWorldAdminSession.MarkSharedConnectionFailed(error.Message);
            })
            .OnDisconnect((conn, error, next) =>
            {
                string reason = error?.Message ?? "Connection closed";
                Console.WriteLine("[RIFTWORLD DISCONNECTED] " + reason);
                Game3D.RiftWorldAdminSession.MarkSharedDisconnected(conn, reason);
            })
            .Build();
    }

    /// <summary>Called exactly once per engine frame by RiftWorldAdminFrameDriver.</summary>
    public void Tick()
    {
        if (_disposed) return;
        try { _connection?.FrameTick(); }
        catch (Exception ex) { Console.WriteLine("[RIFTWORLD FRAME TICK ERROR] " + ex.Message); }
        _runtime?.Pump(8, 64);
    }

    private static string? LoadAuthToken()
    {
        try { return File.Exists(AuthTokenPath) ? File.ReadAllText(AuthTokenPath).Trim() : null; }
        catch (Exception ex)
        {
            Console.WriteLine("[RIFTWORLD AUTH] Could not read saved token: " + ex.Message);
            return null;
        }
    }

    private static void SaveAuthToken(string token)
    {
        if (string.IsNullOrWhiteSpace(token)) return;
        try
        {
            string? directory = Path.GetDirectoryName(AuthTokenPath);
            if (!string.IsNullOrWhiteSpace(directory)) Directory.CreateDirectory(directory);
            File.WriteAllText(AuthTokenPath, token);
        }
        catch (Exception ex) { Console.WriteLine("[RIFTWORLD AUTH] Could not save refreshed token: " + ex.Message); }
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
            try { _connection.Disconnect(); }
            catch (Exception ex) { Console.WriteLine("[RIFTWORLD DISCONNECT ERROR] " + ex.Message); }
            _connection = null;
        }
    }
}

