using SpacetimeDB;
using SpacetimeDB.Types;

namespace Game3D;

/// <summary>
/// Admin reducer adapter ported from the recovered RiftWorldLiveClient integration.
/// It deliberately consumes the DbConnection owned by RiftWorldAdminSession, so all
/// editor controls use one connection and the existing SubscribeToAllTables cache.
/// </summary>
public sealed class RiftWorldAdminIntegration
{
    private readonly DbConnection _connection;
    private readonly Action<string> _log;
    private bool _callbacksRegistered;

    public RiftWorldAdminIntegration(DbConnection connection, Action<string> logger)
    {
        _connection = connection ?? throw new ArgumentNullException(nameof(connection));
        _log = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public void RegisterCallbacks()
    {
        if (_callbacksRegistered) return;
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

        _connection.Reducers.OnInitializeAdminEditor += ctx => LogReducerResult("InitializeAdminEditor", ctx);
        _connection.Reducers.OnAdminSetWorldRules += (ctx, _, _, _, _) => LogReducerResult("AdminSetWorldRules", ctx);
        _connection.Reducers.OnAdminSetAbilityEnabled += (ctx, _, _) => LogReducerResult("AdminSetAbilityEnabled", ctx);
        _connection.Reducers.OnAdminSpawnExtraWave += ctx => LogReducerResult("AdminSpawnExtraWave", ctx);
        _connection.Reducers.OnAdminEditRow += (ctx, _, _, _) => LogReducerResult("AdminEditRow", ctx);
        _connection.Reducers.OnAdminDeleteRow += (ctx, _, _) => LogReducerResult("AdminDeleteRow", ctx);
        _connection.Reducers.OnLearnAbility += (ctx, _) => LogReducerResult("LearnAbility", ctx);
        _connection.Reducers.OnCastAbility += (ctx, _, _) => LogReducerResult("CastAbility", ctx);
        // RIFTWORLD_PLOT_REDUCER_DIAGNOSTICS_V1
        _connection.Reducers.OnCreateWorldPlot += (ctx, _, _, _, _, _, _, _, _, _, _) => LogReducerResult("CreateWorldPlot", ctx);
        _connection.Reducers.OnPurchaseWorldPlot += (ctx, _) => LogReducerResult("PurchaseWorldPlot", ctx);
        _connection.Reducers.OnAdminSetWorldPlot += (ctx, _, _, _, _) => LogReducerResult("AdminSetWorldPlot", ctx);
        _connection.Reducers.OnUpsertWorldPlotObject += (ctx, _, _, _, _, _, _, _, _, _, _, _, _, _, _) => LogReducerResult("UpsertWorldPlotObject", ctx);
        _connection.Reducers.OnDeleteWorldPlotObject += (ctx, _, _, _) => LogReducerResult("DeleteWorldPlotObject", ctx);
        _connection.Reducers.OnSeedWorldPlotAdmin += (ctx, _) => LogReducerResult("SeedWorldPlotAdmin", ctx);

        _log("RiftWorld admin callbacks attached to the SharpEngine connection.");
    }

    public void InitializeAdminEditor() => Execute(
        "InitializeAdminEditor", () => _connection.Reducers.InitializeAdminEditor());

    public void PrintDashboard()
    {
        _log("========== RIFTWORLD ADMIN DASHBOARD ==========");
        if (_connection.Db.WorldAdminSettings.Id.Find(1) is { } settings)
            _log($"WORLD: waves={settings.WaveSpawnCount}; bosses={settings.BossesEnabled}; respawn={settings.RespawnEnabled}; ability damage={settings.AbilityDamageMultiplierPercent}%");
        else
            _log("WORLD: settings row 1 is missing. Use Initialize Admin Editor first.");

        _log($"PLAYERS: {_connection.Db.PlayerCharacter.Count}");
        _log($"MONSTERS: {_connection.Db.Monster.Count}");
        _log($"RIFTS: {_connection.Db.RiftInstance.Count}");
        _log($"ABILITIES: {_connection.Db.AbilityDefinition.Count}");
        _log($"LEARNED ABILITIES: {_connection.Db.PlayerAbility.Count}");
        _log($"INVENTORY ROWS: {_connection.Db.InventoryItem.Count}");
        _log("================================================");
    }

    public void SetWorldRules(uint waveSpawnCount, bool bossesEnabled, bool respawnEnabled, uint damageMultiplierPercent) =>
        Execute("AdminSetWorldRules", () => _connection.Reducers.AdminSetWorldRules(
            waveSpawnCount, bossesEnabled, respawnEnabled, damageMultiplierPercent));

    public void ToggleBossSpawning()
    {
        if (_connection.Db.WorldAdminSettings.Id.Find(1) is not { } s)
        {
            _log("Cannot toggle bosses: WorldAdminSettings row 1 is missing.");
            return;
        }
        SetWorldRules(s.WaveSpawnCount, !s.BossesEnabled, s.RespawnEnabled, s.AbilityDamageMultiplierPercent);
    }

    public void ToggleRespawnWaves()
    {
        if (_connection.Db.WorldAdminSettings.Id.Find(1) is not { } s)
        {
            _log("Cannot toggle respawn: WorldAdminSettings row 1 is missing.");
            return;
        }
        SetWorldRules(s.WaveSpawnCount, s.BossesEnabled, !s.RespawnEnabled, s.AbilityDamageMultiplierPercent);
    }

    public void SetAbilityEnabled(string abilityCode, bool enabled)
    {
        RequireText(abilityCode, nameof(abilityCode));
        Execute("AdminSetAbilityEnabled", () => _connection.Reducers.AdminSetAbilityEnabled(abilityCode, enabled));
    }

    public void ToggleAbility(string abilityCode)
    {
        var ability = _connection.Db.AbilityDefinition.Iter().FirstOrDefault(a =>
            string.Equals(a.Code, abilityCode, StringComparison.OrdinalIgnoreCase));
        if (ability is null || string.IsNullOrWhiteSpace(ability.Code))
        {
            _log($"Ability '{abilityCode}' was not found in the subscribed cache.");
            return;
        }
        SetAbilityEnabled(ability.Code, !ability.Enabled);
    }

    public void SpawnExtraWave() => Execute(
        "AdminSpawnExtraWave", () => _connection.Reducers.AdminSpawnExtraWave());

    public void EditRow(string table, string key, string changes)
    {
        RequireText(table, nameof(table));
        RequireText(key, nameof(key));
        RequireText(changes, nameof(changes));
        Execute("AdminEditRow", () => _connection.Reducers.AdminEditRow(table, key, changes));
    }

    public void DeleteRow(string table, string key)
    {
        RequireText(table, nameof(table));
        RequireText(key, nameof(key));
        Execute("AdminDeleteRow", () => _connection.Reducers.AdminDeleteRow(table, key));
    }

    public void LearnAbility(string abilityCode)
    {
        RequireText(abilityCode, nameof(abilityCode));
        Execute("LearnAbility", () => _connection.Reducers.LearnAbility(abilityCode));
    }

    public void CastAbility(string abilityCode, ulong monsterId)
    {
        RequireText(abilityCode, nameof(abilityCode));
        Execute("CastAbility", () => _connection.Reducers.CastAbility(abilityCode, monsterId));
    }

    public void CastAbilityAtFirstAliveMonster(string abilityCode)
    {
        ulong? targetId = null;
        foreach (var monster in _connection.Db.Monster.Iter())
            if (monster.IsAlive && (targetId is null || monster.Id < targetId.Value))
                targetId = monster.Id;

        if (targetId is null)
        {
            _log("No living monster is currently present in the subscribed cache.");
            return;
        }
        CastAbility(abilityCode, targetId.Value);
    }

    private void LogReducerResult(string name, ReducerEventContext ctx)
    {
        if (ctx.Event.Status is Status.Committed)
            _log($"[COMMITTED] {name}");
        else if (ctx.Event.Status is Status.Failed(var reason))
            _log($"[REJECTED] {name}: {reason}");
        else if (ctx.Event.Status is Status.UnknownResult)
            _log($"[UNKNOWN RESULT] {name}: connection ended before confirmation; inspect the dashboard before retrying.");
    }

    private void Execute(string name, Action action)
    {
        try
        {
            action();
            _log($"{name} request sent. Waiting for reducer result...");
        }
        catch (Exception ex)
        {
            _log($"{name} could not be sent: {ex.Message}");
        }
    }

    private static void RequireText(string value, string parameter)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("A non-empty value is required.", parameter);
    }
}
