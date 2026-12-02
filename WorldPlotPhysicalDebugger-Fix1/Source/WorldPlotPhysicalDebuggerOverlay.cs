using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Raylib_cs;
using RiftWorld.Net;
using SharpEngine.Graphics3D;
using SpacetimeDB.Types;
using Rl = Raylib_cs.Raylib;

namespace Game3D;

/// <summary>
/// Draws server-backed WorldPlot parcel bounds in the actual 3D render pass.
/// It is read-only and uses the existing NetClient connection/table cache.
/// F7 toggles the physical debugger; labels are drawn by DrawOverlay after the 3D pass.
/// </summary>
public static class WorldPlotPhysicalDebuggerOverlay
{
    private sealed record Label(Vector2 Position, string Text, Color Color);

    private static readonly List<Label> Labels = new();
    private static bool _enabled = true;
    private static string _lastError = "";

    private static readonly Color OwnColor = new(55, 235, 105, 255);
    private static readonly Color OtherOwnerColor = new(70, 170, 255, 255);
    private static readonly Color SaleColor = new(255, 205, 70, 255);
    private static readonly Color LockedColor = new(245, 75, 75, 255);
    private static readonly Color NeutralColor = new(195, 205, 220, 255);
    private static readonly Color PanelColor = new(8, 12, 22, 225);

    /// <summary>Called from World.Render3D while SharpEngine is inside BeginMode3D.</summary>
    public static void Draw3D(World world, NetClient net, Camera3D camera)
    {
        Labels.Clear();
        if (!_enabled || world is null || net is null || !net.Ready || net.Conn is null)
            return;

        try
        {
            var loadedScenes = GetLoadedSceneNames(world);
            var plots = net.Conn.Db.WorldPlotParcel.Iter()
                .Where(p => !string.IsNullOrWhiteSpace(p.PlotId) && !string.IsNullOrWhiteSpace(p.SceneId))
                .OrderBy(p => p.SceneId, StringComparer.OrdinalIgnoreCase)
                .ThenBy(p => p.PlotId, StringComparer.Ordinal)
                .ToList();

            foreach (WorldPlotParcel plot in plots)
            {
                if (!loadedScenes.Contains(plot.SceneId))
                    continue;

                if (!Finite(plot.MinX) || !Finite(plot.MinY) || !Finite(plot.MinZ) ||
                    !Finite(plot.MaxX) || !Finite(plot.MaxY) || !Finite(plot.MaxZ) ||
                    plot.MinX >= plot.MaxX || plot.MinY >= plot.MaxY || plot.MinZ >= plot.MaxZ)
                    continue;

                Vector3 offset = Vector3.Zero;
                if (WorldLayout.Of(plot.SceneId) is { } layout && world.Streamer.Active)
                    offset = world.Streamer.CellCenter(layout.X, layout.Y);

                Color color = GetPlotColor(plot, net.Identity);
                DrawBounds(plot, offset, color);

                Vector3 center = new(
                    (plot.MinX + plot.MaxX) * 0.5f + offset.X,
                    plot.MaxY + offset.Y + 1.35f,
                    (plot.MinZ + plot.MaxZ) * 0.5f + offset.Z);

                Vector2 screen = Rl.GetWorldToScreen(center, camera);
                string owner = plot.Owned ? ShortIdentity(plot.Owner.ToString()) : "UNOWNED";
                string localStatus = IsOwnedBy(plot, net.Identity) ? "YOU OWN THIS" : plot.Owned ? "OTHER OWNER" : plot.IsForSale ? "FOR SALE" : "UNOWNED";
                string label = $"{plot.PlotId}  |  {localStatus}  |  {owner}";
                Labels.Add(new Label(screen, label, color));
            }

            _lastError = "";
        }
        catch (Exception ex)
        {
            _lastError = ex.Message;
        }
    }

    /// <summary>Called from the normal 2D HUD after the engine has completed the 3D pass.</summary>
    public static void DrawOverlay()
    {
        if (Rl.IsKeyPressed(KeyboardKey.F7))
            _enabled = !_enabled;

        int width = Rl.GetScreenWidth();
        int height = Rl.GetScreenHeight();

        const int panelX = 12;
        const int panelY = 112;
        string heading = _enabled ? "WORLD PLOT PHYSICAL DEBUGGER  [F7 OFF]" : "WORLD PLOT PHYSICAL DEBUGGER  [F7 ON]";
        int headingWidth = Rl.MeasureText(heading, 14);
        Rl.DrawRectangle(panelX - 4, panelY - 4, headingWidth + 16, 25, PanelColor);
        Rl.DrawText(heading, panelX, panelY, 14, _enabled ? OwnColor : NeutralColor);

        if (!_enabled)
            return;

        // Labels are projected from the actual 3D parcel center. Keep them on-screen.
        foreach (Label label in Labels.Take(24))
        {
            int x = (int)label.Position.X;
            int y = (int)label.Position.Y;
            int textWidth = Rl.MeasureText(label.Text, 13);
            if (x < 0 || y < 0 || x + textWidth > width || y + 20 > height)
                continue;

            Rl.DrawRectangle(x - 5, y - 3, textWidth + 10, 21, PanelColor);
            Rl.DrawRectangleLines(x - 5, y - 3, textWidth + 10, 21, label.Color);
            Rl.DrawText(label.Text, x, y, 13, label.Color);
        }

        if (_lastError.Length > 0)
            Rl.DrawText("PLOT DEBUG ERROR: " + _lastError, 12, height - 26, 12, LockedColor);
    }

    private static void DrawBounds(WorldPlotParcel plot, Vector3 offset, Color color)
    {
        float minX = plot.MinX + offset.X;
        float minY = plot.MinY + offset.Y + 0.04f;
        float minZ = plot.MinZ + offset.Z;
        float maxX = plot.MaxX + offset.X;
        float maxY = plot.MaxY + offset.Y;
        float maxZ = plot.MaxZ + offset.Z;

        // Lower perimeter.
        Vector3 a = new(minX, minY, minZ);
        Vector3 b = new(maxX, minY, minZ);
        Vector3 c = new(maxX, minY, maxZ);
        Vector3 d = new(minX, minY, maxZ);
        Rl.DrawLine3D(a, b, color);
        Rl.DrawLine3D(b, c, color);
        Rl.DrawLine3D(c, d, color);
        Rl.DrawLine3D(d, a, color);

        // Upper perimeter.
        Vector3 e = new(minX, maxY, minZ);
        Vector3 f = new(maxX, maxY, minZ);
        Vector3 g = new(maxX, maxY, maxZ);
        Vector3 h = new(minX, maxY, maxZ);
        Rl.DrawLine3D(e, f, color);
        Rl.DrawLine3D(f, g, color);
        Rl.DrawLine3D(g, h, color);
        Rl.DrawLine3D(h, e, color);

        // Four physical corner posts and a vertical center beacon.
        Rl.DrawLine3D(a, e, color);
        Rl.DrawLine3D(b, f, color);
        Rl.DrawLine3D(c, g, color);
        Rl.DrawLine3D(d, h, color);
        Vector3 centerBottom = new((minX + maxX) * 0.5f, minY, (minZ + maxZ) * 0.5f);
        Vector3 centerTop = new(centerBottom.X, maxY + 1.1f, centerBottom.Z);
        Rl.DrawLine3D(centerBottom, centerTop, color);
        Rl.DrawLine3D(new Vector3(centerBottom.X - 0.35f, minY + 0.06f, centerBottom.Z),
                      new Vector3(centerBottom.X + 0.35f, minY + 0.06f, centerBottom.Z), color);
        Rl.DrawLine3D(new Vector3(centerBottom.X, minY + 0.06f, centerBottom.Z - 0.35f),
                      new Vector3(centerBottom.X, minY + 0.06f, centerBottom.Z + 0.35f), color);
    }

    private static HashSet<string> GetLoadedSceneNames(World world)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(world.Streamer.AnchorScene))
            names.Add(world.Streamer.AnchorScene);
        if (!string.IsNullOrWhiteSpace(world.Streamer.CurrentChunk))
            names.Add(world.Streamer.CurrentChunk);
        foreach (string scene in world.Streamer.LoadedScenes)
            if (!string.IsNullOrWhiteSpace(scene)) names.Add(scene);

        if (!string.IsNullOrWhiteSpace(SceneManager.CurrentName))
            names.Add(SceneManager.CurrentName);

        return names;
    }

    private static Color GetPlotColor(WorldPlotParcel plot, string identity)
    {
        if (plot.IsLocked) return LockedColor;
        if (IsOwnedBy(plot, identity)) return OwnColor;
        if (plot.Owned) return OtherOwnerColor;
        if (plot.IsForSale) return SaleColor;
        return NeutralColor;
    }

    private static bool IsOwnedBy(WorldPlotParcel plot, string identity) =>
        plot.Owned && Normalize(plot.Owner.ToString()) == Normalize(identity);

    private static string Normalize(string value) =>
        (value ?? "").Replace("0x", "", StringComparison.OrdinalIgnoreCase).Trim().ToLowerInvariant();

    private static string ShortIdentity(string value)
    {
        string normalized = Normalize(value);
        return normalized.Length <= 12 ? normalized : normalized[..8] + "…" + normalized[^4..];
    }

    private static bool Finite(float value) => float.IsFinite(value);
}
