#nullable enable
using System;
using System.Collections.Concurrent;
using System.Threading;
using SpacetimeDB;
using SpacetimeDB.Types;

// HOST APPLICATION FILE ONLY.
// Compile this into the Game3D host/application project that owns the existing
// SpacetimeDB DbConnection and generated module bindings. Do NOT compile this
// file as a SharpEngine editor script: editor scripts should not reference SDK types.

/// <summary>
/// Additive admin integration for the existing RiftWorldLiveClient.
/// Uses the existing DbConnection and SubscribeToAllTables subscription.
/// Core PlayerCharacter, Monster, RiftInstance, InventoryItem and MmoEventLog
/// callbacks remain in Program.cs and are deliberately NOT registered again.
/// </summary>
public sealed class RiftWorldAdminIntegration
{
    private readonly DbConnection _connection;
    private readonly Action<string> _log;
    private bool _callbacksRegistered;

    public RiftWorldAdminIntegration(DbConnection connection, Action<string>? logger = null)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _log = logger ?? Console.WriteLine;
    }

    /// <summary>Register only admin-specific row and reducer callbacks; call once after connect.</summary>
    public void RegisterCallbacks()
    {
        if (_callbacksRegistered)
            return;

        _callbacksRegistered = true;

        _connection.Db.WorldAdminSettings.OnInsert += (_, row) =>
            _log($"[ADMIN SETTINGS +] waves={row.WaveSpawnCount}, bosses={row.BossesEnabled}, respawn={row.RespawnEnabled}, ability damage={row.AbilityDamageMultiplierPercent}%");
        _connection.Db.WorldAdminSettings.OnUpdate += (_, oldRow, newRow) =>
            _log($"[ADMIN SETTINGS ~] waves={newRow.WaveSpawnCount}, bosses={newRow.BossesEnabled}, respawn={newRow.RespawnEnabled}, ability damage={newRow.AbilityDamageMultiplierPercent}%");

        _connection.Db.AbilityDefinition.OnInsert += (_, row) =>
            _log($"[ABILITY +] {row.Code} - {row.Name}, power={row.Power}, enabled={row.Enabled}");
        _connection.Db.AbilityDefinition.OnUpdate += (_, oldRow, newRow) =>
            _log($"[ABILITY ~] {newRow.Code}: enabled {oldRow.Enabled}->{newRow.Enabled}");

        _connection.Db.PlayerAbility.OnInsert += (_, row) =>
            _log($"[ABILITY LEARNED] {row.AbilityCode} by {row.Owner}, rank={row.Rank}");

        _connection.Db.WorldCommandLog.OnInsert += (_, row) =>
            _log($"[ADMIN EVENT] {row.Kind}: {row.Message}");

        _connection.Reducers.OnAdminSetWorldRules += (ctx, waveSpawnCount, bossesEnabled, respawnEnabled, damageMultiplierPercent) =>
            LogReducerResult("AdminSetWorldRules", ctx);
        _connection.Reducers.OnAdminSetAbilityEnabled += (ctx, abilityCode, enabled) =>
            LogReducerResult("AdminSetAbilityEnabled", ctx);
        _connection.Reducers.OnAdminSpawnExtraWave += ctx =>
            LogReducerResult("AdminSpawnExtraWave", ctx);
        _connection.Reducers.OnLearnAbility += (ctx, abilityCode) =>
            LogReducerResult("LearnAbility", ctx);
        _connection.Reducers.OnEnterWorld += (ctx, name, className) =>
            LogReducerResult("EnterWorld", ctx);        _connection.Reducers.OnCastAbility += (ctx, abilityCode, monsterId) =>
            LogReducerResult("CastAbility", ctx);

        _log("RiftWorld admin callbacks attached to the existing client connection.");
    }

    /// <summary>Read the local client cache. All tables arrive through Program's SubscribeToAllTables().</summary>
    public void PrintDashboard()
    {
        _log("========== RIFTWORLD ADMIN DASHBOARD ==========");

        if (_connection.Db.WorldAdminSettings.Id.Find(1) is { } settings)
            _log($"WORLD: waves={settings.WaveSpawnCount}; bosses={settings.BossesEnabled}; respawn={settings.RespawnEnabled}; ability damage={settings.AbilityDamageMultiplierPercent}%");
        else
            _log("WORLD: admin settings row 1 not found. Verify that InitializeAdminEditor ran and its tables were published.");

        _log($"PLAYERS: {_connection.Db.PlayerCharacter.Count}");
        foreach (var player in _connection.Db.PlayerCharacter.Iter())
            _log($"  {player.Name} [{player.ClassName}] Lv {player.Level} HP {player.Health}/{player.MaxHealth} Gold {player.Gold}");

        _log($"MONSTERS: {_connection.Db.Monster.Count}");
        foreach (var monster in _connection.Db.Monster.Iter())
            _log($"  #{monster.Id} {monster.Name} Rift={monster.RiftId} HP={monster.Health}/{monster.MaxHealth} Alive={monster.IsAlive} Boss={monster.IsBoss}");

        _log($"RIFTS: {_connection.Db.RiftInstance.Count}");
        foreach (var rift in _connection.Db.RiftInstance.Iter())
            _log($"  #{rift.Id} {rift.Name} Active={rift.IsActive} Position=({rift.X},{rift.Y})");

        _log("ABILITIES:");
        foreach (var ability in _connection.Db.AbilityDefinition.Iter())
            _log($"  {ability.Code}: {ability.Name}, Power={ability.Power}, RequiredLevel={ability.RequiredLevel}, Enabled={ability.Enabled}, Healing={ability.IsHealing}");

        _log($"LEARNED ABILITIES: {_connection.Db.PlayerAbility.Count}");
        foreach (var learned in _connection.Db.PlayerAbility.Iter())
            _log($"  {learned.Owner}: {learned.AbilityCode} rank {learned.Rank}");

        _log($"INVENTORY ROWS: {_connection.Db.InventoryItem.Count}");
        _log("================================================");
    }

    // ------------------------- ADMIN COMMANDS -------------------------

    public void SetWorldRules(uint waveSpawnCount, bool bossesEnabled, bool respawnEnabled, uint abilityDamageMultiplierPercent)
    {
        Execute("AdminSetWorldRules", () =>
            _connection.Reducers.AdminSetWorldRules(waveSpawnCount, bossesEnabled, respawnEnabled, abilityDamageMultiplierPercent));
    }

    public void ToggleBossSpawning()
    {
        if (_connection.Db.WorldAdminSettings.Id.Find(1) is not { } settings)
        {
            _log("Cannot toggle bosses: WorldAdminSettings row 1 is missing.");
            return;
        }

        SetWorldRules(settings.WaveSpawnCount, !settings.BossesEnabled, settings.RespawnEnabled, settings.AbilityDamageMultiplierPercent);
    }

    public void ToggleRespawnWaves()
    {
        if (_connection.Db.WorldAdminSettings.Id.Find(1) is not { } settings)
        {
            _log("Cannot toggle respawn: WorldAdminSettings row 1 is missing.");
            return;
        }

        SetWorldRules(settings.WaveSpawnCount, settings.BossesEnabled, !settings.RespawnEnabled, settings.AbilityDamageMultiplierPercent);
    }

    public void SetAbilityEnabled(string abilityCode, bool enabled)
    {
        if (string.IsNullOrWhiteSpace(abilityCode))
            throw new ArgumentException("Ability code is required.", nameof(abilityCode));

        Execute("AdminSetAbilityEnabled", () =>
            _connection.Reducers.AdminSetAbilityEnabled(abilityCode, enabled));
    }

    public void ToggleAbility(string abilityCode)
    {
        foreach (var ability in _connection.Db.AbilityDefinition.Iter())
        {
            if (string.Equals(ability.Code, abilityCode, StringComparison.OrdinalIgnoreCase))
            {
                SetAbilityEnabled(ability.Code, !ability.Enabled);
                return;
            }
        }

        _log($"Ability '{abilityCode}' was not found in the subscribed client cache.");
    }

    public void SpawnExtraWave()
    {
        Execute("AdminSpawnExtraWave", () => _connection.Reducers.AdminSpawnExtraWave());
    }

    // ------------------------- PLAYER ABILITIES -------------------------

    public void EnterWorld(string name, string className)
    {
        string safeName = string.IsNullOrWhiteSpace(name) ? string.Empty : name.Trim();
        string safeClassName = string.IsNullOrWhiteSpace(className) ? string.Empty : className.Trim();
        if (safeName.Length < 1 || safeName.Length > 32)
            throw new ArgumentException("Player name must contain 1-32 characters.", nameof(name));
        if (safeClassName.Length < 1 || safeClassName.Length > 32)
            throw new ArgumentException("Class name must contain 1-32 characters.", nameof(className));

        Execute("EnterWorld", () => _connection.Reducers.EnterWorld(safeName, safeClassName));
    }
    public void LearnAbility(string abilityCode)
    {
        if (string.IsNullOrWhiteSpace(abilityCode))
            throw new ArgumentException("Ability code is required.", nameof(abilityCode));

        Execute("LearnAbility", () => _connection.Reducers.LearnAbility(abilityCode));
    }

    public void CastAbility(string abilityCode, ulong monsterId)
    {
        if (string.IsNullOrWhiteSpace(abilityCode))
            throw new ArgumentException("Ability code is required.", nameof(abilityCode));

        Execute("CastAbility", () => _connection.Reducers.CastAbility(abilityCode, monsterId));
    }

    public void CastAbilityAtFirstAliveMonster(string abilityCode)
    {
        ulong? targetId = null;
        foreach (var monster in _connection.Db.Monster.Iter())
        {
            if (monster.IsAlive && (targetId is null || monster.Id < targetId.Value))
                targetId = monster.Id;
        }

        if (targetId is null)
        {
            _log("No living monster is currently present in the subscribed cache.");
            return;
        }

        CastAbility(abilityCode, targetId.Value);
    }

    // Preserved exactly as supplied. Check the server reducer's semantics before using ID 0.
    public void CastMend() => CastAbility("mend", 0UL);

    /// <summary>Returns only abilities learned by the identity on this existing connection.</summary>
    public IReadOnlyList<ActionBarAbilityInfo> GetLearnedAbilities()
    {
        string? currentIdentity = _connection.Identity?.ToString();
        if (string.IsNullOrWhiteSpace(currentIdentity))
            return Array.Empty<ActionBarAbilityInfo>();

        var result = new List<ActionBarAbilityInfo>();
        foreach (var learned in _connection.Db.PlayerAbility.Iter())
        {
            if (!string.Equals(learned.Owner.ToString(), currentIdentity, StringComparison.OrdinalIgnoreCase))
                continue;

            var definition = _connection.Db.AbilityDefinition.Iter().FirstOrDefault(a =>
                string.Equals(a.Code, learned.AbilityCode, StringComparison.OrdinalIgnoreCase));

            result.Add(definition is null
                ? new ActionBarAbilityInfo(learned.AbilityCode, learned.AbilityCode, false, true)
                : new ActionBarAbilityInfo(definition.Code, definition.Name, definition.IsHealing, definition.Enabled));
        }

        return result
            .GroupBy(a => a.AbilityCode, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .OrderBy(a => a.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    /// <summary>Uses the existing CastAbility reducer. Healing skills target the player; attacks target the first living monster.</summary>
    public void UseActionBarAbility(string abilityCode)
    {
        if (string.IsNullOrWhiteSpace(abilityCode))
        {
            _log("[ACTION BAR] No ability is assigned to this slot.");
            return;
        }

        var ability = GetLearnedAbilities().FirstOrDefault(a =>
            string.Equals(a.AbilityCode, abilityCode, StringComparison.OrdinalIgnoreCase));
        if (ability is null)
        {
            _log("[ACTION BAR] Ability '" + abilityCode + "' has not been learned by this player.");
            return;
        }
        if (!ability.Enabled)
        {
            _log("[ACTION BAR] Ability '" + abilityCode + "' is disabled on the server.");
            return;
        }

        if (ability.IsHealing)
            Execute("CastAbility", () => _connection.Reducers.CastAbility(ability.AbilityCode, 0UL));
        else
            CastAbilityAtFirstAliveMonster(ability.AbilityCode);
    }
    private void LogReducerResult(string reducerName, ReducerEventContext ctx)
    {
        if (ctx.Event.Status is Status.Committed)
            _log($"[COMMITTED] {reducerName}");
        else if (ctx.Event.Status is Status.Failed(var reason))
            _log($"[REJECTED] {reducerName}: {reason}");
        else if (ctx.Event.Status is Status.UnknownResult)
            _log($"[UNKNOWN RESULT] {reducerName}: connection ended before confirmation; do not blindly retry.");
    }

    private void Execute(string reducerName, Action action)
    {
        try
        {
            action();
            _log($"{reducerName} request sent. Watch callbacks for the committed result.");
        }
        catch (Exception ex)
        {
            _log($"{reducerName} could not be sent: {ex.Message}");
        }
    }
}


/// <summary>
/// Additive runtime adapter between the host application's existing SpacetimeDB
/// connection and SharpEngine scripts. It does not create, disconnect, or dispose
/// the DbConnection and does not create a second subscription.
/// </summary>
public sealed class RiftWorldAdminRuntime : IRiftWorldAdminCommandSink, IDisposable
{
    private const int MaxQueuedCommands = 256;
    private const int MaxQueuedLogs = 512;

    private readonly DbConnection _connection;
    private readonly RiftWorldAdminIntegration _integration;
    private readonly Action<string> _output;
    private readonly bool _driveConnectionFrameTick;
    private readonly ConcurrentQueue<RiftWorldAdminCommand> _commands = new();
    private readonly ConcurrentQueue<string> _logs = new();

    private int _pendingCommands;
    private int _pendingLogs;
    private int _droppedLogs;
    private int _disposed;
    private int _registrationState; // 0 = not started, 1 = registering, 2 = ready

    public bool IsDisposed => Volatile.Read(ref _disposed) != 0;

    /// <param name="existingConnection">The SAME live connection already used by Program.cs.</param>
    /// <param name="output">Optional host log sink.</param>
    /// <param name="driveConnectionFrameTick">
    /// Set true ONLY when no other part of the host/game loop calls connection.FrameTick().
    /// If Program.cs already advances the connection, leave this false to avoid double ticking.
    /// </param>
    public RiftWorldAdminRuntime(
        DbConnection existingConnection,
        Action<string>? output = null,
        bool driveConnectionFrameTick = false)
    {
        _connection = existingConnection ?? throw new ArgumentNullException(nameof(existingConnection));
        _output = output ?? Console.WriteLine;
        _driveConnectionFrameTick = driveConnectionFrameTick;
        _integration = new RiftWorldAdminIntegration(_connection, EnqueueLog);
    }

    /// <summary>Call once after the existing connection is live and before/with the existing subscription setup.</summary>
    public void RegisterCallbacks()
    {
        ThrowIfDisposed();
        if (Interlocked.CompareExchange(ref _registrationState, 1, 0) != 0)
            return;

        // Preserve idempotence. If partial registration throws, don't blindly repeat it.
        _integration.RegisterCallbacks();
        Volatile.Write(ref _registrationState, 2);
        EnqueueLog("RiftWorld admin runtime is ready.");
    }

    public IReadOnlyList<ActionBarAbilityInfo> GetLearnedAbilities() => _integration.GetLearnedAbilities();

    public bool Enqueue(RiftWorldAdminCommand command)
    {
        if (IsDisposed || Volatile.Read(ref _registrationState) != 2)
            return false;

        if (Interlocked.Increment(ref _pendingCommands) > MaxQueuedCommands)
        {
            Interlocked.Decrement(ref _pendingCommands);
            EnqueueLog("[ADMIN QUEUE FULL] Command rejected; queue capacity reached.");
            return false;
        }

        _commands.Enqueue(command);
        return true;
    }

    /// <summary>
    /// Call once per game frame from the custom engine's main thread. If configured,
    /// this also calls SpacetimeDB FrameTick exactly once here. Otherwise Program.cs
    /// must continue its existing FrameTick call.
    /// </summary>
    public void Pump(int maxCommands = 8, int maxLogs = 64)
    {
        if (IsDisposed || Volatile.Read(ref _registrationState) != 2)
            return;

        if (_driveConnectionFrameTick)
            _connection.FrameTick();

        if (maxCommands < 0) maxCommands = 0;
        if (maxLogs < 0) maxLogs = 0;

        for (int i = 0; i < maxCommands; i++)
        {
            if (!_commands.TryDequeue(out RiftWorldAdminCommand command))
                break;

            Interlocked.Decrement(ref _pendingCommands);
            try
            {
                Dispatch(command);
            }
            catch (Exception ex)
            {
                EnqueueLog("[ADMIN DISPATCH ERROR] " + ex.Message);
            }
        }

        for (int i = 0; i < maxLogs; i++)
        {
            if (!_logs.TryDequeue(out string? message))
                break;

            Interlocked.Decrement(ref _pendingLogs);
            try { _output(message); }
            catch { /* Never allow logging to break the engine frame. */ }
        }

        int dropped = Interlocked.Exchange(ref _droppedLogs, 0);
        if (dropped > 0)
        {
            try { _output("[ADMIN LOG] Dropped " + dropped + " messages because the log queue was full."); }
            catch { }
        }
    }

    private void Dispatch(RiftWorldAdminCommand command)
    {
        switch (command)
        {
            case SetWorldRulesAction action:
                _integration.SetWorldRules(action.WaveSpawnCount, action.BossesEnabled,
                    action.RespawnEnabled, action.AbilityDamageMultiplierPercent);
                break;
            case ToggleBossSpawningAction:
                _integration.ToggleBossSpawning();
                break;
            case ToggleRespawnWavesAction:
                _integration.ToggleRespawnWaves();
                break;
            case SetAbilityEnabledAction action:
                _integration.SetAbilityEnabled(action.AbilityCode, action.Enabled);
                break;
            case ToggleAbilityAction action:
                _integration.ToggleAbility(action.AbilityCode);
                break;
            case SpawnExtraWaveAction:
                _integration.SpawnExtraWave();
                break;
            case LearnAbilityAction action:
                _integration.LearnAbility(action.AbilityCode);
                break;
            case UseActionBarAbilityAction action:
                _integration.UseActionBarAbility(action.AbilityCode);
                break;
            case CastAbilityAction action:
                _integration.CastAbility(action.AbilityCode, action.MonsterId);
                break;
            case EnterWorldAction action:
                _integration.EnterWorld(action.Name, action.ClassName);
                break;            case PrintAdminDashboardAction:
                _integration.PrintDashboard();
                break;
            default:
                EnqueueLog("[ADMIN ERROR] Default/uninitialized union command received.");
                break;
        }
    }

    private void EnqueueLog(string message)
    {
        if (IsDisposed)
            return;

        if (Interlocked.Increment(ref _pendingLogs) > MaxQueuedLogs)
        {
            Interlocked.Decrement(ref _pendingLogs);
            Interlocked.Increment(ref _droppedLogs);
            return;
        }

        _logs.Enqueue(message);
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;

        RiftWorldAdminServiceRegistry.Uninstall(this);
        while (_commands.TryDequeue(out _)) { }
        while (_logs.TryDequeue(out _)) { }
        Interlocked.Exchange(ref _pendingCommands, 0);
        Interlocked.Exchange(ref _pendingLogs, 0);

        // Deliberately does NOT dispose or disconnect _connection. Program.cs owns it.
        // Event callbacks already attached by RiftWorldAdminIntegration become no-ops
        // because EnqueueLog checks IsDisposed. Do not recreate this runtime on every scene.
    }

    private void ThrowIfDisposed()
    {
        if (IsDisposed)
            throw new ObjectDisposedException(nameof(RiftWorldAdminRuntime));
    }
}
