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

    // WORLD_PLOT_DEBUGGER_MOVABLE_SCALABLE_UI_V1
    // F9 mirrors the GameUi layout-edit hotkey. C toggles this HUD panel.
    private static bool _layoutLoaded;
    private static bool _layoutEdit;
    private static bool _panelVisible = true;
    private static bool _draggingPanel;
    private static bool _resizingPanel;
    private static Vector2 _dragOffset;
    private static Vector2 _resizeStartMouse;
    private static float _resizeStartScale = 1f;
    private static float _panelX = 12f;
    private static float _panelY = 112f;
    private static float _panelScale = 1f;
    private const float PanelBaseWidth = 360f;
    private const float PanelBaseHeight = 92f;
    private static string LayoutPath => System.IO.Path.Combine(
        System.Environment.GetFolderPath(System.Environment.SpecialFolder.ApplicationData),
        "RiftWorld", "worldplot-physical-ui-" + NetClient.Profile + ".txt");

    private static readonly Color OwnColor = new(55, 235, 105, 255);
    private static readonly Color OtherOwnerColor = new(70, 170, 255, 255);
    private static readonly Color SaleColor = new(255, 205, 70, 255);
    private static readonly Color LockedColor = new(245, 75, 75, 255);
    private static readonly Color NeutralColor = new(195, 205, 220, 255);
    private static readonly Color PanelColor = new(8, 12, 22, 225);

    // WORLD_PLOT_DEBUGGER_COLOR_ALIASES_V1
    // Palette aliases used by the movable/scalable HUD panel. The plot-state
    // colors above remain authoritative for actual plot boundaries and labels.
    private static readonly Color CGold = new(201, 169, 97, 255);
    private static readonly Color CGoldDim = new(110, 92, 58, 255);
    private static readonly Color CGreen = OwnColor;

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
    /// <summary>Draws the movable plot-debugger HUD and projected parcel labels.</summary>
    public static void DrawOverlay()
    {
        LoadLayoutOnce();

        if (Rl.IsKeyPressed(KeyboardKey.F7))
            _enabled = !_enabled;

        // GameUi.Frame processes F9 immediately before this overlay is drawn,
        // so this local state follows the same F9 edit-mode toggle.
        if (Rl.IsKeyPressed(KeyboardKey.F9))
            _layoutEdit = !_layoutEdit;

        // RIFTWORLD_F7_DEBUGGER_CTRL_WHEEL_SCALING_V1
        if (_panelVisible)
            HandleScaleWheelInput();

        if (Rl.IsKeyPressed(KeyboardKey.C))
        {
            _panelVisible = !_panelVisible;
            SaveLayout();
        }

        if (_panelVisible && _layoutEdit)
            HandlePanelLayoutInput();

        int width = Rl.GetScreenWidth();
        int height = Rl.GetScreenHeight();

        if (!_panelVisible)
            return;

        // Projected owner labels stay attached to their 3D plot centers.
        // Their text size follows the HUD scale, but moving the HUD never
        // detaches a label from the corresponding parcel in the world.
        int labelFont = Math.Clamp((int)MathF.Round(13f * _panelScale), 9, 26);
        int labelPadX = Math.Max(3, (int)MathF.Round(5f * _panelScale));
        int labelPadY = Math.Max(2, (int)MathF.Round(3f * _panelScale));
        foreach (Label label in Labels.Take(24))
        {
            int x = (int)label.Position.X;
            int y = (int)label.Position.Y;
            int textWidth = Rl.MeasureText(label.Text, labelFont);
            int labelHeight = labelFont + labelPadY * 2 + 2;
            if (x < 0 || y < 0 || x + textWidth > width || y + labelHeight > height)
                continue;

            Rl.DrawRectangle(x - labelPadX, y - labelPadY,
                textWidth + labelPadX * 2, labelHeight, PanelColor);
            Rl.DrawRectangleLines(x - labelPadX, y - labelPadY,
                textWidth + labelPadX * 2, labelHeight, label.Color);
            Rl.DrawText(label.Text, x, y, labelFont, label.Color);
        }

        DrawDebuggerPanel();

        if (_lastError.Length > 0)
            Rl.DrawText("PLOT DEBUG ERROR: " + _lastError, 12, height - 26, 12, LockedColor);
    }

    private static void LoadLayoutOnce()
    {
        if (_layoutLoaded)
            return;
        _layoutLoaded = true;

        try
        {
            if (!System.IO.File.Exists(LayoutPath))
                return;

            string[] values = System.IO.File.ReadAllText(LayoutPath).Split('|');
            if (values.Length >= 3 &&
                float.TryParse(values[0], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float x) &&
                float.TryParse(values[1], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float y) &&
                float.TryParse(values[2], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float scale) &&
                float.IsFinite(x) && float.IsFinite(y) && float.IsFinite(scale))
            {
                _panelX = x;
                _panelY = y;
                _panelScale = Math.Clamp(scale, 0.60f, 2.25f);
            }

            if (values.Length >= 4 && bool.TryParse(values[3], out bool visible))
                _panelVisible = visible;
        }
        catch (Exception ex)
        {
            _lastError = "Could not load debugger HUD layout: " + ex.Message;
        }
    }

    private static void SaveLayout()
    {
        try
        {
            string? directory = System.IO.Path.GetDirectoryName(LayoutPath);
            if (!string.IsNullOrWhiteSpace(directory))
                System.IO.Directory.CreateDirectory(directory);

            string data = string.Join("|",
                _panelX.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture),
                _panelY.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture),
                _panelScale.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture),
                _panelVisible.ToString());
            System.IO.File.WriteAllText(LayoutPath, data);
        }
        catch (Exception ex)
        {
            _lastError = "Could not save debugger HUD layout: " + ex.Message;
        }
    }

    // RIFTWORLD_F7_DEBUGGER_CTRL_WHEEL_SCALING_V1
    // Ctrl + Shift + mouse wheel scales the F7 debugger panel and persists its layout.
    private static void HandleScaleWheelInput()
    {
        bool control = Rl.IsKeyDown(KeyboardKey.LeftControl) || Rl.IsKeyDown(KeyboardKey.RightControl);
        bool shift = Rl.IsKeyDown(KeyboardKey.LeftShift) || Rl.IsKeyDown(KeyboardKey.RightShift);
        if (!control || !shift) return;

        float wheel = Rl.GetMouseWheelMove();
        if (MathF.Abs(wheel) <= 0.001f) return;
        _panelScale = Math.Clamp(_panelScale + wheel * 0.08f, 0.60f, 2.25f);
        ClampPanelToScreen();
        SaveLayout();
    }
    private static void HandlePanelLayoutInput()
    {
        Vector2 mouse = Rl.GetMousePosition();
        float panelWidth = PanelBaseWidth * _panelScale;
        float panelHeight = PanelBaseHeight * _panelScale;
        var panel = new Rectangle(_panelX, _panelY, panelWidth, panelHeight);
        float headerHeight = 27f * _panelScale;
        var header = new Rectangle(_panelX, _panelY, panelWidth, headerHeight);
        float handleSize = 18f * _panelScale;
        var resizeHandle = new Rectangle(
            _panelX + panelWidth - handleSize,
            _panelY + panelHeight - handleSize,
            handleSize,
            handleSize);

        if (_resizingPanel)
        {
            if (Rl.IsMouseButtonDown(MouseButton.Left))
            {
                float delta = (mouse.X - _resizeStartMouse.X) / PanelBaseWidth;
                _panelScale = Math.Clamp(_resizeStartScale + delta, 0.60f, 2.25f);
                ClampPanelToScreen();
            }
            else
            {
                _resizingPanel = false;
                SaveLayout();
            }
            return;
        }

        if (_draggingPanel)
        {
            if (Rl.IsMouseButtonDown(MouseButton.Left))
            {
                _panelX = mouse.X - _dragOffset.X;
                _panelY = mouse.Y - _dragOffset.Y;
                ClampPanelToScreen();
            }
            else
            {
                _draggingPanel = false;
                SaveLayout();
            }
            return;
        }

        if (!Rl.IsMouseButtonPressed(MouseButton.Left))
            return;

        if (Rl.CheckCollisionPointRec(mouse, resizeHandle))
        {
            _resizingPanel = true;
            _resizeStartMouse = mouse;
            _resizeStartScale = _panelScale;
        }
        else if (Rl.CheckCollisionPointRec(mouse, header))
        {
            _draggingPanel = true;
            _dragOffset = mouse - new Vector2(_panelX, _panelY);
        }
    }

    private static void ClampPanelToScreen()
    {
        float width = PanelBaseWidth * _panelScale;
        float height = PanelBaseHeight * _panelScale;
        _panelX = Math.Clamp(_panelX, 0f, Math.Max(0f, Rl.GetScreenWidth() - width));
        _panelY = Math.Clamp(_panelY, 0f, Math.Max(0f, Rl.GetScreenHeight() - height));
    }

    private static void DrawDebuggerPanel()
    {
        float s = _panelScale;
        float x = _panelX;
        float y = _panelY;
        float width = PanelBaseWidth * s;
        float height = PanelBaseHeight * s;
        int titleFont = Math.Clamp((int)MathF.Round(14f * s), 10, 26);
        int bodyFont = Math.Clamp((int)MathF.Round(11f * s), 9, 21);
        int pad = (int)MathF.Round(10f * s);
        int line1Y = (int)(y + 34f * s);
        int legendY = (int)(y + 56f * s);
        int footerY = (int)(y + 76f * s);

        Rl.DrawRectangleRec(new Rectangle(x, y, width, height), PanelColor);
        Rl.DrawRectangleLinesEx(new Rectangle(x, y, width, height), Math.Max(1f, 1.5f * s), CGoldDim);
        Rl.DrawRectangleRec(new Rectangle(x, y, width, 27f * s), new Color(24, 34, 52, 245));

        string title = _layoutEdit
            ? "WORLD PLOTS  /  UI EDIT MODE"
            : "WORLD PLOT PHYSICAL DEBUGGER";
        Rl.DrawText(title, (int)(x + pad), (int)(y + 6f * s), titleFont, CGold);

        string state = (_enabled ? "3D BOUNDS ON" : "3D BOUNDS OFF") +
            "   |   LOADED LABELS " + Labels.Count;
        Rl.DrawText(state, (int)(x + pad), line1Y, bodyFont, _enabled ? OwnColor : NeutralColor);

        DrawLegendItem(x + pad, legendY, "YOU", OwnColor, bodyFont, s);
        DrawLegendItem(x + pad + 76f * s, legendY, "OTHER", OtherOwnerColor, bodyFont, s);
        DrawLegendItem(x + pad + 166f * s, legendY, "FOR SALE", SaleColor, bodyFont, s);
        DrawLegendItem(x + pad + 270f * s, legendY, "LOCKED", LockedColor, bodyFont, s);

        string footer = _layoutEdit
            ? "F9 DONE  |  DRAG HEADER TO MOVE  |  DRAG CORNER TO RESIZE"
            : "F7 BOUNDS  |  F9 EDIT / MOVE / RESIZE  |  C HIDE / SHOW";
        Rl.DrawText(footer, (int)(x + pad), footerY, bodyFont, _layoutEdit ? CGreen : NeutralColor);

        if (_layoutEdit)
        {
            float h = 18f * s;
            float hx = x + width - h;
            float hy = y + height - h;
            Rl.DrawRectangleRec(new Rectangle(hx, hy, h, h), CGoldDim);
            Rl.DrawLine((int)(hx + 4f * s), (int)(hy + h - 4f * s),
                (int)(hx + h - 4f * s), (int)(hy + 4f * s), Color.White);
            Rl.DrawLine((int)(hx + 9f * s), (int)(hy + h - 4f * s),
                (int)(hx + h - 4f * s), (int)(hy + 9f * s), Color.White);
        }
    }

    private static void DrawLegendItem(float x, int y, string text, Color color, int font, float scale)
    {
        int box = Math.Max(5, (int)MathF.Round(8f * scale));
        Rl.DrawRectangle((int)x, y + Math.Max(1, (font - box) / 2), box, box, color);
        Rl.DrawText(text, (int)(x + box + 4f * scale), y, font, color);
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
