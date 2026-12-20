
using System.Collections.Generic;
using System.Linq;
using SpacetimeDB;
using SpacetimeDB.Types;

namespace Game3D;

/// <summary>
/// Owns one SpacetimeDB connection for the SharpEngine editor. FrameTick is called by
/// RiftWorldAdminEditorScript.OnUpdate on the game/editor thread. No console-client
/// process is required, and all rows are read from the one SubscribeToAllTables cache.
/// </summary>
public static class RiftWorldAdminSession
{
    // Local development admin identity (matches the server)
    private const string DefaultAdminIdentity = "c2002f0e1ef63349abf36a308e0acf144c34ceeda0ab2b4fc5f057e096da3c9f";
    
    private static readonly string TokenPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "RiftWorld", "spacetime-client-token.txt");

    private static DbConnection? _connection;
    private static RiftWorldAdminIntegration? _admin;
    private static bool _startRequested;
    private static bool _connected;
    private static bool _subscribed;
    private static bool _authorized;
    private static string _identity = "";
    private static string _status = "OFFLINE";
    private static string _lastError = "";
    private static int _revision;
    private static int _settingsRevision;
    private static int _snapshotRevision = -1;
    private static CacheSnapshot _snapshot = new();
    private static Action<string>? _externalLogger;
    private static bool _sharedConnectionMode;

    private static readonly object LogLock = new();
    private static readonly Queue<string> LogQueue = new();

    private sealed class CacheSnapshot
    {
        public WorldAdminSettings? Settings;
        public List<AbilityDefinition> Abilities = new();
        public List<PlayerCharacter> Players = new();
        public List<Monster> Monsters = new();
        public List<RiftInstance> Rifts = new();
        public List<InventoryItem> Inventory = new();
        public List<PlayerAbility> LearnedAbilities = new();
        public List<WorldCommandLog> WorldCommands = new();
        public List<MmoEventLog> MmoEvents = new();
    }

    public static string ServerUri { get; } =
        Environment.GetEnvironmentVariable("RIFTWORLD_SERVER_URI")
        ?? "https://maincloud.spacetimedb.com";

    // Default to local development database
    public static string DatabaseName { get; } =
        Environment.GetEnvironmentVariable("RIFTWORLD_DATABASE")
        ?? "my-spacetime-app-xch90";

    public static string ExpectedAdminIdentity { get; } = NormalizeIdentity(
        Environment.GetEnvironmentVariable("RIFTWORLD_ADMIN_IDENTITY") ?? DefaultAdminIdentity);

    public static bool IsConnected => _connected;
    public static bool IsSubscribed => _subscribed;
    public static bool IsAuthorized => _authorized;
    public static bool CanAdmin => _connected && _subscribed && _authorized;
    public static string Identity => _identity;
    public static string LastError => _lastError;
    public static int Revision => _revision;
    public static int SettingsRevision => _settingsRevision;
    public static DbConnection? Connection => _connection;

    public static string StatusText =>
        !_connected ? _status :
        !_subscribed ? "CONNECTED / SUBSCRIBING" :
        _authorized ? "ONLINE / ADMIN AUTHORIZED" :
        "ONLINE / READ-ONLY (IDENTITY MISMATCH)";

    public static WorldAdminSettings? Settings { get { EnsureSnapshot(); return _snapshot.Settings; } }
    public static IReadOnlyList<AbilityDefinition> Abilities { get { EnsureSnapshot(); return _snapshot.Abilities; } }
    public static IReadOnlyList<PlayerCharacter> Players { get { EnsureSnapshot(); return _snapshot.Players; } }
    public static IReadOnlyList<Monster> Monsters { get { EnsureSnapshot(); return _snapshot.Monsters; } }
    public static IReadOnlyList<RiftInstance> Rifts { get { EnsureSnapshot(); return _snapshot.Rifts; } }
    public static IReadOnlyList<InventoryItem> Inventory { get { EnsureSnapshot(); return _snapshot.Inventory; } }
    public static IReadOnlyList<PlayerAbility> LearnedAbilities { get { EnsureSnapshot(); return _snapshot.LearnedAbilities; } }
    public static IReadOnlyList<WorldCommandLog> WorldCommands { get { EnsureSnapshot(); return _snapshot.WorldCommands; } }
    public static IReadOnlyList<MmoEventLog> MmoEvents { get { EnsureSnapshot(); return _snapshot.MmoEvents; } }

    public static void SetLogger(Action<string>? logger) => _externalLogger = logger;

    public static void LogMessage(string message) => Log(message);

    /// <summary>Tell the editor session that Program.cs owns the one admin connection.</summary>
    public static void UseSharedConnectionMode()
    {
        _sharedConnectionMode = true;
        _startRequested = true;
        _status = "WAITING FOR SHARED GAME3D CONNECTION";
        Log("[CONNECTION HUB] Waiting for RiftWorldAdminGameHost; no second admin connection will be opened.");
    }

    /// <summary>Attach the editor services to the exact DbConnection owned by RiftWorldAdminGameHost.</summary>
    public static void AttachSharedConnection(DbConnection conn, string identity)
    {
        ArgumentNullException.ThrowIfNull(conn);
        bool alreadyAttached = _sharedConnectionMode && ReferenceEquals(_connection, conn);
        _sharedConnectionMode = true;
        _startRequested = true;
        _connection = conn;
        _connected = true;
        _subscribed = false;
        _identity = identity ?? string.Empty;
        _authorized = NormalizeIdentity(_identity) == ExpectedAdminIdentity;
        _status = _authorized ? "CONNECTED / ADMIN" : "CONNECTED / READ ONLY";
        _lastError = "";

        if (!alreadyAttached)
        {
            _admin = new RiftWorldAdminIntegration(conn, Log);
            _admin.RegisterCallbacks();
            RegisterCacheCallbacks(conn);
        }

        Log("[CONNECTION HUB] Editor, WorldPlots and admin services now share the Game3D admin DbConnection. Identity: " + _identity);
        Log(_authorized
            ? "[ADMIN AUTH] Shared connection identity matches the configured admin."
            : "[ADMIN AUTH] Shared connection is connected read-only; configured admin identity does not match.");
    }

    public static void MarkSharedSubscriptionReady(DbConnection conn)
    {
        if (!_sharedConnectionMode || !ReferenceEquals(_connection, conn)) return;
        _connected = true;
        _subscribed = true;
        _status = _authorized ? "ONLINE / ADMIN" : "ONLINE / READ ONLY";
        _lastError = "";
        InvalidateCache();
        Log("[SUBSCRIPTION READY] Shared RiftWorld cache synchronized.");
    }

    public static void MarkSharedSubscriptionError(DbConnection conn, string error)
    {
        if (!_sharedConnectionMode || !ReferenceEquals(_connection, conn)) return;
        _subscribed = false;
        _lastError = error ?? "Unknown subscription error";
        _status = "SUBSCRIPTION ERROR";
        Log("[SUBSCRIPTION ERROR] " + _lastError);
    }

    public static void MarkSharedConnectionFailed(string error)
    {
        if (!_sharedConnectionMode) return;
        _connected = false;
        _subscribed = false;
        _lastError = error ?? "Unknown connection error";
        _status = "CONNECTION ERROR";
        Log("[CONNECTION ERROR] " + _lastError);
    }

    public static void MarkSharedDisconnected(DbConnection conn, string reason)
    {
        if (!_sharedConnectionMode || !ReferenceEquals(_connection, conn)) return;
        _connected = false;
        _subscribed = false;
        _status = "DISCONNECTED";
        _lastError = reason ?? "Connection closed";
        Log("[DISCONNECTED] " + _lastError);
    }

    public static void DetachSharedConnection(DbConnection conn)
    {
        if (!_sharedConnectionMode || !ReferenceEquals(_connection, conn)) return;
        _connection = null;
        _admin = null;
        _connected = false;
        _subscribed = false;
        _authorized = false;
        _identity = "";
        _startRequested = false;
        _sharedConnectionMode = false;
        _status = "OFFLINE";
        Log("[CONNECTION HUB] Shared Game3D admin connection detached.");
    }
    /// <summary>Starts the connection once. Safe to call on every editor frame.</summary>
    public static void Start()
    {
        if (_sharedConnectionMode) return;
        if (_startRequested || _connected) return;
        _startRequested = true;
        _status = "CONNECTING";
        _lastError = "";
        Log($"Connecting to {ServerUri} / {DatabaseName}...");

        try
        {
            var builder = DbConnection.Builder()
                .WithUri(ServerUri)
                .WithDatabaseName(DatabaseName)
                .WithAutomaticReconnect();

            string? token = LoadToken();
            if (!string.IsNullOrWhiteSpace(token))
            {
                builder = builder.WithToken(token);
                Log("Reusing the saved RiftWorld SpacetimeDB client token.");
            }
            else
            {
                Log("No saved client token was found. A new identity may not have admin permissions.");
            }

            _connection = builder
                .OnConnect((conn, identity, newToken) =>
                {
                    SaveToken(newToken);
                    _connection = conn;
                    _connected = true;
                    _identity = identity.ToString();
                    _authorized = NormalizeIdentity(_identity) == ExpectedAdminIdentity;
                    _status = _authorized ? "CONNECTED / ADMIN" : "CONNECTED / READ ONLY";

                    Log("[CONNECTED] Identity: " + _identity);
                    Log(_authorized
                        ? "[ADMIN AUTH] Identity matches the configured server admin."
                        : "[ADMIN AUTH] Identity does not match RIFTWORLD_ADMIN_IDENTITY; admin requests are disabled.");

                    _admin = new RiftWorldAdminIntegration(conn, Log);
                    _admin.RegisterCallbacks();
                    RegisterCacheCallbacks(conn);

                    conn.SubscriptionBuilder()
                        .OnApplied(_ =>
                        {
                            _subscribed = true;
                            _status = _authorized ? "ONLINE / ADMIN" : "ONLINE / READ ONLY";
                            InvalidateCache();
                            Log("[SUBSCRIPTION READY] World cache synchronized.");
                        })
                        .OnError((_, error) =>
                        {
                            _subscribed = false;
                            _lastError = error.Message;
                            _status = "SUBSCRIPTION ERROR";
                            Log("[SUBSCRIPTION ERROR] " + error.Message);
                        })
                        .SubscribeToAllTables();
                    // RIFTWORLD_MAINCLOUD_SCENE_ADMIN_VIEW_SUBSCRIPTION_V1
                    conn.SubscriptionBuilder()
                        .AddQuery(q => q.From.RiftWorldCloudMyPlotSceneChunks())
                        .Subscribe();
                })
                .OnAutomaticReconnect((conn, identity, newToken) =>
                {
                    SaveToken(newToken);
                    _connection = conn;
                    _connected = true;
                    _identity = identity.ToString();
                    _authorized = NormalizeIdentity(_identity) == ExpectedAdminIdentity;
                    Log("[RECONNECTED] SpacetimeDB connection restored.");
                })
                .OnConnectError((error, next) =>
                {
                    _connected = false;
                    _subscribed = false;
                    _lastError = error.Message;
                    _status = "CONNECTION ERROR";
                    Log("[CONNECTION ERROR] " + error.Message);
                    if (next is { } retry) Log($"Retry {retry.Attempt} in {retry.Delay}.");
                })
                .OnDisconnect((conn, error, next) =>
                {
                    _connected = false;
                    _subscribed = false;
                    _status = "DISCONNECTED";
                    Log("[DISCONNECTED] " + (error?.Message ?? "Connection closed"));
                })
                .Build();
        }
        catch (Exception ex)
        {
            _startRequested = false;
            _lastError = ex.Message;
            _status = "START FAILED";
            Log("[START FAILED] " + ex.Message);
        }
    }

    /// <summary>Process WebSocket traffic and reducer/table callbacks; call from the engine thread.</summary>
    public static void FrameTick()
    {
        if (_sharedConnectionMode) return;
        if (_connection is null) return;
        try { _connection.FrameTick(); }
        catch (Exception ex)
        {
            _lastError = ex.Message;
            _status = "FRAME TICK ERROR";
            Log("[FRAME TICK ERROR] " + ex.Message);
        }
    }

    public static void RetryConnection()
    {
        if (_sharedConnectionMode)
        {
            Log("The shared Game3D admin connection is managed by RiftWorldAdminGameHost and reconnects automatically. Relaunch Game3D to force a fresh connection.");
            return;
        }
        if (_connected)
        {
            Log("Already connected. Automatic reconnect is enabled.");
            return;
        }
        try { _connection?.Disconnect(); } catch { }
        _connection = null;
        _admin = null;
        _connected = _subscribed = _authorized = false;
        _startRequested = false;
        Start();
    }

    public static void InitializeAdminEditor() => ReportCommand(RiftWorldCommandBus.Dispatch(new AdminInitializeEditorCommand()));
    public static void PrintDashboard() => WithAdmin(a => a.PrintDashboard());
    public static void ApplyWorldRules(uint waves, bool bosses, bool respawn, uint damagePercent) =>
        ReportCommand(RiftWorldCommandBus.Dispatch(new AdminApplyWorldRulesCommand(waves, bosses, respawn, damagePercent)));
    public static void ToggleBossSpawning()
    {
        if (Settings is not { } s) { Log("Cannot toggle bosses: WorldAdminSettings row 1 is missing."); return; }
        ApplyWorldRules(s.WaveSpawnCount, !s.BossesEnabled, s.RespawnEnabled, s.AbilityDamageMultiplierPercent);
    }
    public static void ToggleRespawnWaves()
    {
        if (Settings is not { } s) { Log("Cannot toggle respawn: WorldAdminSettings row 1 is missing."); return; }
        ApplyWorldRules(s.WaveSpawnCount, s.BossesEnabled, !s.RespawnEnabled, s.AbilityDamageMultiplierPercent);
    }
    public static void SpawnExtraWave() => ReportCommand(RiftWorldCommandBus.Dispatch(new AdminSpawnExtraWaveCommand()));
    public static void SetAbilityEnabled(string code, bool enabled) =>
        ReportCommand(RiftWorldCommandBus.Dispatch(new AdminSetAbilityEnabledCommand(code, enabled)));
    public static void ToggleAbility(string code)
    {
        var ability = Abilities.FirstOrDefault(a => string.Equals(a.Code, code, StringComparison.OrdinalIgnoreCase));
        if (ability is null) { Log("Ability '" + code + "' was not found in the subscribed cache."); return; }
        SetAbilityEnabled(ability.Code, !ability.Enabled);
    }
    public static void LearnAbility(string code) =>
        ReportCommand(RiftWorldCommandBus.Dispatch(new AdminLearnAbilityCommand(code)));
    public static void CastAbility(string code, ulong monsterId) =>
        ReportCommand(RiftWorldCommandBus.Dispatch(new AdminCastAbilityCommand(code, monsterId)));
    public static void CastAbilityAtFirstAliveMonster(string code)
    {
        Monster? target = Monsters.FirstOrDefault(m => m.IsAlive);
        if (target is null) { Log("No living monster is currently present in the subscribed cache."); return; }
        CastAbility(code, target.Id);
    }
    public static void EditRow(string table, string key, string changes) =>
        ReportCommand(RiftWorldCommandBus.Dispatch(new AdminEditRowCommand(table, key, changes)));
    public static void DeleteRow(string table, string key) =>
        ReportCommand(RiftWorldCommandBus.Dispatch(new AdminDeleteRowCommand(table, key)));

    private static void ReportCommand(RiftWorldCommandResult result)
    {
        if (!result.Accepted) Log("[COMMAND BLOCKED] " + result.Route + ": " + result.Message);
    }
    public static string[] RecentLogs(int maximum = 10)
    {
        lock (LogLock) return LogQueue.Reverse().Take(Math.Clamp(maximum, 0, 100)).ToArray();
    }

    private static void WithAdmin(Action<RiftWorldAdminIntegration> action)
    {
        if (!CanAdmin || _admin is null)
        {
            Log("[ADMIN BLOCKED] Wait for a synchronized connection with the configured admin identity.");
            return;
        }
        try { action(_admin); }
        catch (Exception ex) { Log("[ADMIN ERROR] " + ex.Message); }
    }

    private static void RegisterCacheCallbacks(DbConnection conn)
    {
        void Changed() => InvalidateCache();
        conn.Db.WorldAdminSettings.OnInsert += (_, _) => { _settingsRevision++; Changed(); };
        conn.Db.WorldAdminSettings.OnUpdate += (_, _, _) => { _settingsRevision++; Changed(); };
        conn.Db.WorldAdminSettings.OnDelete += (_, _) => { _settingsRevision++; Changed(); };

        conn.Db.AbilityDefinition.OnInsert += (_, _) => Changed();
        conn.Db.AbilityDefinition.OnUpdate += (_, _, _) => Changed();
        conn.Db.AbilityDefinition.OnDelete += (_, _) => Changed();
        conn.Db.PlayerCharacter.OnInsert += (_, _) => Changed();
        conn.Db.PlayerCharacter.OnUpdate += (_, _, _) => Changed();
        conn.Db.PlayerCharacter.OnDelete += (_, _) => Changed();
        conn.Db.Monster.OnInsert += (_, _) => Changed();
        conn.Db.Monster.OnUpdate += (_, _, _) => Changed();
        conn.Db.Monster.OnDelete += (_, _) => Changed();
        conn.Db.RiftInstance.OnInsert += (_, _) => Changed();
        conn.Db.RiftInstance.OnUpdate += (_, _, _) => Changed();
        conn.Db.RiftInstance.OnDelete += (_, _) => Changed();
        conn.Db.InventoryItem.OnInsert += (_, _) => Changed();
        conn.Db.InventoryItem.OnUpdate += (_, _, _) => Changed();
        conn.Db.InventoryItem.OnDelete += (_, _) => Changed();
        conn.Db.PlayerAbility.OnInsert += (_, _) => Changed();
        conn.Db.PlayerAbility.OnUpdate += (_, _, _) => Changed();
        conn.Db.PlayerAbility.OnDelete += (_, _) => Changed();
        conn.Db.WorldCommandLog.OnInsert += (_, _) => Changed();
        conn.Db.MmoEventLog.OnInsert += (_, _) => Changed();
    }

    private static void EnsureSnapshot()
    {
        var conn = _connection;
        if (!_subscribed || conn is null || _snapshotRevision == _revision) return;

        try
        {
            _snapshot = new CacheSnapshot
            {
                Settings = conn.Db.WorldAdminSettings.Id.Find(1),
                Abilities = conn.Db.AbilityDefinition.Iter().OrderBy(a => a.Code).ToList(),
                Players = conn.Db.PlayerCharacter.Iter().OrderBy(p => p.Name).ToList(),
                Monsters = conn.Db.Monster.Iter().OrderBy(m => m.Id).ToList(),
                Rifts = conn.Db.RiftInstance.Iter().OrderBy(r => r.Id).ToList(),
                Inventory = conn.Db.InventoryItem.Iter().OrderBy(i => i.Id).ToList(),
                LearnedAbilities = conn.Db.PlayerAbility.Iter().OrderBy(a => a.Id).ToList(),
                WorldCommands = conn.Db.WorldCommandLog.Iter().OrderByDescending(e => e.Id).Take(40).ToList(),
                MmoEvents = conn.Db.MmoEventLog.Iter().OrderByDescending(e => e.Id).Take(40).ToList()
            };
            _snapshotRevision = _revision;
        }
        catch (Exception ex)
        {
            _lastError = ex.Message;
            Log("[CACHE READ ERROR] " + ex.Message);
        }
    }

    private static void InvalidateCache() => _revision++;

    private static string? LoadToken()
    {
        try { return File.Exists(TokenPath) ? File.ReadAllText(TokenPath).Trim() : null; }
        catch (Exception ex) { Log("Could not read the saved client token: " + ex.Message); return null; }
    }

    private static void SaveToken(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(TokenPath)!);
            File.WriteAllText(TokenPath, token);
        }
        catch (Exception ex) { Log("Could not save the client token: " + ex.Message); }
    }

    private static string NormalizeIdentity(string value) =>
        new string((value ?? "").Where(Uri.IsHexDigit).ToArray()).ToLowerInvariant();

    private static void Log(string message)
    {
        lock (LogLock)
        {
            LogQueue.Enqueue($"[{DateTime.Now:HH:mm:ss}] {message}");
            while (LogQueue.Count > 100) LogQueue.Dequeue();
        }
        try { _externalLogger?.Invoke(message); } catch { }
    }
}

