using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading;
using SpacetimeDB;
using SpacetimeDB.Types;
using SharpEngine.Graphics3D;

namespace RiftWorld.Net;

public readonly record struct WorldPlotGateEntryResult(string PlotId, string Outcome, string Message);

public sealed class NetClient
{
    public static NetClient? Current { get; private set; }

    // Shared-consumer lifecycle. Admin and service integrations attach to this
    // exact DbConnection instead of constructing another socket/subscription.
    public event Action<DbConnection, string>? SharedConnectionAvailable;
    public event Action<DbConnection>? SharedSubscriptionReady;
    public event Action<DbConnection, string>? SharedSubscriptionFailed;
    public event Action<string>? SharedConnectionFailed;
    public event Action<DbConnection, string>? SharedConnectionDisconnected;

    public string WorldStreamPlayerEntityId
    {
        get
        {
            string stableIdentity = Identity.Replace("0x", "").Replace("0X", "").ToLowerInvariant();
            return stableIdentity.Length == 0 ? "" : "player-" + stableIdentity;
        }
    }

    public string WorldStreamStatus { get; private set; } = "WAITING FOR CONNECTION";
    public string WorldStreamLastSync { get; private set; } = "Never";
    public int WorldStreamRemotePlayers { get; private set; }

    // Incremented whenever the underlying session drops or is re-established.
    // WorldStreamMultiplayerBridge uses this to force a fresh JoinWorld call.
    private int _connectionEpoch;
    public int ConnectionEpoch => Volatile.Read(ref _connectionEpoch);

    public NetClient()
    {
        Current = this;
    }

    // RIFTWORLD_LOCAL_GATE_TEST_TARGETS_V1: production defaults remain unchanged.
    private static readonly string ServerUri = Environment.GetEnvironmentVariable("RIFTWORLD_SERVER_URI") ?? "https://maincloud.spacetimedb.com";
    private static readonly string Db = Environment.GetEnvironmentVariable("RIFTWORLD_DATABASE") ?? "my-spacetime-app-xch90";
    private int _gen;
    private readonly ConcurrentQueue<WorldPlotGateEntryResult> _worldPlotGateEntryResults = new();
    private DbConnection? _reducerCallbackConnection;

    public DbConnection? Conn { get; private set; }
    public string Identity { get; private set; } = "";
    public bool Ready { get; private set; }
    public string Status { get; private set; } = "Not connected";

    public static string Profile { get; } = Environment.GetEnvironmentVariable("RIFTWORLD_PROFILE") ?? "default";
    public static string PlayerName => Profile == "default" ? Environment.UserName : Environment.UserName + "-" + Profile;

    private static string LegacyProfileTokenPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RiftWorld", "game-client-" + Profile + ".token");

    // The default Game3D profile reuses the exact token previously used by the
    // admin host, preserving its admin identity when both roles share one socket.
    // Additional --client profiles retain their own player identities.
    private static string TokenPath => Environment.GetEnvironmentVariable("RIFTWORLD_TOKEN_PATH")
        ?? (Profile == "default"
            ? Environment.GetEnvironmentVariable("RIFTWORLD_ADMIN_TOKEN_PATH")
                ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "RiftWorld", "spacetime-client-token.txt")
            : LegacyProfileTokenPath);

        // Local SpacetimeDB has its own signing identity.
    // Never reuse the Maincloud/admin token against localhost.
    private static bool IsLocalSpacetimeServer =>
        Uri.TryCreate(ServerUri, UriKind.Absolute, out var endpoint) && endpoint.IsLoopback;

    private static string LocalServerTokenPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "RiftWorld", "Tokens", "local-spacetimedb.token");
private static string? LoadSavedToken()
    {
        string[] candidates = IsLocalSpacetimeServer
            ? new[] { LocalServerTokenPath }
            : Profile == "default"
                ? new[] { TokenPath, LegacyProfileTokenPath }
                : new[] { TokenPath };

        foreach (string path in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                if (!File.Exists(path)) continue;
                string token = File.ReadAllText(path).Trim();
                if (!string.IsNullOrWhiteSpace(token)) return token;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("[RIFTWORLD] Could not read saved token '" + path + "': " + ex.Message);
            }
        }
        return null;
    }

    private void AttachWorldPlotGateCallbacks(DbConnection connection)
    {
        if (ReferenceEquals(_reducerCallbackConnection, connection))
            return;

        _reducerCallbackConnection = connection;
        connection.Reducers.OnRequestWorldPlotGateEntry += (ctx, plotId) =>
        {
            string outcome;
            string message = string.Empty;

            if (ctx.Event.Status is Status.Committed)
            {
                outcome = "committed";
            }
            else if (ctx.Event.Status is Status.Failed(var reason))
            {
                outcome = "failed";
                message = reason?.ToString() ?? "The server rejected plot entry.";
            }
            else
            {
                outcome = "unknown";
                message = "The server did not confirm the gate-entry result.";
            }

            _worldPlotGateEntryResults.Enqueue(new WorldPlotGateEntryResult(plotId, outcome, message));
        };
    }

    public bool TryDequeueWorldPlotGateEntryResult(out WorldPlotGateEntryResult result)
        => _worldPlotGateEntryResults.TryDequeue(out result);

    private void RaiseSharedConnectionAvailable(DbConnection connection, string identity)
    {
        try { SharedConnectionAvailable?.Invoke(connection, identity); }
        catch (Exception ex) { Console.Error.WriteLine("[RIFTWORLD SHARED ATTACH ERROR] " + ex); }
    }

    private void RaiseSharedSubscriptionReady(DbConnection connection)
    {
        try { SharedSubscriptionReady?.Invoke(connection); }
        catch (Exception ex) { Console.Error.WriteLine("[RIFTWORLD SHARED READY ERROR] " + ex); }
    }

    private void RaiseSharedSubscriptionFailed(DbConnection connection, string error)
    {
        try { SharedSubscriptionFailed?.Invoke(connection, error); }
        catch (Exception ex) { Console.Error.WriteLine("[RIFTWORLD SHARED SUBSCRIPTION ERROR] " + ex); }
    }

    private void RaiseSharedConnectionFailed(string error)
    {
        try { SharedConnectionFailed?.Invoke(error); }
        catch (Exception ex) { Console.Error.WriteLine("[RIFTWORLD SHARED CONNECTION ERROR] " + ex); }
    }

    private void RaiseSharedConnectionDisconnected(DbConnection connection, string reason)
    {
        try { SharedConnectionDisconnected?.Invoke(connection, reason); }
        catch (Exception ex) { Console.Error.WriteLine("[RIFTWORLD SHARED DISCONNECT ERROR] " + ex); }
    }

    public void Connect()
    {
        if (Conn != null) Logout();

        int gen = ++_gen;
        Status = "Connecting...";
        Ready = false;

        var b = DbConnection.Builder().WithUri(ServerUri).WithDatabaseName(Db).WithAutomaticReconnect();
        string? savedToken = LoadSavedToken();
        if (!string.IsNullOrWhiteSpace(savedToken))
        {
            b = b.WithToken(savedToken);
            Console.WriteLine("[RIFTWORLD AUTH] Reusing the selected shared/profile identity token.");
        }

        Conn = b.OnConnect((c, id, tok) =>
            {
                if (gen != _gen) return;

                AttachWorldPlotGateCallbacks(c);
                Interlocked.Increment(ref _connectionEpoch);
                Identity = id.ToString();
                Ready = false;
                Status = "Connected, subscribing...";
                SaveToken(tok);

                Console.WriteLine("[RIFTWORLD CONNECTED] Identity: " + Identity);
                RaiseSharedConnectionAvailable(c, Identity);

                // Register the table subscription once. WithAutomaticReconnect keeps
                // this subscription and replays it after an automatic reconnect.
                c.SubscriptionBuilder()
                 .OnApplied(_ =>
                 {
                     if (gen != _gen) return;
                     // Register plot destinations before the client becomes Ready and before App3D hotkeys run.
                     foreach (var plot in c.Db.WorldPlotParcel.Iter())
                         ScenePortal.RegisterServerGatedScene(plot.PlotId, plot.SceneId);
                     Ready = true;
                     Status = "Online";
                     Console.WriteLine("[RIFTWORLD READY] Subscription applied; multiplayer session is ready.");
                     RaiseSharedSubscriptionReady(c);
                 })
                 .OnError((_, e) =>
                 {
                     if (gen != _gen) return;
                     Ready = false;
                     Status = "Sub error: " + e.Message;
                     Console.Error.WriteLine("[RIFTWORLD SUBSCRIPTION ERROR] " + e);
                     RaiseSharedSubscriptionFailed(c, e.Message);
                 })
                 .SubscribeToAllTables();
                // RIFTWORLD_MAINCLOUD_SCENE_VIEW_SUBSCRIPTION_V1
                c.SubscriptionBuilder()
                    .AddQuery(q => q.From.RiftWorldCloudMyPlotSceneChunks())
                    .Subscribe();
            })
            .OnAutomaticReconnect((c, id, tok) =>
            {
                if (gen != _gen) return;

                AttachWorldPlotGateCallbacks(c);

                // OnConnect is not called for automatic reconnects. The SDK invokes
                // OnAutomaticReconnect, then replays the existing subscriptions.
                // OnApplied above runs again after the refreshed cache is reconciled.
                Interlocked.Increment(ref _connectionEpoch);
                Identity = id.ToString();
                Ready = false;
                Status = "Reconnected, restoring subscriptions...";
                SaveToken(tok);

                Console.WriteLine("[RIFTWORLD RECONNECTED] Identity: " + Identity);
                RaiseSharedConnectionAvailable(c, Identity);
            })
            .OnConnectError((e, _) =>
            {
                if (gen != _gen) return;
                Ready = false;
                Status = "Connect error: " + e.Message;
                Console.Error.WriteLine("[RIFTWORLD CONNECT ERROR] " + e);
                RaiseSharedConnectionFailed(e.Message);
            })
            .OnDisconnect((c, e, next) =>
            {
                if (gen != _gen) return;

                Ready = false;
                Interlocked.Increment(ref _connectionEpoch);

                string reason = e?.Message ?? "Connection closed";
                Status = next is null
                    ? "Disconnected: " + reason
                    : "Reconnecting: " + reason;

                Console.WriteLine("[RIFTWORLD DISCONNECTED] " + Status);
                RaiseSharedConnectionDisconnected(c, reason);
            })
            .Build();
    }

    private static void SaveToken(string token)
    {
        try
        {
            string path = IsLocalSpacetimeServer ? LocalServerTokenPath : TokenPath;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, token);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("[RIFTWORLD] Could not save token: " + ex.Message);
        }
    }

    /// <summary>
    /// Permanently closes this client connection. The persistent RPG character
    /// in PlayerCharacter is intentionally retained.
    /// </summary>
    public void Logout()
    {
        _gen++;
        Interlocked.Increment(ref _connectionEpoch);

        var c = Conn;
        if (c is not null)
            RaiseSharedConnectionDisconnected(c, "Logged out");
        Conn = null;
        Ready = false;
        Identity = "";
        Status = "Logged out";
        WorldStreamStatus = "LOGGED OUT";
        WorldStreamRemotePlayers = 0;

        try
        {
            c?.Disconnect();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("[RIFTWORLD LOGOUT] " + ex.Message);
        }
    }

    /// <summary>Upserts only the caller-owned multiplayer player entity through the shared command union.</summary>
    public bool SaveMyWorldStreamPlayer(
        string entityId, string scene, int chunkX, int chunkY,
        float x, float y, float z, float yaw, string stateJson)
    {
        if (Conn == null || !Ready)
        {
            WorldStreamStatus = "WAITING FOR CONNECTION";
            return false;
        }

        if (!string.Equals(entityId, WorldStreamPlayerEntityId, StringComparison.Ordinal))
        {
            WorldStreamStatus = "IDENTITY MISMATCH - WRITE BLOCKED";
            return false;
        }

        var result = global::Game3D.RiftWorldCommandBus.Dispatch(
            new global::Game3D.WorldStreamUpsertMyEntityCommand(
                entityId, scene, chunkX, chunkY, x, y, z, yaw,
                string.IsNullOrWhiteSpace(stateJson) ? "{}" : stateJson));
        if (!result.Accepted)
        {
            WorldStreamStatus = "SAVE ERROR: " + result.Message;
            return false;
        }

        WorldStreamStatus = "PLAYER SAVE REQUESTED";
        WorldStreamLastSync = DateTime.Now.ToString("HH:mm:ss");
        return true;
    }

    public void SetWorldStreamOverview(string status, int remotePlayers)
    {
        WorldStreamStatus = status;
        WorldStreamRemotePlayers = remotePlayers;
    }

    public void Tick() => Conn?.FrameTick();

    public PlayerCharacter? Me()
    {
        if (Conn == null) return null;

        foreach (var p in Conn.Db.PlayerCharacter.Iter())
            if (p.Identity.ToString() == Identity)
                return p;

        return null;
    }

    public void Enter(string name) => ReportCommand(global::Game3D.RiftWorldCommandBus.Dispatch(new global::Game3D.PlayerEnterWorldCommand(name)));
    public void MoveTo(int x, int y) => ReportCommand(global::Game3D.RiftWorldCommandBus.Dispatch(new global::Game3D.PlayerMoveWorldCommand(x, y)));
    public void Attack(ulong monsterId) => ReportCommand(global::Game3D.RiftWorldCommandBus.Dispatch(new global::Game3D.PlayerAttackMonsterCommand(monsterId)));
    public void Cast(string code, ulong monsterId) => ReportCommand(global::Game3D.RiftWorldCommandBus.Dispatch(new global::Game3D.PlayerCastAbilityCommand(code, monsterId)));
    public void CastPlayer(string code, SpacetimeDB.Identity targetIdentity) => ReportCommand(global::Game3D.RiftWorldCommandBus.Dispatch(new global::Game3D.PlayerCastPlayerAbilityCommand(code, targetIdentity)));

    private static void ReportCommand(global::Game3D.RiftWorldCommandResult result)
    {
        if (!result.Accepted)
            Console.Error.WriteLine("[RIFTWORLD COMMAND BLOCKED] " + result.Route + ": " + result.Message);
    }
}
