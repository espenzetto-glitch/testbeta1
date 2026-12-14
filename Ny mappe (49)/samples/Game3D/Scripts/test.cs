public class PinnableTerrain : MeshGenerator
{
    // Drag any object here (Player, empty GameObject, etc.)
    public object Target;          // or Transform / GameObject depending on your engine

    // Offset from the target (so it doesn’t sit exactly on the player)
    public float OffsetX { get; set; } = 0f;
    public float OffsetY { get; set; } = -2f;   // slightly below player is usually nice
    public float OffsetZ { get; set; } = 0f;

    // Terrain settings (kept safe)
    public float Size { get; set; } = 40f;
    public int Cells { get; set; } = 60;
    public float Height { get; set; } = 5f;
    public float Waves { get; set; } = 3.5f;
    public float Speed { get; set; } = 0.35f;

    public Color Low  { get; set; } = new Color(30, 100, 70, 255);
    public Color High { get; set; } = new Color(200, 190, 150, 255);
    public Color Horizon { get; set; } = new Color(255, 150, 80, 255);

    public override void Generate(MeshBuilder b)
    {
        int cells = Math.Clamp(Cells, 8, 128);
        float t = (float)(DateTime.UtcNow.TimeOfDay.TotalSeconds * Speed);

        b.AddGrid(Size, Size, cells, cells,
            (x, z) =>
            {
                float nx = x / Size;
                float nz = z / Size;

                float h = MathF.Sin((nx * Waves + t * 0.25f) * MathF.Tau)
                        * MathF.Cos((nz * Waves - t * 0.2f) * MathF.Tau);

                float dist = MathF.Sqrt(nx * nx + nz * nz);
                float falloff = 1f / (1f + dist * dist * 2.2f);

                return h * Height * falloff;
            },
            h =>
            {
                float n = Math.Clamp(h / Height * 0.5f + 0.5f, 0f, 1f);
                Color c = MeshBuilder.Lerp(Low, High, n);

                if (n > 0.55f)
                    c = MeshBuilder.Lerp(c, Horizon, (n - 0.55f) * 1.6f);

                return c;
            });
    }
}