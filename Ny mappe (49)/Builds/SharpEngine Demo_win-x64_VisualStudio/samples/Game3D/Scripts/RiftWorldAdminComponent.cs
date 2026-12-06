#nullable enable
using System;
using System.Globalization;

// DYNAMIC ENGINE SCRIPT FILE.
// This file intentionally has NO using SpacetimeDB, DbConnection, or generated DB types.
// Component/Vector3 are the custom SharpEngine APIs shown in the user's sample.

// The user's original test component is preserved unchanged.
public class test : Component
{
    public float Speed { get; set; } = 1f;

    public override void Start()
    {
    }

    public override void Update(float dt)
    {
        Transform.Rotate(new Vector3(0f, 45f * Speed * dt, 0f));
    }
}

/// <summary>
/// Attach ONE instance to a scene object. Inspector changes are sent only when an
/// action property is set true; no network or database access occurs in Update.
/// </summary>
public sealed class RiftWorldAdminComponent : Component
{
    public int WaveSpawnCount { get; set; } = 5;
    public bool BossesEnabled { get; set; } = true;
    public bool RespawnEnabled { get; set; } = true;
    public int AbilityDamageMultiplierPercent { get; set; } = 100;

    public string AbilityCode { get; set; } = "mend";
    public bool AbilityEnabled { get; set; } = true;
    public string MonsterIdText { get; set; } = "0";
    public string PlayerName { get; set; } = "Player";
    public string ClassName { get; set; } = "Mage";

    // Set one action flag from the Inspector. It is consumed and reset once.
    private bool _applyWorldRulesRequest;
    private bool _toggleBossSpawningRequest;
    private bool _toggleRespawnWavesRequest;
    private bool _spawnExtraWaveRequest;
    private bool _setAbilityEnabledRequest;
    private bool _toggleAbilityRequest;
    private bool _learnAbilityRequest;
    private bool _castAbilityRequest;
    private bool _printDashboardRequest;
    private bool _enterWorldRequest;

    public bool ApplyWorldRulesRequest { get => _applyWorldRulesRequest; set => _applyWorldRulesRequest = value; }
    public bool ToggleBossSpawningRequest { get => _toggleBossSpawningRequest; set => _toggleBossSpawningRequest = value; }
    public bool ToggleRespawnWavesRequest { get => _toggleRespawnWavesRequest; set => _toggleRespawnWavesRequest = value; }
    public bool SpawnExtraWaveRequest { get => _spawnExtraWaveRequest; set => _spawnExtraWaveRequest = value; }
    public bool SetAbilityEnabledRequest { get => _setAbilityEnabledRequest; set => _setAbilityEnabledRequest = value; }
    public bool ToggleAbilityRequest { get => _toggleAbilityRequest; set => _toggleAbilityRequest = value; }
    public bool LearnAbilityRequest { get => _learnAbilityRequest; set => _learnAbilityRequest = value; }
    public bool CastAbilityRequest { get => _castAbilityRequest; set => _castAbilityRequest = value; }
    public bool PrintDashboardRequest { get => _printDashboardRequest; set => _printDashboardRequest = value; }
    public bool EnterWorldRequest { get => _enterWorldRequest; set => _enterWorldRequest = value; }

    private IRiftWorldAdminCommandSink? _service;
    private bool _reportedMissingService;

    public override void Start()
    {
        AttachService();
    }

    public override void Update(float dt)
    {
        if (_service is null || _service.IsDisposed)
            AttachService();

        if (_service is null)
            return;

        CaptureInspectorRequests(_service);

        // Exactly one admin component should pump this shared runtime once per frame.
        // The runtime optionally advances DbConnection.FrameTick if configured to do so.
        // Runtime pumping is owned by RiftWorldAdminFrameDriver in the Game3D host.
    }

    private void AttachService()
    {
        _service = RiftWorldAdminServiceRegistry.Current;
        if (_service is null && !_reportedMissingService)
        {
            Console.WriteLine("[RIFTWORLD ADMIN] Service not installed. Install it from Game3D Program.cs after connecting.");
            _reportedMissingService = true;
        }
        else if (_service is not null)
        {
            _reportedMissingService = false;
        }
    }

    private void CaptureInspectorRequests(IRiftWorldAdminCommandSink service)
    {
        if (Consume(ref _applyWorldRulesRequest))
        {
            if (WaveSpawnCount < 0 || AbilityDamageMultiplierPercent < 0)
                Console.WriteLine("[RIFTWORLD ADMIN] World rule values cannot be negative.");
            else
                Queue(service, new SetWorldRulesAction(
                    checked((uint)WaveSpawnCount), BossesEnabled, RespawnEnabled,
                    checked((uint)AbilityDamageMultiplierPercent)));
        }

        if (Consume(ref _toggleBossSpawningRequest))
            Queue(service, new ToggleBossSpawningAction());
        if (Consume(ref _toggleRespawnWavesRequest))
            Queue(service, new ToggleRespawnWavesAction());
        if (Consume(ref _spawnExtraWaveRequest))
            Queue(service, new SpawnExtraWaveAction());

        if (Consume(ref _setAbilityEnabledRequest) && TryGetAbilityCode(out string setCode))
            Queue(service, new SetAbilityEnabledAction(setCode, AbilityEnabled));
        if (Consume(ref _toggleAbilityRequest) && TryGetAbilityCode(out string toggleCode))
            Queue(service, new ToggleAbilityAction(toggleCode));
        if (Consume(ref _learnAbilityRequest) && TryGetAbilityCode(out string learnCode))
            Queue(service, new LearnAbilityAction(learnCode));

        if (Consume(ref _castAbilityRequest) && TryGetAbilityCode(out string castCode))
        {
            if (ulong.TryParse(MonsterIdText, NumberStyles.None, CultureInfo.InvariantCulture, out ulong monsterId))
                Queue(service, new CastAbilityAction(castCode, monsterId));
            else
                Console.WriteLine("[RIFTWORLD ADMIN] MonsterIdText must be a non-negative unsigned 64-bit integer.");
        }

        if (Consume(ref _enterWorldRequest))
        {
            string playerName = PlayerName == null ? string.Empty : PlayerName.Trim();
            string className = ClassName == null ? string.Empty : ClassName.Trim();
            if (playerName.Length < 1 || playerName.Length > 32)
                Console.WriteLine("[RIFTWORLD ADMIN] PlayerName must contain 1-32 characters.");
            else if (className.Length < 1 || className.Length > 32)
                Console.WriteLine("[RIFTWORLD ADMIN] ClassName must contain 1-32 characters.");
            else
                Queue(service, new EnterWorldAction(playerName, className));
        }
        if (Consume(ref _printDashboardRequest))
            Queue(service, new PrintAdminDashboardAction());
    }

    private bool TryGetAbilityCode(out string code)
    {
        code = AbilityCode == null ? string.Empty : AbilityCode.Trim();
        if (code.Length > 0) return true;
        Console.WriteLine("[RIFTWORLD ADMIN] AbilityCode is required.");
        return false;
    }

    private static void Queue(IRiftWorldAdminCommandSink service, RiftWorldAdminCommand command)
    {
        if (!service.Enqueue(command))
            Console.WriteLine("[RIFTWORLD ADMIN] Command queue is full or runtime is unavailable.");
    }

    private static bool Consume(ref bool value)
    {
        if (!value) return false;
        value = false;
        return true;
    }
}


