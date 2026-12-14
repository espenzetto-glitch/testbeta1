
// Animated fireballs for Cube.
// Press Ctrl+S to compile and rebuild the mesh.

using System;
using System.Numerics;
using Raylib_cs;

public class CubeMesh : MeshGenerator
{
    public int FireballCount { get; set; } = 6;
    public float AreaSize { get; set; } = 11f;
    public float BallSize { get; set; } = 0.5f;
    public float Speed { get; set; } = 1.0f;
    public float FloatHeight { get; set; } = 1.6f;

    public Color CoreColor { get; set; } =
        new Color(255, 240, 150, 255);

    public Color MidColor { get; set; } =
        new Color(255, 110, 20, 255);

    public Color OuterColor { get; set; } =
        new Color(160, 25, 0, 255);

    private float _animationTimer;

    // MeshGenerator normally rebuilds only when properties change.
    // Rebuild periodically to animate the fireballs.
    public override void Update(float dt)
    {
        base.Update(dt);

        _animationTimer += dt;

        if (_animationTimer >= 1f / 20f)
        {
            _animationTimer = 0f;
            Regenerate();
        }
    }

    public override void Generate(MeshBuilder b)
    {
        int count = Math.Clamp(FireballCount, 1, 15);

        float t = (float)(
            DateTime.UtcNow.TimeOfDay.TotalSeconds * Speed
        );

        for (int i = 0; i < count; i++)
        {
            float seed = i * 19.7f;

            float angle =
                t * (0.55f + i * 0.08f) + seed;

            float radius =
                AreaSize * 0.28f +
                MathF.Sin(t * 0.35f + seed) * AreaSize * 0.22f;

            float x = MathF.Cos(angle) * radius;
            float z = MathF.Sin(angle) * radius;

            float y =
                MathF.Sin(t * 1.4f + seed * 1.6f)
                * FloatHeight + 1.1f;

            float pulse =
                0.78f + MathF.Sin(t * 3.8f + seed) * 0.32f;

            float size = MathF.Max(0.01f, BallSize * pulse);

            Vector3 center = new Vector3(x, y, z);

            // Hot core
            b.AddBox(
                center,
                new Vector3(size * 0.45f),
                CoreColor
            );

            // Middle fire layer
            Color mid = MeshBuilder.Lerp(
                MidColor,
                CoreColor,
                0.35f + MathF.Sin(t * 4.2f + seed) * 0.2f
            );

            b.AddBox(
                center,
                new Vector3(size * 0.75f),
                mid
            );

            // Outer fire layer
            Color outer = MeshBuilder.Lerp(
                OuterColor,
                MidColor,
                0.4f + MathF.Sin(t * 2.6f + seed) * 0.25f
            );

            b.AddBox(
                center,
                new Vector3(size),
                outer
            );
        }
    }
}
