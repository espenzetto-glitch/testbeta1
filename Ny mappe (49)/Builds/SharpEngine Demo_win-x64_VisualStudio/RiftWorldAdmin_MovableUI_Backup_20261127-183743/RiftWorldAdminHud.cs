#nullable enable
using System;
using System.Globalization;
using System.Numerics;
using Raylib_cs;
using SharpEngine.Graphics3D;
using SharpEngine.Graphics3D.Editor;
using Rl = Raylib_cs.Raylib;

/// <summary>
/// Screen-space MMORPG-style RiftWorld admin panel. Draw from the Game3D DrawHud
/// callback so it overlays either 2D or 3D scene content without changing cameras.
/// It uses SharpEngine's existing immediate-mode Gui system and the shared command union.
/// </summary>
public static class RiftWorldAdminHud
{
    private enum Page { Overview, World, Waves, Abilities, Logs }

    private static bool _visible = true;
    private static Page _page = Page.Overview;
    private static float _waveCount = 5f;
    private static float _damageMultiplier = 100f;
    private static bool _bossesEnabled = true;
    private static bool _respawnEnabled = true;
    private static bool _abilityEnabled = true;
    private static string _abilityCode = "mend";
    private static string _monsterId = "0";
    private static string _status = "Ready. F8 toggles this panel.";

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

    /// <summary>Whether the panel is currently visible. Can also be controlled by game code.</summary>
    public static bool Visible
    {
        get => _visible;
        set => _visible = value;
    }

    /// <summary>Draw once per frame from the host application's existing DrawHud(World) callback.</summary>
    public static void Draw(World world)
    {
        if (world is null) return;

        // A standalone player has no AdminEditor.Update(), so it must begin the shared GUI frame here.
        // In editor mode AdminEditor.Update() already called Gui.BeginFrame() before this callback.
        if (GameProject.IsPlayer)
            Gui.BeginFrame();

        if (!Gui.WantsKeyboard && Rl.IsKeyPressed(KeyboardKey.F8))
            _visible = !_visible;

        // Keep the authoring editor unobstructed. Show this overlay while playing or in a player build.
        if (!_visible || (!GameProject.IsPlayer && AdminEditor.Visible && !world.PlayMode))
            return;

        Gui.BeginUi();
        try
        {
            DrawWindow();
        }
        finally
        {
            Gui.EndUi();
        }

        // Finish any shared immediate-mode UI work after our widgets have been submitted.
        Gui.EndFrame();
    }

    private static void DrawWindow()
    {
        float sw = Gui.ScreenWidth;
        float sh = Gui.ScreenHeight;
        float w = MathF.Min(590f, sw - 28f);
        float h = MathF.Min(510f, sh - 28f);
        if (w < 390f || h < 330f) return;

        // Right-side floating manager, inspired by classic fantasy MMORPG inventory/control windows.
        float x = sw - w - 14f;
        float y = MathF.Max(14f, (sh - h) * 0.5f);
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
        Gui.TextSized(x + 53, y + 29, "WORLD ADMINISTRATION", 10, GoldBright);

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

        string[] labels = { "Overview", "World Rules", "Waves & Bosses", "Abilities", "Command Log" };
        Page[] pages = { Page.Overview, Page.World, Page.Waves, Page.Abilities, Page.Logs };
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
        }

        float footerY = y + h - 37;
        Rl.DrawRectangleRec(new Rectangle(x + 1, footerY, w - 2, 36), Header);
        Rl.DrawRectangleRec(new Rectangle(x + 1, footerY, w - 2, 1), GoldMuted);
        var statusColor = _status.StartsWith("Queued", StringComparison.OrdinalIgnoreCase) ? Green : Muted;
        Gui.TextSized(x + 13, footerY + 10, Gui.FitText(_status, w - 145), 10, statusColor);
        Gui.TextSized(x + w - 108, footerY + 10, "F8  HIDE PANEL", 9, GoldBright);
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
