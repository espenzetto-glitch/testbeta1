namespace SharpEngine.Graphics3D;

/// <summary>
/// Stable runtime identity shared by the multiplayer client and editor tools.
/// The legacy editor-script component is retained by the installer for migration.
/// </summary>
public sealed class WorldStreamEntityLink : Component
{
    public string EntityId { get; set; } = "";
    public string Scene { get; set; } = "";
    public string Kind { get; set; } = "editor_object";
    public string Archetype { get; set; } = "Cube";

    public int ChunkX { get; set; }
    public int ChunkY { get; set; }

    public string OwnerIdentity { get; set; } = "";
    public bool IsLocalPlayer { get; set; }
    public bool LoadedFromDatabase { get; set; }
}
