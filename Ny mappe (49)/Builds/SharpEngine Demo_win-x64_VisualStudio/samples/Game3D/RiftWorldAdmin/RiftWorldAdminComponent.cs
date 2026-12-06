using SharpEngine.Graphics3D;

namespace Game3D;

/// <summary>
/// Persistent local control surface for RiftWorld administration.
/// The component stores the values shown in SharpEngine's Inspector; the editor tool
/// forwards requests to the authoritative SpacetimeDB reducers.
/// It intentionally contains no local gameplay simulation or fake server state.
/// </summary>
public sealed class RiftWorldAdminComponent : Component
{
    public int WaveSpawnCount { get; set; } = 3;
    public bool BossesEnabled { get; set; } = true;
    public bool RespawnEnabled { get; set; } = true;
    public int AbilityDamage { get; set; } = 100;
    public string AbilityCode { get; set; } = "mend";
    public bool AbilityEnabled { get; set; } = true;
    public string MonsterId { get; set; } = "0";
}
