#nullable enable
using System;

// SHARED ENGINE API FILE.
// Compile this into SharpEngine.Graphics3D, which Game3D references and ScriptManager uses
// as its Component assembly. It has NO SpacetimeDB
// dependency, so test.cs can compile without SpacetimeDB.ClientSDK.

public sealed record class SetWorldRulesAction(
    uint WaveSpawnCount,
    bool BossesEnabled,
    bool RespawnEnabled,
    uint AbilityDamageMultiplierPercent);

public sealed record class ToggleBossSpawningAction;
public sealed record class ToggleRespawnWavesAction;
public sealed record class SetAbilityEnabledAction(string AbilityCode, bool Enabled);
public sealed record class ToggleAbilityAction(string AbilityCode);
public sealed record class SpawnExtraWaveAction;
public sealed record class LearnAbilityAction(string AbilityCode);
public sealed record class CastAbilityAction(string AbilityCode, ulong MonsterId);
public sealed record class PrintAdminDashboardAction;
public sealed record class UseActionBarAbilityAction(string AbilityCode);
public sealed record class ActionBarAbilityInfo(string AbilityCode, string DisplayName, bool IsHealing, bool Enabled);
public sealed record class EnterWorldAction(string Name, string ClassName);

// Native C# 15 union. All case types are local engine commands, not SDK types.
public union RiftWorldAdminCommand(
    SetWorldRulesAction,
    ToggleBossSpawningAction,
    ToggleRespawnWavesAction,
    SetAbilityEnabledAction,
    ToggleAbilityAction,
    SpawnExtraWaveAction,
    LearnAbilityAction,
    CastAbilityAction,
    EnterWorldAction,
    PrintAdminDashboardAction,
    UseActionBarAbilityAction);

public interface IRiftWorldAdminCommandSink
{
    bool IsDisposed { get; }
    bool Enqueue(RiftWorldAdminCommand command);
    IReadOnlyList<ActionBarAbilityInfo> GetLearnedAbilities();
    void Pump(int maxCommands = 8, int maxLogs = 64);
}

/// <summary>Small service locator shared by Program.cs and dynamically compiled Components.</summary>
public static class RiftWorldAdminServiceRegistry
{
    private static readonly object Gate = new();
    private static IRiftWorldAdminCommandSink? _current;

    public static IRiftWorldAdminCommandSink? Current
    {
        get
        {
            lock (Gate)
                return _current is { IsDisposed: false } ? _current : null;
        }
    }

    public static void Install(IRiftWorldAdminCommandSink service)
    {
        if (service is null) throw new ArgumentNullException(nameof(service));
        lock (Gate) _current = service;
    }

    public static void Uninstall(IRiftWorldAdminCommandSink service)
    {
        lock (Gate)
        {
            if (ReferenceEquals(_current, service))
                _current = null;
        }
    }
}

