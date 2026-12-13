#nullable enable
using System;
using System.Globalization;
using System.IO;
using System.Numerics;
using Raylib_cs;
using SharpEngine.Graphics3D;
using SharpEngine.Graphics3D.Editor;
using Rl = Raylib_cs.Raylib;

/// <summary>
/// Screen-space MMORPG-style RiftWorld admin panel. In the SharpEngine editor the
/// draggable EditorScript window is used; this in-game window is used for standalone
/// player builds or when the editor chrome is hidden. It overlays 2D or 3D scenes.
/// </summary>
public static class RiftWorldAdminHud
{
    private enum Page { Overview, World, Waves, Abilities, Logs, Layout, Studio, Workspace } // RIFTWORLD_DYNAMIC_ADMIN_F8_WORKSPACE_V1

    private static bool _visible = true;
    private static Page _page = Page.Workspace;
    private static float _waveCount = 5f;
    private static float _damageMultiplier = 100f;
    private static bool _bossesEnabled = true;
    private static bool _respawnEnabled = true;
    private static bool _abilityEnabled = true;
    private static string _abilityCode = "mend";
    private static string _monsterId = "0";
    private static string _status = "Ready. F8 toggles this panel.";

    // User-editable window layout. Drag the title bar to move and the lower-right grip to resize.
    private static Vector2 _windowPosition = new(float.NaN, float.NaN);
    private static Vector2 _windowSize = new(590f, 510f);
    private static Vector2 _dragOffset;
    private static Vector2 _resizeStartMouse;
    private static Vector2 _resizeStartSize;
    private static bool _layoutLoaded;
    private static bool _layoutLocked;
    private static bool _draggingWindow;
    private static bool _resizingWindow;

    private static readonly Color Backdrop = new(10, 12, 17, 242);
    private static readonly Color BackdropSoft = new(18, 21, 28, 248);
    private static readonly Color Header = new(25, 27, 34, 255);
    private static readonly Color Gold = new(190, 145, 65, 255);
    private static readonly Color GoldBright = new(232, 190, 106, 255);
    private static readonly Color GoldMuted = new(111, 83, 42, 255);
    private static readonly Color Text = new(231, 226, 215, 255);
    private static readonly Color Muted = new(153, 157, 166, 255);
    private static readonly Color Green = new(105, 190, 125, 255);
    private static readonly Color Red = new(198, 91, 83, 255);

    private static string LayoutFile => Path.Combine(GameProject.Root, "RiftWorldAdminHud.layout");

    /// <summary>Whether the panel is currently visible. Can also be controlled by game code.</summary>
    public static bool Visible
    {
        get => _visible;
        set => _visible = value;
    }

    public static void OpenLegacyStudio() => _page = Page.Studio;

    /// <summary>Draw once per frame from the host application's existing DrawHud(World) callback.</summary>
    public static void Draw(World world)
    {
        if (world is null) return;
        // RIFTWORLD_PLOT_OWNER_MODAL_ADMIN_HUD_GUARD_V1
        if (global::Game3D.RiftWorldPlotOwnerWorkspace.IsOpen) return;

        // In editor mode the new native FloatingPanel editor tool owns the admin window.
        // Avoid drawing a duplicate game HUD over it. The player build still uses this HUD.
        if (!GameProject.IsPlayer && AdminEditor.Visible)
            return;

        // A standalone player has no AdminEditor.Update(), so it must begin the shared GUI frame here.
        if (GameProject.IsPlayer)
            Gui.BeginFrame();

        if (!Gui.WantsKeyboard && Rl.IsKeyPressed(KeyboardKey.F8))
            _visible = !_visible;

        if (!_visible)
        {
            if (GameProject.IsPlayer) Gui.EndFrame();
            return;
        }

        Gui.BeginUi();
        try
        {
            DrawWindow(world);
        }
        finally
        {
            Gui.EndUi();
        }

        Gui.EndFrame();
    }

    private static void LoadLayout()
    {
        if (_layoutLoaded) return;
        _layoutLoaded = true;
        try
        {
            if (!File.Exists(LayoutFile)) return;
            string[] values = File.ReadAllText(LayoutFile).Split('|');
            if (values.Length >= 4 &&
                float.TryParse(values[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float x) &&
                float.TryParse(values[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float y) &&
                float.TryParse(values[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float w) &&
                float.TryParse(values[3], NumberStyles.Float, CultureInfo.InvariantCulture, out float h))
            {
                _windowPosition = new Vector2(x, y);
                _windowSize = new Vector2(w, h);
            }
            if (values.Length >= 5)
                bool.TryParse(values[4], out _layoutLocked);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException)
        {
            Console.WriteLine("[RIFTWORLD HUD] Could not load window layout: " + ex.Message);
        }
    }

    private static void SaveLayout()
    {
        try
        {
            string directory = Path.GetDirectoryName(LayoutFile)!;
            Directory.CreateDirectory(directory);
            string data = string.Join("|",
                _windowPosition.X.ToString(CultureInfo.InvariantCulture),
                _windowPosition.Y.ToString(CultureInfo.InvariantCulture),
                _windowSize.X.ToString(CultureInfo.InvariantCulture),
                _windowSize.Y.ToString(CultureInfo.InvariantCulture),
                _layoutLocked.ToString(CultureInfo.InvariantCulture));
            File.WriteAllText(LayoutFile, data);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Console.WriteLine("[RIFTWORLD HUD] Could not save window layout: " + ex.Message);
        }
    }

    private static void ResetLayout()
    {
        _windowPosition = new Vector2(float.NaN, float.NaN);
        _windowSize = new Vector2(590f, 510f);
        _layoutLocked = false;
        _draggingWindow = false;
        _resizingWindow = false;
        SaveLayout();
    }

    private static void DrawWindow(World world)
    {
        LoadLayout();
        float sw = Gui.ScreenWidth;
        float sh = Gui.ScreenHeight;
        float minW = MathF.Min(390f, MathF.Max(260f, sw - 16f));
        float minH = MathF.Min(330f, MathF.Max(220f, sh - 16f));
        float w = Math.Clamp(_windowSize.X, minW, MathF.Max(minW, sw - 16f));
        float h = Math.Clamp(_windowSize.Y, minH, MathF.Max(minH, sh - 16f));
        _windowSize = new Vector2(w, h);

        float x = float.IsFinite(_windowPosition.X) ? _windowPosition.X : sw - w - 14f;
        float y = float.IsFinite(_windowPosition.Y) ? _windowPosition.Y : MathF.Max(14f, (sh - h) * 0.5f);
        x = Math.Clamp(x, 8f, MathF.Max(8f, sw - w - 8f));
        y = Math.Clamp(y, 8f, MathF.Max(8f, sh - h - 8f));
        _windowPosition = new Vector2(x, y);

        var header = new Rectangle(x, y, w, 50f);
        var closeRect = new Rectangle(x + w - 31, y + 11, 21, 22);
        var resizeRect = new Rectangle(x + w - 17, y + h - 17, 14, 14);

        // Window movement and resizing are separate from widget input so the panel can be repositioned freely.
        if (!_layoutLocked && !Gui.Busy && Gui.LeftPressed && Rl.CheckCollisionPointRec(Gui.Mouse, resizeRect))
        {
            _resizingWindow = true;
            _resizeStartMouse = Gui.Mouse;
            _resizeStartSize = _windowSize;
        }
        else if (!_layoutLocked && !Gui.Busy && Gui.LeftPressed &&
                 Rl.CheckCollisionPointRec(Gui.Mouse, header) &&
                 !Rl.CheckCollisionPointRec(Gui.Mouse, closeRect))
        {
            _draggingWindow = true;
            _dragOffset = Gui.Mouse - _windowPosition;
        }

        if (_draggingWindow)
        {
            if (Gui.LeftDown)
            {
                x = Math.Clamp(Gui.Mouse.X - _dragOffset.X, 8f, MathF.Max(8f, sw - w - 8f));
                y = Math.Clamp(Gui.Mouse.Y - _dragOffset.Y, 8f, MathF.Max(8f, sh - h - 8f));
                _windowPosition = new Vector2(x, y);
            }
            else if (Gui.LeftReleased)
            {
                _draggingWindow = false;
                SaveLayout();
            }
        }

        if (_resizingWindow)
        {
            if (Gui.LeftDown)
            {
                Vector2 delta = Gui.Mouse - _resizeStartMouse;
                w = Math.Clamp(_resizeStartSize.X + delta.X, minW, MathF.Max(minW, sw - x - 8f));
                h = Math.Clamp(_resizeStartSize.Y + delta.Y, minH, MathF.Max(minH, sh - y - 8f));
                _windowSize = new Vector2(w, h);
            }
            else if (Gui.LeftReleased)
            {
                _resizingWindow = false;
                SaveLayout();
            }
        }

        x = _windowPosition.X;
        y = _windowPosition.Y;
        w = _windowSize.X;
        h = _windowSize.Y;
        var window = new Rectangle(x, y, w, h);

        Rl.DrawRectangleRec(new Rectangle(x + 7, y + 8, w, h), new Color(0, 0, 0, 115));
        Rl.DrawRectangleRec(window, Backdrop);
        Rl.DrawRectangleLinesEx(window, 1.5f, GoldMuted);
        Rl.DrawRectangleRec(new Rectangle(x + 1, y + 1, w - 2, 49), Header);
        Rl.DrawRectangleRec(new Rectangle(x + 1, y + 49, w - 2, 2), Gold);
        Rl.DrawRectangleRec(new Rectangle(x + 12, y + 12, 30, 27), new Color(52, 39, 22, 255));
        Rl.DrawRectangleLinesEx(new Rectangle(x + 12, y + 12, 30, 27), 1f, Gold);
        Gui.TextSized(x + 18, y + 17, "RW", 15, GoldBright, bold: true);
        Gui.TextSized(x + 52, y + 9, "RIFTWORLD", 19, Text, bold: true);
        Gui.TextSized(x + 53, y + 29, "WORLD ADMINISTRATION  •  DRAG TO MOVE", 9, GoldBright);

        bool online = RiftWorldAdminServiceRegistry.Current is { IsDisposed: false };
        var dot = new Vector2(x + w - 93, y + 25);
        Rl.DrawCircleV(dot, 4f, online ? Green : Red);
        Gui.TextSized(x + w - 83, y + 18, online ? "LINK READY" : "OFFLINE", 10, online ? Green : Red);
        Gui.SetScope(0x52494654);
        if (Gui.Button(new Rectangle(x + w - 31, y + 11, 21, 22), "X"))
            _visible = false;

        float navX = x + 12;
        float navY = y + 63;
        float navW = 130;
        float navH = h - 111;
        Rl.DrawRectangleRec(new Rectangle(navX, navY, navW, navH), BackdropSoft);
        Rl.DrawRectangleLinesEx(new Rectangle(navX, navY, navW, navH), 1f, GoldMuted);
        Gui.TextSized(navX + 10, navY + 10, "CONTROL", 10, GoldBright, bold: true);

        string[] labels = { "WORKSPACE", "LEGACY STUDIO", "LAYOUT" };
        Page[] pages = { Page.Workspace, Page.Studio, Page.Layout };
        float tabY = navY + 31;
        for (int i = 0; i < labels.Length; i++)
        {
            bool selected = _page == pages[i];
            var tab = new Rectangle(navX + 5, tabY + i * 38, navW - 10, 32);
            if (selected)
                Rl.DrawRectangleRec(new Rectangle(tab.X, tab.Y, 3, tab.Height), GoldBright);
            if (Gui.Button(tab, labels[i], selected))
                _page = pages[i];
        }

        float contentX = x + 155;
        float contentY = y + 64;
        float contentW = w - 169;
        float contentH = h - 111;
        var content = new Rectangle(contentX, contentY, contentW, contentH);
        Rl.DrawRectangleRec(content, BackdropSoft);
        Rl.DrawRectangleLinesEx(content, 1f, new Color(65, 58, 48, 255));

        Gui.SetScope(0x52494655 + (int)_page);
        switch (_page)
        {
            case Page.Overview: DrawOverview(content, online); break;
            case Page.World: DrawWorldRules(content); break;
            case Page.Waves: DrawWaves(content); break;
            case Page.Abilities: DrawAbilities(content); break;
            case Page.Logs: DrawLogs(content, online); break;
            case Page.Layout: DrawLayoutEditor(content); break;
            // RIFTWORLD_ADMIN_STUDIO_RUNTIME_PAGE_V1
            case Page.Workspace: Game3D.RiftWorldAdminDynamicWorkspaceHud.DrawPage(content, world); break;
            case Page.Studio: Game3D.RiftWorldAdminStudioRuntime.DrawPage(content, world); break;
        }

        float footerY = y + h - 37;
        Rl.DrawRectangleRec(new Rectangle(x + 1, footerY, w - 2, 36), Header);
        Rl.DrawRectangleRec(new Rectangle(x + 1, footerY, w - 2, 1), GoldMuted);
        var statusColor = _status.StartsWith("Queued", StringComparison.OrdinalIgnoreCase) ? Green : Muted;
        Gui.TextSized(x + 13, footerY + 10, Gui.FitText(_status, w - 145), 10, statusColor);
        Gui.TextSized(x + w - 108, footerY + 10, "F8  HIDE PANEL", 9, GoldBright);

        // Resize grip
        Rl.DrawLineEx(new Vector2(x + w - 12, y + h - 4), new Vector2(x + w - 4, y + h - 12), 1.5f, GoldMuted);
        Rl.DrawLineEx(new Vector2(x + w - 8, y + h - 4), new Vector2(x + w - 4, y + h - 8), 1.5f, GoldMuted);
    }

    private static void DrawLayoutEditor(Rectangle r)
    {
        float x = r.X + 13, y = r.Y + 12, cw = r.Width - 26;
        SectionTitle(x, y, "WINDOW LAYOUT", "MOVE / RESIZE / PERSONALIZE");
        y += 58;
        Gui.TextSized(x, y, "Drag the gold title bar to move this window.", 11, Text);
        y += 22;
        Gui.TextSized(x, y, "Drag the bottom-right corner to resize it.", 11, Text);
        y += 36;
        float width = _windowSize.X;
        FieldLabel(x, y, "Window width");
        if (Gui.FloatField(new Rectangle(x + cw - 104, y - 2, 104, 27), "layout-width", ref width, 1f, integer: true))
        {
            _windowSize.X = Math.Clamp(width, 390f, MathF.Max(390f, Gui.ScreenWidth - _windowPosition.X - 8f));
            SaveLayout();
        }
        y += 44;
        float height = _windowSize.Y;
        FieldLabel(x, y, "Window height");
        if (Gui.FloatField(new Rectangle(x + cw - 104, y - 2, 104, 27), "layout-height", ref height, 1f, integer: true))
        {
            _windowSize.Y = Math.Clamp(height, 330f, MathF.Max(330f, Gui.ScreenHeight - _windowPosition.Y - 8f));
            SaveLayout();
        }
        y += 48;
        if (Gui.Checkbox(new Rectangle(x, y, cw, 27), "layout-lock", "Lock window position and size", ref _layoutLocked))
            SaveLayout();
        y += 48;
        if (Gui.Button(new Rectangle(x, y, cw, 32), "RESET WINDOW POSITION AND SIZE"))
            ResetLayout();
        y += 48;
        Gui.TextSized(x, y, "Your layout is saved automatically for the next launch.", 10, Muted);
    }

    private static void DrawOverview(Rectangle r, bool online)
    {
        float x = r.X + 13, y = r.Y + 12, cw = r.Width - 26;
        SectionTitle(x, y, "WORLD STATUS", "CONNECTION / ADMIN COMMAND ROUTER");
        y += 53;
        InfoTile(new Rectangle(x, y, (cw - 8) * 0.5f, 57), "DATABASE LINK", online ? "CONNECTED" : "WAITING", online ? Green : Red);
        InfoTile(new Rectangle(x + (cw - 8) * 0.5f + 8, y, (cw - 8) * 0.5f, 57), "COMMAND QUEUE", "READY", GoldBright);
        y += 75;
        SectionTitle(x, y, "QUICK OPERATIONS", "ACTIONS ARE SENT THROUGH THE SHARED C# UNION");
        y += 34;
        if (Gui.Button(new Rectangle(x, y, cw, 31), "PRINT LIVE ADMIN DASHBOARD", enabled: online))
            Send(new PrintAdminDashboardAction(), "Queued: dashboard request.");
        y += 40;
        if (Gui.Button(new Rectangle(x, y, cw, 31), "SPAWN EXTRA WAVE", enabled: online))
            Send(new SpawnExtraWaveAction(), "Queued: extra wave request.");
        y += 50;
        Gui.TextSized(x, y, "QUICK CONFIGURATION", 10, GoldBright, bold: true);
        y += 23;
        Gui.TextSized(x, y, $"Waves: {(int)_waveCount}     Bosses: {OnOff(_bossesEnabled)}     Respawn: {OnOff(_respawnEnabled)}", 12, Text);
        y += 25;
        Gui.TextSized(x, y, $"Ability damage: {(int)_damageMultiplier}%", 12, Muted);
        y += 34;
        if (Gui.Button(new Rectangle(x, y, cw, 29), "EDIT WORLD RULES"))
            _page = Page.World;
    }

    private static void DrawWorldRules(Rectangle r)
    {
        float x = r.X + 13, y = r.Y + 12, cw = r.Width - 26;
        SectionTitle(x, y, "WORLD RULES", "GLOBAL ENCOUNTER SETTINGS");
        y += 57;
        FieldLabel(x, y, "Wave spawn count");
        Gui.FloatField(new Rectangle(x + cw - 104, y - 2, 104, 27), "wave-count", ref _waveCount, 1f, integer: true);
        y += 47;
        FieldLabel(x, y, "Ability damage multiplier (%)");
        Gui.FloatField(new Rectangle(x + cw - 104, y - 2, 104, 27), "ability-damage", ref _damageMultiplier, 1f, integer: true);
        y += 47;
        Gui.Checkbox(new Rectangle(x, y, cw, 27), "world-boss-enabled", "Boss spawning enabled", ref _bossesEnabled);
        y += 36;
        Gui.Checkbox(new Rectangle(x, y, cw, 27), "world-respawn-enabled", "Respawn waves enabled", ref _respawnEnabled);
        y += 48;
        if (Gui.Button(new Rectangle(x, y, cw, 34), "APPLY WORLD RULES", enabled: IsOnline))
        {
            if (_waveCount < 0 || _damageMultiplier < 0 || _waveCount > uint.MaxValue || _damageMultiplier > uint.MaxValue)
                _status = "Invalid values: use non-negative whole numbers.";
            else
                Send(new SetWorldRulesAction((uint)MathF.Round(_waveCount), _bossesEnabled, _respawnEnabled,
                    (uint)MathF.Round(_damageMultiplier)), "Queued: world rules update.");
        }
        y += 47;
        Gui.TextSized(x, y, "The server remains authoritative and validates every reducer.", 10, Muted);
    }

    private static void DrawWaves(Rectangle r)
    {
        float x = r.X + 13, y = r.Y + 12, cw = r.Width - 26;
        SectionTitle(x, y, "WAVES & BOSSES", "LIVE ENCOUNTER CONTROLS");
        y += 58;
        Gui.Checkbox(new Rectangle(x, y, cw, 27), "waves-bosses", "Boss spawning enabled", ref _bossesEnabled);
        y += 39;
        Gui.Checkbox(new Rectangle(x, y, cw, 27), "waves-respawn", "Respawn waves enabled", ref _respawnEnabled);
        y += 50;
        if (Gui.Button(new Rectangle(x, y, cw, 32), "TOGGLE BOSS SPAWNING", enabled: IsOnline))
            Send(new ToggleBossSpawningAction(), "Queued: toggle boss spawning.");
        y += 41;
        if (Gui.Button(new Rectangle(x, y, cw, 32), "TOGGLE RESPAWN WAVES", enabled: IsOnline))
            Send(new ToggleRespawnWavesAction(), "Queued: toggle respawn waves.");
        y += 41;
        if (Gui.Button(new Rectangle(x, y, cw, 32), "SPAWN EXTRA WAVE", enabled: IsOnline))
            Send(new SpawnExtraWaveAction(), "Queued: extra wave request.");
        y += 50;
        Gui.TextSized(x, y, "Use World Rules to submit both toggles as a single settings update.", 10, Muted);
    }

    private static void DrawAbilities(Rectangle r)
    {
        float x = r.X + 13, y = r.Y + 12, cw = r.Width - 26;
        SectionTitle(x, y, "ABILITY CONTROL", "LEARN / ENABLE / CAST");
        y += 57;
        FieldLabel(x, y, "Ability code");
        Gui.TextField(new Rectangle(x, y + 22, cw, 28), "ability-code", ref _abilityCode, "e.g. mend");
        y += 67;
        Gui.Checkbox(new Rectangle(x, y, cw, 26), "ability-enabled", "Ability enabled", ref _abilityEnabled);
        y += 43;
        if (Gui.Button(new Rectangle(x, y, cw, 30), "LEARN ABILITY", enabled: IsOnline))
        {
            string? code = CleanAbilityCode();
            if (code is not null) Send(new LearnAbilityAction(code), "Queued: learn ability.");
        }
        y += 38;
        if (Gui.Button(new Rectangle(x, y, cw, 30), "SET ENABLED / DISABLED", enabled: IsOnline))
        {
            string? code = CleanAbilityCode();
            if (code is not null) Send(new SetAbilityEnabledAction(code, _abilityEnabled), "Queued: ability state update.");
        }
        y += 38;
        if (Gui.Button(new Rectangle(x, y, cw, 30), "TOGGLE ABILITY", enabled: IsOnline))
        {
            string? code = CleanAbilityCode();
            if (code is not null) Send(new ToggleAbilityAction(code), "Queued: toggle ability.");
        }
        y += 50;
        FieldLabel(x, y, "Target monster ID");
        Gui.TextField(new Rectangle(x, y + 22, cw, 28), "monster-id", ref _monsterId, "unsigned monster ID");
        y += 65;
        if (Gui.Button(new Rectangle(x, y, cw, 30), "CAST ON MONSTER", enabled: IsOnline))
        {
            string? code = CleanAbilityCode();
            if (code is null) return;
            if (!ulong.TryParse(_monsterId, NumberStyles.None, CultureInfo.InvariantCulture, out ulong monsterId))
                _status = "Invalid target ID: enter a non-negative integer.";
            else
                Send(new CastAbilityAction(code, monsterId), "Queued: cast request.");
        }
    }

    private static void DrawLogs(Rectangle r, bool online)
    {
        float x = r.X + 13, y = r.Y + 12, cw = r.Width - 26;
        SectionTitle(x, y, "COMMAND LOG", "SERVER FEEDBACK IS WRITTEN TO THE GAME CONSOLE");
        y += 60;
        InfoTile(new Rectangle(x, y, cw, 57), "RUNTIME", online ? "REGISTERED" : "NOT CONNECTED", online ? Green : Red);
        y += 76;
        Gui.TextSized(x, y, "Latest local action", 10, GoldBright);
        y += 21;
        Rl.DrawRectangleRec(new Rectangle(x, y, cw, 52), Backdrop);
        Rl.DrawRectangleLinesEx(new Rectangle(x, y, cw, 52), 1f, GoldMuted);
        Gui.TextSized(x + 8, y + 8, Gui.FitText(_status, cw - 16), 11, Text);
        y += 68;
        if (Gui.Button(new Rectangle(x, y, cw, 31), "REQUEST FULL DASHBOARD", enabled: online))
            Send(new PrintAdminDashboardAction(), "Queued: dashboard request.");
        y += 44;
        Gui.TextSized(x, y, "Reducer commits, failures and table changes appear in the host console.", 10, Muted);
    }

    private static void SectionTitle(float x, float y, string title, string subtitle)
    {
        Gui.TextSized(x, y, title, 16, GoldBright, bold: true);
        Gui.TextSized(x, y + 23, subtitle, 9, Muted);
        Rl.DrawRectangle((int)x, (int)y + 42, 100, 1, GoldMuted);
    }

    private static void FieldLabel(float x, float y, string label) => Gui.TextSized(x, y + 3, label, 11, Text);

    private static void InfoTile(Rectangle r, string heading, string value, Color valueColor)
    {
        Rl.DrawRectangleRec(r, Backdrop);
        Rl.DrawRectangleLinesEx(r, 1f, GoldMuted);
        Gui.TextSized(r.X + 9, r.Y + 8, heading, 9, Muted);
        Gui.TextSized(r.X + 9, r.Y + 27, value, 14, valueColor, bold: true);
    }

    private static bool IsOnline => RiftWorldAdminServiceRegistry.Current is { IsDisposed: false };

    private static string? CleanAbilityCode()
    {
        string value = _abilityCode.Trim();
        if (value.Length == 0)
        {
            _status = "Enter an ability code first.";
            return null;
        }
        return value;
    }

    private static string OnOff(bool value) => value ? "ON" : "OFF";

    private static void Send(RiftWorldAdminCommand command, string success)
    {
        var service = RiftWorldAdminServiceRegistry.Current;
        if (service is null || service.IsDisposed)
        {
            _status = "Runtime offline: connect to SpacetimeDB first.";
            return;
        }

        bool accepted = service.Enqueue(command);
        _status = accepted ? success : "Queue unavailable: command was not accepted.";
    }
}
