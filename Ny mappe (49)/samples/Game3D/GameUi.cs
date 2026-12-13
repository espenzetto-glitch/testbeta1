using System.Globalization;
using System.Numerics;
using Raylib_cs;
using SharpEngine.Graphics3D;
using SpacetimeDB.Types;
using Rl = Raylib_cs.Raylib;

namespace RiftWorld.Net;

public sealed class GameUi
{
    const int Slots = 10;
    const int CdMs = 1200;
    static readonly string AdminHex = (Environment.GetEnvironmentVariable("RIFTWORLD_ADMIN_IDENTITY")
        ?? "c2002f0e1ef63349abf36a308e0acf144c34ceeda0ab2b4fc5f057e096da3c9f").ToLowerInvariant();

    static readonly Color CBg = new Color(12, 16, 28, 235);
    static readonly Color CHead = new Color(30, 38, 62, 255);
    static readonly Color CGold = new Color(201, 169, 97, 255);
    static readonly Color CGoldDim = new Color(110, 92, 58, 255);
    static readonly Color CTxt = new Color(232, 228, 214, 255);
    static readonly Color CDim = new Color(140, 140, 150, 255);
    static readonly Color CBtn = new Color(34, 42, 68, 255);
    static readonly Color CBtnHot = new Color(52, 64, 100, 255);
    static readonly Color CBtnOn = new Color(80, 64, 30, 255);
    static readonly Color CDark = new Color(8, 10, 18, 255);
    static readonly Color CRed = new Color(190, 50, 50, 255);
    static readonly Color CGreen = new Color(70, 170, 80, 255);
    static readonly Color CBlue = new Color(60, 110, 200, 255);
    static readonly Color CEdit = new Color(255, 220, 60, 255);

    sealed class Fld
    {
        public string Name, Val; public char Kind; public bool Ro;
        public Fld(string n, string v, char k, bool ro = false) { Name = n; Val = v; Kind = k; Ro = ro; }
    }
    sealed class Row { public string Key = "", Title = ""; public List<Fld> F = new(); }
    sealed class Win { public string Name = ""; public float X, Y, S = 1f, W, H; public bool Show, TitleDrag, Placed; }

    static readonly string[] TabNames = { "World", "Abilities", "Players", "Monsters", "Rifts", "Inventory", "WorldStream" };
    static readonly string[] Tables = { "world", "ability", "player", "monster", "rift", "inventory", "worldstream" };

    readonly Dictionary<string, Win> _w = new();
    readonly List<string> _order = new();

    Vector2 _g, _m; bool _lmb, _rmb, _lmbRaw, _rmbRaw; float _wheel;
    readonly string?[] _slot = new string?[Slots];
    readonly KeyboardKey[] _key = { KeyboardKey.One, KeyboardKey.Two, KeyboardKey.Three, KeyboardKey.Four, KeyboardKey.Five,
        KeyboardKey.Six, KeyboardKey.Seven, KeyboardKey.Eight, KeyboardKey.Nine, KeyboardKey.Zero };
    readonly HashSet<string> _removed = new();
    readonly Dictionary<string, DateTime> _cd = new();
    bool _loaded, _admin, _spell, _edit, _out, _logoutReq;
    int _rebind = -1, _selSlot = -1, _tab, _scroll, _spScroll;
    string _sel = "", _confirm = "", _msg = "", _name = NetClient.PlayerName; double _msgT;
    ulong _target; string _targetPlayerIdentity = ""; long _lastMove, _lastAtk;
    Win? _drag; Vector2 _dOff; string _chat = ""; bool _chatFocus;
    public bool BlocksWorldMovement { get; private set; } = true; // RIFTWORLD_3D_MOVEMENT_INPUT_OWNER_V1
    bool _plots, _myPlotsOnly;
    string _selectedPlotId = "";
    int _plotScroll;
    bool _plotGateEntryPending;
    string _pendingPlotGatePlotId = string.Empty;
    string _pendingPlotGateSceneId = string.Empty;
    DateTime _pendingPlotGateStartedUtc;
    private bool _physicalGateEntryPending;
    private static GameUi? _physicalGateUi;

    public GameUi()
    {
        _physicalGateUi = this;
        ScenePortal.ServerAdmissionRequested -= OnPhysicalPlotGateAdmissionRequested;
        ScenePortal.ServerAdmissionRequested += OnPhysicalPlotGateAdmissionRequested;
        Add("player", 340, 96, false); // RIFTWORLD_PLAYER_FULL_STATS_HUD_V1
        Add("target", 280, 74, false);
        Add("bar", 594, 72, false);
        Add("spell", 360, 460, true); Add("admin", 760, 530, true); Add("menu", 410, 34, false); Add("chat", 420, 220, false); Add("plots", 640, 500, true);
    }
    void Add(string n, float w, float h, bool title) { _w[n] = new Win { Name = n, W = w, H = h, TitleDrag = title }; _order.Add(n); }

    static string Dir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RiftWorld");
    static string BindPath => Path.Combine(Dir, "keybinds-" + NetClient.Profile + ".txt");
    static string LayoutPath => Path.Combine(Dir, "ui-layout-" + NetClient.Profile + ".txt");

    void Load()
    {
        try
        {
            if (!File.Exists(BindPath)) return;
            foreach (var line in File.ReadAllLines(BindPath))
            {
                var p = line.Split('|');
                if (p.Length != 3 || !int.TryParse(p[0], out int i) || i < 0 || i >= Slots) continue;
                if (p[1].Length > 0) _slot[i] = p[1];
                if (int.TryParse(p[2], out int k)) _key[i] = (KeyboardKey)k;
            }
        }
        catch { }
    }
    void Save()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllLines(BindPath, Enumerable.Range(0, Slots).Select(i => i + "|" + (_slot[i] ?? "") + "|" + (int)_key[i]));
        }
        catch { }
    }
    void LoadLayout()
    {
        try
        {
            if (!File.Exists(LayoutPath)) return;
            foreach (var line in File.ReadAllLines(LayoutPath))
            {
                var p = line.Split('|');
                if (p.Length != 4 || !_w.TryGetValue(p[0], out var w)) continue;
                if (float.TryParse(p[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var x) &&
                    float.TryParse(p[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var y) &&
                    float.TryParse(p[3], NumberStyles.Float, CultureInfo.InvariantCulture, out var s))
                { w.X = x; w.Y = y; w.S = Math.Clamp(s, 0.5f, 3f); w.Placed = true; }
            }
        }
        catch { }
    }
    void SaveLayout()
    {
        try
        {
            Directory.CreateDirectory(Dir);
            File.WriteAllLines(LayoutPath, _w.Values.Where(w => w.Placed).Select(w => string.Join("|", w.Name,
                w.X.ToString(CultureInfo.InvariantCulture), w.Y.ToString(CultureInfo.InvariantCulture), w.S.ToString(CultureInfo.InvariantCulture))));
        }
        catch { }
    }
    void ResetLayout()
    {
        foreach (var w in _w.Values) { w.Placed = false; w.S = 1f; }
        try { if (File.Exists(LayoutPath)) File.Delete(LayoutPath); } catch { }
    }

    void Defaults(int sw, int sh)
    {
        foreach (var w in _w.Values)
        {
            if (!w.Placed)
            {
                switch (w.Name)
                {
                    case "player": w.X = sw / 2f - 320; w.Y = 10; break;
                    case "target": w.X = sw / 2f + 40; w.Y = 10; break;
                    case "bar": w.X = (sw - w.W) / 2f; w.Y = sh - w.H - 24; break;
                    case "spell": w.X = 20; w.Y = 90; break;
                    case "plots": w.X = Math.Max(20, (sw - w.W) * 0.5f); w.Y = Math.Max(45, (sh - w.H) * 0.5f); break;
                    case "admin": w.X = (sw - w.W) / 2f; w.Y = 60; break;
                    case "menu": w.X = 10; w.Y = sh - 44; break;
                    case "chat": w.X = 10; w.Y = sh - 290; break;
                }
                w.Placed = true;
            }
            w.X = Math.Clamp(w.X, -w.W * w.S + 40, Math.Max(40, sw - 40));
            w.Y = Math.Clamp(w.Y, 0, Math.Max(0, sh - 30));
        }
    }

    // ---- per-window drawing space: every window draws at local (0,0), scaled and placed by Begin() ----
    void Plain() { _m = _g; _lmb = _lmbRaw; _rmb = _rmbRaw; }
    void Begin(Win w)
    {
        _m = (_g - new Vector2(w.X, w.Y)) / w.S;
        _lmb = _lmbRaw && !(_edit && w.Name != "menu");
        _rmb = _rmbRaw && !_edit;
        Rl.BeginMode2D(new Camera2D { Offset = new Vector2(w.X, w.Y), Target = Vector2.Zero, Rotation = 0f, Zoom = w.S });
    }
    void End() { Rl.EndMode2D(); Plain(); }

    void HandleDrag(int sw, int sh)
    {
        var vis = _order.Select(n => _w[n]).Where(w => w.Show).Reverse().ToList();
        if (_drag == null && _lmbRaw)
        {
            foreach (var w in vis)
            {
                var r = new Rectangle(w.X, w.Y, w.W * w.S, w.H * w.S);
                if (!Rl.CheckCollisionPointRec(_g, r)) continue;
                bool inTitle = w.TitleDrag && Rl.CheckCollisionPointRec(_g, new Rectangle(w.X, w.Y, w.W * w.S - 36 * w.S, 30 * w.S));
                if (_edit || inTitle) { _drag = w; _dOff = _g - new Vector2(w.X, w.Y); }
                break;
            }
        }
        if (_drag != null)
        {
            if (Rl.IsMouseButtonDown(MouseButton.Left))
            {
                _drag.X = Math.Clamp(_g.X - _dOff.X, -_drag.W * _drag.S + 40, sw - 40);
                _drag.Y = Math.Clamp(_g.Y - _dOff.Y, 0, sh - 30);
            }
            else { _drag = null; SaveLayout(); }
        }
        if (_edit && _drag == null && _wheel != 0)
            foreach (var w in vis)
                if (Rl.CheckCollisionPointRec(_g, new Rectangle(w.X, w.Y, w.W * w.S, w.H * w.S)))
                { w.S = Math.Clamp(w.S * (1f + _wheel * 0.1f), 0.5f, 3f); SaveLayout(); break; }
    }

    void Say(string s) { _msg = s; _msgT = Rl.GetTime(); }
    static bool IsAdmin(NetClient net) =>
        net.Identity.Replace("0x", "").Equals(AdminHex.Replace("0x", ""), StringComparison.OrdinalIgnoreCase);

    // ---- widgets ----
    bool Hit(Rectangle r) => !RiftWorldPlotOwnerStudio.IsOpen && !global::Game3D.RiftWorldPlotOwnerWorkspace.IsOpen && Rl.CheckCollisionPointRec(_m, r);

    void Panel(Rectangle r, string? title)
    {
        Rl.DrawRectangleRec(r, CBg);
        Rl.DrawRectangleLinesEx(r, 2, CGold);
        Rl.DrawRectangleLinesEx(new Rectangle(r.X + 4, r.Y + 4, r.Width - 8, r.Height - 8), 1, CGoldDim);
        if (title != null)
        {
            Rl.DrawRectangleRec(new Rectangle(r.X + 2, r.Y + 2, r.Width - 4, 28), CHead);
            Rl.DrawText(title, (int)r.X + 12, (int)r.Y + 8, 16, CGold);
        }
    }

    bool Btn(Rectangle r, string t, bool on = true, bool active = false)
    {
        bool hot = on && Hit(r);
        Rl.DrawRectangleRec(r, !on ? CDark : active ? CBtnOn : hot ? CBtnHot : CBtn);
        Rl.DrawRectangleLinesEx(r, 1, on ? CGold : CGoldDim);
        int w = Rl.MeasureText(t, 14);
        Rl.DrawText(t, (int)(r.X + (r.Width - w) / 2), (int)(r.Y + (r.Height - 14) / 2), 14, on ? CTxt : CDim);
        return on && hot && _lmb;
    }

    void Bar(Rectangle r, float frac, Color c, string text)
    {
        frac = Math.Clamp(frac, 0f, 1f);
        Rl.DrawRectangleRec(r, CDark);
        Rl.DrawRectangleRec(new Rectangle(r.X + 1, r.Y + 1, (r.Width - 2) * frac, r.Height - 2), c);
        Rl.DrawRectangleLinesEx(r, 1, CGold);
        int w = Rl.MeasureText(text, 12);
        Rl.DrawText(text, (int)(r.X + (r.Width - w) / 2), (int)(r.Y + (r.Height - 12) / 2), 12, CTxt);
    }

    static string KeyLabel(KeyboardKey k)
    {
        int v = (int)k;
        return v >= 48 && v <= 57 ? ((char)v).ToString() : k.ToString();
    }

    void TextInput(ref string s, int max)
    {
        int ch;
        while ((ch = Rl.GetCharPressed()) > 0)
            if (ch >= 32 && ch < 127 && s.Length < max) s += (char)ch;
        if (Rl.IsKeyPressed(KeyboardKey.Backspace) && s.Length > 0) s = s[..^1];
    }

    // ---- targeting / casting ----
    static long Dist(PlayerCharacter me, Monster m) { long dx = (long)m.X - me.X, dy = (long)m.Y - me.Y; return dx * dx + dy * dy; }
    static long Dist(PlayerCharacter me, PlayerCharacter other) { long dx = (long)other.X - me.X, dy = (long)other.Y - me.Y; return dx * dx + dy * dy; }

    PlayerCharacter? SelectedPlayer(NetClient net)
    {
        if (_targetPlayerIdentity.Length == 0 || net.Conn == null) return null;
        foreach (var p in net.Conn.Db.PlayerCharacter.Iter())
        {
            string identity = p.Identity.ToString();
            if (identity == _targetPlayerIdentity && identity != net.Identity && p.Health > 0)
                return p;
        }
        _targetPlayerIdentity = "";
        return null;
    }

    void CyclePlayerTarget(NetClient net, PlayerCharacter me)
    {
        if (net.Conn == null) return;
        var players = net.Conn.Db.PlayerCharacter.Iter()
            .Where(p => p.Health > 0 && p.Identity.ToString() != net.Identity)
            .OrderBy(p => Dist(me, p))
            .ToList();

        if (players.Count == 0)
        {
            _targetPlayerIdentity = "";
            Say("No other living players are available.");
            return;
        }

        int index = players.FindIndex(p => p.Identity.ToString() == _targetPlayerIdentity);
        var next = players[(index + 1 + players.Count) % players.Count];
        _targetPlayerIdentity = next.Identity.ToString();
        Say("Player target: " + next.Name);
    }

    Monster? Target(NetClient net, PlayerCharacter me)
    {
        Monster? best = null; long bd = long.MaxValue;
        foreach (var m in net.Conn!.Db.Monster.Iter())
        {
            if (!m.IsAlive) continue;
            if (m.Id == _target) return m;
            long d = Dist(me, m);
            if (d < bd) { bd = d; best = m; }
        }
        _target = best?.Id ?? 0;
        return best;
    }

    void CycleTarget(NetClient net, PlayerCharacter me)
    {
        var list = net.Conn!.Db.Monster.Iter().Where(m => m.IsAlive).OrderBy(m => Dist(me, m)).ToList();
        if (list.Count == 0) { _target = 0; return; }
        int idx = list.FindIndex(m => m.Id == _target);
        _target = list[(idx + 1) % list.Count].Id;
    }

    AbilityDefinition? Def(NetClient net, string code) =>
        net.Conn!.Db.AbilityDefinition.Iter().FirstOrDefault(a => a.Code == code);

    void Cast(NetClient net, PlayerCharacter me, int i)
    {
        var code = _slot[i]; if (code == null) return;
        var def = Def(net, code); if (def == null) return;
        if (!def.Enabled) { Say(def.Name + " is disabled by the admin."); return; }
        if (_cd.TryGetValue(code, out var until) && DateTime.UtcNow < until) return;
        if (def.IsHealing)
        {
            net.Cast(code, 0UL);
        }
        else if (_targetPlayerIdentity.Length > 0)
        {
            var playerTarget = SelectedPlayer(net);
            if (playerTarget == null) { Say("Selected player is no longer available."); return; }
            net.CastPlayer(code, playerTarget.Identity);
        }
        else
        {
            var t = Target(net, me);
            if (t == null) { Say("No target. Press T for monsters or Y for players."); return; }
            net.Cast(code, t.Id);
        }
        _cd[code] = DateTime.UtcNow.AddMilliseconds(CdMs);
    }

    void DoLogout(NetClient net)
    {
        net.Logout();
        _out = true; _spell = false; _admin = false; _edit = false; _target = 0; _targetPlayerIdentity = ""; _rebind = -1; _drag = null;
    }

    // ---- main entry: call once per frame ----
    public void Frame(NetClient net)
    {
        _g = Rl.GetMousePosition();
        _lmbRaw = Rl.IsMouseButtonPressed(MouseButton.Left);
        _rmbRaw = Rl.IsMouseButtonPressed(MouseButton.Right);
        _wheel = Rl.GetMouseWheelMove();
        int sw = Rl.GetScreenWidth(), sh = Rl.GetScreenHeight();
        if (!_loaded) { Load(); LoadLayout(); _loaded = true; }
        Defaults(sw, sh);
        Plain();

        if (_out) { DrawLogin(net, sw, sh); return; }
        if (!net.Ready || net.Conn == null) { DrawConnecting(net, sw, sh); return; }

        var c = net.Conn;
        bool admin = IsAdmin(net);
        if (!admin) _admin = false;
        var me = net.Me();
        bool inWorld = me != null;

        // Register all known plot destinations before player hotkeys/scene cycling run.
        if (inWorld)
        {
            foreach (var plot in c.Db.WorldPlotParcel.Iter())
                ScenePortal.RegisterServerGatedScene(plot.PlotId, plot.SceneId);
        }

        if (!RiftWorldPlotOwnerStudio.IsOpen && Rl.IsKeyPressed(KeyboardKey.F9)) _edit = !_edit;
        if (!RiftWorldPlotOwnerStudio.IsOpen && admin && Rl.IsKeyPressed(KeyboardKey.F10)) _admin = !_admin;
        if (!RiftWorldPlotOwnerStudio.IsOpen && inWorld && _rebind < 0 && Rl.IsKeyPressed(KeyboardKey.B)) _spell = !_spell;
        if (!inWorld) _spell = false;
        if (!inWorld) _plots = false;

        _w["player"].Show = _w["target"].Show = _w["bar"].Show = inWorld;
        _w["chat"].Show = inWorld; _w["spell"].Show = _spell; _w["admin"].Show = _admin; _w["menu"].Show = true; _w["plots"].Show = _plots;
        if (!RiftWorldPlotOwnerStudio.IsOpen) HandleDrag(sw, sh);
        Plain();

        if (inWorld)
        {
            var learned = new HashSet<string>();
            foreach (var pa in c.Db.PlayerAbility.Iter())
                if (pa.Owner.ToString() == net.Identity) learned.Add(pa.AbilityCode);
            bool changed = false;
            for (int i = 0; i < Slots; i++)
                if (_slot[i] != null && !learned.Contains(_slot[i]!)) { _slot[i] = null; changed = true; }
            foreach (var code in learned.OrderBy(x => x))
            {
                if (_slot.Contains(code) || _removed.Contains(code)) continue;
                int free = Array.IndexOf(_slot, null);
                if (free >= 0) { _slot[free] = code; changed = true; }
            }
            if (changed) Save();

            BlocksWorldMovement = !inWorld || _chatFocus || _edit || _spell || _admin || _rebind >= 0 || RiftWorldPlotOwnerStudio.IsOpen;
            if (!_edit)
            {
                if (_rebind >= 0 && !RiftWorldPlotOwnerStudio.IsOpen)
                {
                    int k = Rl.GetKeyPressed();
                    if (k != 0)
                    {
                        if (k != (int)KeyboardKey.Escape) { _key[_rebind] = (KeyboardKey)k; Save(); }
                        _rebind = -1;
                    }
                }
                else if (!_chatFocus && !RiftWorldPlotOwnerStudio.IsOpen) HandleKeys(net, me!);
            }

            Begin(_w["player"]); DrawPlayerFrame(me!); End();
            if (!RiftWorldPlotOwnerStudio.IsOpen)
            {
                Begin(_w["target"]); DrawTargetFrame(net, me!); End();
                Begin(_w["bar"]); DrawActionBar(net, me!); End();
                Begin(_w["chat"]); DrawChat(net); End();
            }
            ProcessPendingPlotGateEntry(net);
            if (!RiftWorldPlotOwnerStudio.IsOpen && _plots) { Begin(_w["plots"]); DrawPlotMarketplace(net, me!); End(); }
            if (!RiftWorldPlotOwnerStudio.IsOpen && _spell) { Begin(_w["spell"]); DrawSpellbook(net, me!, learned); End(); }
        }
        else DrawEnter(net, sw, sh);

        if (_admin && !RiftWorldPlotOwnerStudio.IsOpen) { Begin(_w["admin"]); DrawAdmin(net); End(); }
        DrawMenu(inWorld, admin);
        if (_edit && !RiftWorldPlotOwnerStudio.IsOpen) DrawEditOverlay(sw, sh);

        if (_rebind >= 0)
        {
            string t = "Press a key for slot " + (_rebind + 1) + "   (Esc = cancel)";
            int w = Rl.MeasureText(t, 20);
            Rl.DrawRectangle(sw / 2 - w / 2 - 14, sh / 2 - 60, w + 28, 40, CBg);
            Rl.DrawText(t, sw / 2 - w / 2, sh / 2 - 50, 20, CGold);
        }
        if (_msg.Length > 0 && Rl.GetTime() - _msgT < 3.5)
        {
            int w = Rl.MeasureText(_msg, 18);
            Rl.DrawText(_msg, sw / 2 - w / 2, sh - 150, 18, CGold);
        }
        if (_logoutReq) { _logoutReq = false; DoLogout(net); }

        // RIFTWORLD_PLOT_OWNER_STUDIO_UI_V1
        // RIFTWORLD_PLOT_OWNER_STUDIO_CALL_V1
        RiftWorldPlotOwnerStudio.Draw(net);
    }

    void HandleKeys(NetClient net, PlayerCharacter me)
    {
        long now = Environment.TickCount64;
        // RIFTWORLD_3D_MOVEMENT_INPUT_OWNER_V1: PlayerController owns local WASD movement; Program syncs it to the server.
        if (Rl.IsKeyPressed(KeyboardKey.T)) { _targetPlayerIdentity = ""; CycleTarget(net, me); }
        if (Rl.IsKeyPressed(KeyboardKey.Y)) CyclePlayerTarget(net, me);
        if (Rl.IsKeyDown(KeyboardKey.LeftControl) && now - _lastAtk > 250)
        {
            _lastAtk = now;
            var t = Target(net, me);
            if (t != null) net.Attack(t.Id); else Say("No target.");
        }
        for (int i = 0; i < Slots; i++)
            if (Rl.IsKeyPressed(_key[i])) Cast(net, me, i);
    }

    // ---- login / enter screens (screen space) ----
    void DrawLogin(NetClient net, int sw, int sh)
    {
        var r = new Rectangle(sw / 2f - 180, sh / 2f - 80, 360, 160);
        Panel(r, "RIFTWORLD");
        Rl.DrawText("You are logged out.", (int)r.X + 20, (int)r.Y + 50, 16, CTxt);
        Rl.DrawText("Your character is saved on the server.", (int)r.X + 20, (int)r.Y + 74, 13, CDim);
        if (Btn(new Rectangle(r.X + 20, r.Y + 108, 320, 32), "LOG IN", true, true)) { net.Connect(); _out = false; }
    }

    void DrawConnecting(NetClient net, int sw, int sh)
    {
        var r = new Rectangle(sw / 2f - 220, sh / 2f - 60, 440, 120);
        Panel(r, "RIFTWORLD");
        string s = net.Status.Length > 60 ? net.Status.Substring(0, 60) + ".." : net.Status;
        Rl.DrawText(s, (int)r.X + 20, (int)r.Y + 48, 16, CTxt);
        if (net.Status.Contains("rror") || net.Status.StartsWith("Disconnected") || net.Status == "Not connected")
            if (Btn(new Rectangle(r.X + 20, r.Y + 76, 120, 28), "Retry")) net.Connect();
    }

    void DrawEnter(NetClient net, int sw, int sh)
    {
        var r = new Rectangle(sw / 2f - 190, sh / 2f - 100, 380, 200);
        Panel(r, "RIFTWORLD   -   ENTER THE WORLD");
        Rl.DrawText("Character name", (int)r.X + 16, (int)r.Y + 44, 14, CDim);
        var f = new Rectangle(r.X + 16, r.Y + 64, 348, 28);
        Rl.DrawRectangleRec(f, CDark); Rl.DrawRectangleLinesEx(f, 1, CGold);
        TextInput(ref _name, 16);
        string caret = ((int)(Rl.GetTime() * 2) % 2 == 0) ? "_" : "";
        Rl.DrawText(_name + caret, (int)f.X + 8, (int)f.Y + 6, 16, CTxt);
        if (Btn(new Rectangle(r.X + 16, r.Y + 104, 348, 34), "ENTER THE WORLD", _name.Trim().Length > 0, true))
            net.Enter(_name.Trim());
        if (Btn(new Rectangle(r.X + 16, r.Y + 156, 100, 26), "Log out")) _logoutReq = true;
    }

    // ---- HUD windows (local coordinates) ----
    // RIFTWORLD_PLAYER_FULL_STATS_HUD_V1
    // The PlayerCharacter schema currently supplies every value shown here:
    // name, class, level, health, max health, total XP, gold and world X/Y.
    void DrawPlayerFrame(PlayerCharacter me)
    {
        Panel(new Rectangle(0, 0, 340, 96), null);
        Rl.DrawText(me.Name + "  -  Lv " + me.Level + " " + me.ClassName, 10, 8, 16, CGold);
        Bar(new Rectangle(10, 30, 320, 16), me.Health / (float)Math.Max(1u, me.MaxHealth), CGreen,
            me.Health + " / " + me.MaxHealth + " HP");
        Rl.DrawText("XP " + me.Experience.ToString(CultureInfo.InvariantCulture) +
            "    GOLD " + me.Gold.ToString("N0", CultureInfo.InvariantCulture), 10, 52, 14, CTxt);
        Rl.DrawText("WORLD POSITION  X " + me.X + "   Y " + me.Y, 10, 74, 12, CDim);
    }

    void DrawTargetFrame(NetClient net, PlayerCharacter me)
    {
        Panel(new Rectangle(0, 0, 280, 74), null);
        var playerTarget = SelectedPlayer(net);
        if (playerTarget != null)
        {
            Rl.DrawText(playerTarget.Name + "  -  Lv " + playerTarget.Level + "  [PLAYER]", 10, 8, 16, CGold);
            Bar(new Rectangle(10, 30, 260, 16), playerTarget.Health / (float)Math.Max(1u, playerTarget.MaxHealth), CRed,
                playerTarget.Health + " / " + playerTarget.MaxHealth);
            Rl.DrawText("Distance " + (int)Math.Sqrt(Dist(me, playerTarget)) + "   (Y = next player)", 10, 52, 14, CTxt);
            return;
        }

        var t = Target(net, me);
        if (t == null) { Rl.DrawText("No target   (T = monster, Y = player)", 10, 28, 14, CDim); return; }
        Rl.DrawText(t.Name + "  -  Lv " + t.Level + (t.IsBoss ? "  [BOSS]" : ""), 10, 8, 16, t.IsBoss ? CRed : CGold);
        Bar(new Rectangle(10, 30, 260, 16), t.Health / (float)Math.Max(1u, t.MaxHealth), CRed, t.Health + " / " + t.MaxHealth);
        Rl.DrawText("Distance " + (int)Math.Sqrt(Dist(me, t)) + "   (Y = player)", 10, 52, 14, CTxt);
    }

    void DrawActionBar(NetClient net, PlayerCharacter me)
    {
        const int size = 52, gap = 6;
        Panel(new Rectangle(0, 0, 594, 72), null);
        for (int i = 0; i < Slots; i++)
        {
            var r = new Rectangle(10 + i * (size + gap), 10, size, size);
            var code = _slot[i];
            var def = code != null ? Def(net, code) : null;
            Rl.DrawRectangleRec(r, CDark);
            if (def != null)
            {
                var ic = def.IsHealing ? CGreen : CBlue;
                if (!def.Enabled) ic = new Color(70, 70, 70, 255);
                Rl.DrawRectangleRec(new Rectangle(r.X + 4, r.Y + 4, size - 8, size - 8), ic);
                string ini = def.Name.Length > 0 ? def.Name.Substring(0, 1).ToUpperInvariant() : "?";
                Rl.DrawText(ini, (int)r.X + 19, (int)r.Y + 12, 26, CTxt);
                string nm = def.Name.Length > 8 ? def.Name.Substring(0, 8) : def.Name;
                Rl.DrawText(nm, (int)r.X + 3, (int)r.Y + size - 14, 11, CTxt);
                if (_cd.TryGetValue(code!, out var until))
                {
                    double rem = (until - DateTime.UtcNow).TotalMilliseconds;
                    if (rem > 0)
                    {
                        Rl.DrawRectangleRec(new Rectangle(r.X, r.Y, size, (float)(size * Math.Min(1.0, rem / CdMs))), new Color(0, 0, 0, 160));
                        Rl.DrawText((rem / 1000.0).ToString("0.0"), (int)r.X + 14, (int)r.Y + 18, 16, CGold);
                    }
                }
            }
            bool sel = _spell && _selSlot == i;
            Rl.DrawRectangleLinesEx(r, sel ? 3 : 2, sel ? CTxt : (_rebind == i ? CRed : CGold));
            Rl.DrawText(KeyLabel(_key[i]), (int)r.X + 4, (int)r.Y + 2, 14, CGold);

            if (Hit(r))
            {
                if (_lmb) { if (_spell) _selSlot = i; else Cast(net, me, i); }
                if (_rmb) _rebind = i;
                if (def != null)
                    Rl.DrawText(def.Name + "  (" + (def.IsHealing ? "Heal " : "Dmg ") + def.Power + ")  - right-click = rebind key", (int)r.X, -22, 14, CTxt);
            }
        }
    }

    void DrawSpellbook(NetClient net, PlayerCharacter me, HashSet<string> learned)
    {
        var w = new Rectangle(0, 0, 360, 460);
        Panel(w, "SPELLBOOK   (B closes)");
        if (Btn(new Rectangle(w.Width - 30, 4, 22, 22), "X")) _spell = false;
        Rl.DrawText(_selSlot >= 0 ? "Selected slot: " + (_selSlot + 1) + " [" + KeyLabel(_key[_selSlot]) + "]" : "Click a bar slot to choose where to bind",
            12, 38, 14, CTxt);
        if (_selSlot >= 0 && Btn(new Rectangle(w.Width - 110, 34, 98, 22), "Clear slot"))
        {
            if (_slot[_selSlot] != null) _removed.Add(_slot[_selSlot]!);
            _slot[_selSlot] = null; Save();
        }
        var defs = net.Conn!.Db.AbilityDefinition.Iter().OrderBy(a => a.RequiredLevel).ThenBy(a => a.Code).ToList();
        const int per = 8;
        if (Hit(w) && !_edit) _spScroll -= (int)_wheel;
        _spScroll = Math.Clamp(_spScroll, 0, Math.Max(0, defs.Count - per));
        for (int i = 0; i < per && i + _spScroll < defs.Count; i++)
        {
            var a = defs[i + _spScroll];
            var r = new Rectangle(10, 64 + i * 48, w.Width - 20, 44);
            Rl.DrawRectangleRec(r, CDark);
            Rl.DrawRectangleLinesEx(r, 1, CGoldDim);
            Rl.DrawText(a.Name + (a.Enabled ? "" : "  (disabled)"), (int)r.X + 8, (int)r.Y + 5, 16, a.Enabled ? CGold : CDim);
            Rl.DrawText("Lv " + a.RequiredLevel + "   " + (a.IsHealing ? "Heal " : "Damage ") + a.Power, (int)r.X + 8, (int)r.Y + 25, 13, CTxt);
            bool has = learned.Contains(a.Code);
            if (!has)
            {
                if (Btn(new Rectangle(r.X + r.Width - 84, r.Y + 10, 76, 24), "Learn", a.Enabled && me.Level >= a.RequiredLevel))
                    try { net.Conn!.Reducers.LearnAbility(a.Code); } catch (Exception ex) { Say(ex.Message); }
            }
            else if (Btn(new Rectangle(r.X + r.Width - 84, r.Y + 10, 76, 24), "Bind"))
            {
                int s = _selSlot >= 0 ? _selSlot : Array.IndexOf(_slot, null);
                if (s >= 0)
                {
                    for (int k = 0; k < Slots; k++) if (_slot[k] == a.Code) _slot[k] = null;
                    _slot[s] = a.Code; _removed.Remove(a.Code); Save();
                }
                else Say("Action bar is full - select a slot first.");
            }
        }
    }

    // ---- menu + layout editor ----
    void DrawMenu(bool inWorld, bool admin)
    {
        var w = _w["menu"];
        var labels = new List<string> { "Spells", "Plots", "Edit UI", "Log out" };
        if (admin) labels.Insert(2, "Admin");
        w.W = 10 + labels.Count * 80;
        Begin(w);
        Panel(new Rectangle(0, 0, w.W, 34), null);
        for (int i = 0; i < labels.Count; i++)
        {
            string l = labels[i];
            bool on = l != "Spells" || inWorld;
            bool active = (l == "Spells" && _spell) || (l == "Plots" && _plots) || (l == "Admin" && _admin) || (l == "Edit UI" && _edit);
            if (Btn(new Rectangle(8 + i * 80, 5, 76, 24), l, on, active))
            {
                if (l == "Spells") _spell = !_spell;
                else if (l == "Plots") _plots = !_plots;
                else if (l == "Admin") _admin = !_admin;
                else if (l == "Edit UI") _edit = !_edit;
                else _logoutReq = true;
            }
        }
        End();
    }

    // WORLD PLOTS / RUNTIME HUD BEGIN
    // This window is rendered by GameUi.Frame, the same Play Mode path as player,
    // target, action bar, chat and spellbook. It reuses NetClient's existing subscription.
    // RIFTWORLD_PHYSICAL_GATE_UI_BRIDGE_V1
    // RIFTWORLD_PLOT_OWNER_STUDIO_GATE_ENTRY_V1
    /// <summary>Uses the existing player connection and normal server gate admission flow.</summary>
    public static void RequestPlotGateEntryFromOwnerStudio(string plotId, string sceneId)
    {
        _physicalGateUi?.BeginOwnerStudioPlotEntry(plotId, sceneId);
    }

    private void BeginOwnerStudioPlotEntry(string plotId, string sceneId)
    {
        NetClient? net = NetClient.Current;
        plotId = (plotId ?? string.Empty).Trim();
        sceneId = (sceneId ?? string.Empty).Trim();

        if (plotId.Length == 0 || sceneId.Length == 0)
        {
            Say("PLOT GATE ERROR: plot ID and scene ID are required.");
            return;
        }
        if (_plotGateEntryPending)
        {
            Say("Another plot-entry request is already pending.");
            return;
        }
        if (net is null || !net.Ready || net.Conn is null)
        {
            Say("Connect to RiftWorld before requesting plot entry.");
            return;
        }

        WorldPlotParcel? plot = net.Conn.Db.WorldPlotParcel.Iter()
            .FirstOrDefault(p => string.Equals(p.PlotId, plotId, StringComparison.Ordinal));
        if (plot is null || !plot.Owned ||
            !string.Equals(plot.Owner.ToString(), net.Identity, StringComparison.OrdinalIgnoreCase))
        {
            Say("PLOT GATE BLOCKED: the current identity is not the subscribed plot owner.");
            return;
        }
        if (!string.Equals(SceneManager.NameOf(plot.SceneId), SceneManager.NameOf(sceneId), StringComparison.OrdinalIgnoreCase))
        {
            Say("PLOT GATE BLOCKED: requested scene does not match the server plot record.");
            return;
        }
        if (!SceneManager.Exists(sceneId) || !SceneManager.BuildScenes.Any(s =>
            string.Equals(s, sceneId, StringComparison.OrdinalIgnoreCase)))
        {
            Say("PLOT GATE BLOCKED: the plot scene is missing or not in Build Settings.");
            return;
        }

        _plotGateEntryPending = true;
        _physicalGateEntryPending = false;
        _pendingPlotGatePlotId = plotId;
        _pendingPlotGateSceneId = sceneId;
        _pendingPlotGateStartedUtc = DateTime.UtcNow;

        global::Game3D.RiftWorldCommandResult request =
            global::Game3D.RiftWorldCommandBus.Dispatch(
                new global::Game3D.WorldPlotGateAdmissionCommand(plotId));
        if (!request.Accepted)
        {
            _plotGateEntryPending = false;
            _pendingPlotGatePlotId = string.Empty;
            _pendingPlotGateSceneId = string.Empty;
            Say("PLOT GATE REQUEST FAILED: " + request.Message);
        }
        else
        {
            Say("Checking plot owner admission with the RiftWorld server...");
        }
    }
    private static void OnPhysicalPlotGateAdmissionRequested(ScenePortal portal)
    {
        GameUi? ui = _physicalGateUi;
        if (ui is null)
        {
            ScenePortal.CompleteServerAdmission(portal.GatePlotId, false, "The Game3D gate bridge is not active.");
            return;
        }
        ui.BeginPhysicalPlotGateAdmission(portal);
    }

    private void BeginPhysicalPlotGateAdmission(ScenePortal portal)
    {
        string plotId = (portal.GatePlotId ?? string.Empty).Trim();
        NetClient? net = NetClient.Current;
        if (plotId.Length == 0)
        {
            ScenePortal.CompleteServerAdmission(portal.GatePlotId, false, "This portal has no PlotId configured.");
            return;
        }
        if (_plotGateEntryPending)
        {
            ScenePortal.CompleteServerAdmission(plotId, false, "Another plot-entry request is already pending. Try again shortly.");
            return;
        }
        if (net is null || net.Conn is null || !net.Ready)
        {
            ScenePortal.CompleteServerAdmission(plotId, false, "Connect to RiftWorld before using this gate.");
            return;
        }
        WorldPlotParcel? plot = net.Conn.Db.WorldPlotParcel.Iter()
            .FirstOrDefault(p => string.Equals(p.PlotId, plotId, StringComparison.Ordinal));
        if (plot is null)
        {
            ScenePortal.CompleteServerAdmission(plotId, false, "The server does not have this plot in its subscribed plot directory.");
            return;
        }
        if (!string.Equals(SceneManager.NameOf(plot.SceneId), SceneManager.NameOf(portal.TargetScene), StringComparison.OrdinalIgnoreCase))
        {
            ScenePortal.CompleteServerAdmission(plotId, false,
                "Portal destination does not match the SceneId registered for this plot by the server.");
            return;
        }
        bool sceneExists = SceneManager.Exists(portal.TargetScene);
        bool sceneInBuild = SceneManager.BuildScenes.Any(s =>
            string.Equals(s, portal.TargetScene, StringComparison.OrdinalIgnoreCase));
        if (!sceneExists || !sceneInBuild)
        {
            ScenePortal.CompleteServerAdmission(plotId, false,
                "Gate destination is missing from this client or its Build Settings: " + portal.TargetScene);
            Say("PLOT GATE BLOCKED: destination scene is not in this client build.");
            return;
        }

        _plotGateEntryPending = true;
        _physicalGateEntryPending = true;
        _pendingPlotGatePlotId = plotId;
        _pendingPlotGateSceneId = portal.TargetScene;
        _pendingPlotGateStartedUtc = DateTime.UtcNow;

        global::Game3D.RiftWorldCommandResult request =
            global::Game3D.RiftWorldCommandBus.Dispatch(
                new global::Game3D.WorldPlotGateAdmissionCommand(plotId));
        if (!request.Accepted)
        {
            _plotGateEntryPending = false;
            _physicalGateEntryPending = false;
            _pendingPlotGatePlotId = string.Empty;
            _pendingPlotGateSceneId = string.Empty;
            ScenePortal.CompleteServerAdmission(plotId, false, request.Message);
            Say("PLOT GATE REQUEST FAILED: " + request.Message);
        }
        else
        {
            Say("Checking physical plot gate with the RiftWorld server...");
        }
    }
    private void ProcessPendingPlotGateEntry(NetClient net)
    {
        while (net.TryDequeueWorldPlotGateEntryResult(out WorldPlotGateEntryResult result))
        {
            if (_physicalGateEntryPending &&
                string.Equals(result.PlotId, _pendingPlotGatePlotId, StringComparison.Ordinal))
            {
                bool approved = string.Equals(result.Outcome, "committed", StringComparison.Ordinal);
                ScenePortal.CompleteServerAdmission(result.PlotId, approved, result.Message);
                _physicalGateEntryPending = false;
                _plotGateEntryPending = false;
                _pendingPlotGatePlotId = string.Empty;
                _pendingPlotGateSceneId = string.Empty;
                Say(approved ? "Plot gate approved by the server." : "PLOT GATE DENIED: " + result.Message);
                continue;
            }
            if (!_plotGateEntryPending ||
                !string.Equals(result.PlotId, _pendingPlotGatePlotId, StringComparison.Ordinal))
                continue;

            string sceneId = _pendingPlotGateSceneId;
            _plotGateEntryPending = false;
            _pendingPlotGatePlotId = string.Empty;
            _pendingPlotGateSceneId = string.Empty;

            if (string.Equals(result.Outcome, "committed", StringComparison.Ordinal))
            {
                bool sceneExists = SceneManager.Exists(sceneId);
                bool sceneInBuild = SceneManager.BuildScenes.Any(s =>
                    string.Equals(s, sceneId, StringComparison.OrdinalIgnoreCase));

                if (sceneExists && sceneInBuild)
                {
                    Say("Gate approved. Loading plot scene " + sceneId + ".");
                    ScenePortal.GrantServerApproval(result.PlotId, sceneId);
                    SceneManager.LoadScene(sceneId);
                }
                else
                {
                    Say("Gate approved, but the plot scene is not available in this client build: " + sceneId);
                }
            }
            else if (string.Equals(result.Outcome, "failed", StringComparison.Ordinal))
            {
                Say("PLOT ENTRY DENIED: " + result.Message);
            }
            else
            {
                Say("PLOT ENTRY NOT CONFIRMED. No scene was loaded. " + result.Message);
            }
        }

        if (_plotGateEntryPending &&
            (DateTime.UtcNow - _pendingPlotGateStartedUtc).TotalSeconds > 45.0)
        {
            if (_physicalGateEntryPending)
                ScenePortal.CompleteServerAdmission(_pendingPlotGatePlotId, false,
                    "No server confirmation arrived within 45 seconds. Entry remains blocked.");
            _physicalGateEntryPending = false;
            _plotGateEntryPending = false;
            _pendingPlotGatePlotId = string.Empty;
            _pendingPlotGateSceneId = string.Empty;
            Say("No gate-entry confirmation arrived within 45 seconds. No scene was loaded.");
        }
    }

    void DrawPlotMarketplace(NetClient net, PlayerCharacter me)
    {
        var win = new Rectangle(0, 0, 640, 500);
        Panel(win, "RIFTWORLD / PLOT MARKETPLACE   (MENU: PLOTS)");
        if (Btn(new Rectangle(win.Width - 30, 4, 22, 22), "X")) { _plots = false; return; }

        var connection = net.Conn;
        if (connection is null || !net.Ready)
        {
            Rl.DrawText("Connect to RiftWorld to browse player plots.", 18, 48, 15, CDim);
            return;
        }
        List<WorldPlotParcel> allPlots;
        try
        {
            allPlots = connection.Db.WorldPlotParcel.Iter()
                .OrderBy(p => p.PlotId, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception ex)
        {
            Rl.DrawText("Could not load plots: " + (ex.Message.Length > 64 ? ex.Message.Substring(0, 64) : ex.Message), 18, 48, 13, CRed);
            return;
        }

        bool Mine(WorldPlotParcel p) => p.Owned &&
            string.Equals(p.Owner.ToString(), net.Identity, StringComparison.OrdinalIgnoreCase);

        if (Btn(new Rectangle(12, 38, 112, 25), "ALL PLOTS", !_myPlotsOnly, !_myPlotsOnly))
        { _myPlotsOnly = false; _plotScroll = 0; }
        if (Btn(new Rectangle(130, 38, 112, 25), "MY PLOTS", true, _myPlotsOnly))
        { _myPlotsOnly = true; _plotScroll = 0; }

        var plots = (_myPlotsOnly ? allPlots.Where(Mine) : allPlots).ToList();
        Rl.DrawText(plots.Count + " PLOTS", 252, 44, 12, CGold);
        Rl.DrawText("YOUR GOLD  " + me.Gold.ToString(CultureInfo.InvariantCulture), 420, 44, 13, CGold);

        var list = new Rectangle(12, 70, 276, 416);
        var detail = new Rectangle(300, 70, 328, 416);
        Rl.DrawRectangleRec(list, CDark);
        Rl.DrawRectangleLinesEx(list, 1, CGoldDim);
        Rl.DrawRectangleRec(detail, CDark);
        Rl.DrawRectangleLinesEx(detail, 1, CGoldDim);
        Rl.DrawText("LAND DIRECTORY", 22, 78, 12, CGold);
        Rl.DrawText("PLOT DETAILS", 310, 78, 12, CGold);

        const int perPage = 12;
        if (Hit(list) && !_edit) _plotScroll -= (int)_wheel;
        _plotScroll = Math.Clamp(_plotScroll, 0, Math.Max(0, plots.Count - perPage));
        if (plots.Count == 0)
        {
            Rl.DrawText(_myPlotsOnly ? "You do not own any plots yet." : "No plots have been created yet.", 22, 116, 13, CDim);
        }

        for (int i = 0; i < perPage && i + _plotScroll < plots.Count; i++)
        {
            var plot = plots[i + _plotScroll];
            var row = new Rectangle(list.X + 5, list.Y + 27 + i * 31, list.Width - 10, 28);
            bool selected = string.Equals(_selectedPlotId, plot.PlotId, StringComparison.Ordinal);
            if (selected) Rl.DrawRectangleRec(row, CBtnOn);
            else if (Hit(row)) Rl.DrawRectangleRec(row, CBtnHot);

            string id = plot.PlotId.Length > 22 ? plot.PlotId.Substring(0, 20) + ".." : plot.PlotId;
            string state = Mine(plot) ? "YOURS" : plot.Owned ? "OWNED" : plot.IsLocked ? "LOCKED" : plot.IsForSale ? "SALE" : "OFF";
            Rl.DrawText(id, (int)row.X + 6, (int)row.Y + 3, 12, selected ? CGold : CTxt);
            Rl.DrawText(state, (int)(row.X + row.Width - 56), (int)row.Y + 3, 11,
                Mine(plot) ? CGreen : (plot.IsForSale && !plot.IsLocked && !plot.Owned) ? CGold : CDim);
            if (_lmb && Hit(row)) _selectedPlotId = plot.PlotId;
        }

        var selectedPlot = plots.FirstOrDefault(p =>
            string.Equals(p.PlotId, _selectedPlotId, StringComparison.Ordinal));
        if (selectedPlot is null && plots.Count > 0)
        {
            selectedPlot = plots[0];
            _selectedPlotId = selectedPlot.PlotId;
        }

        if (selectedPlot is null)
            Rl.DrawText("Select a plot to inspect its price, owner, scene and bounds.", 312, 110, 12, CDim);
        else
        {
            bool mine = Mine(selectedPlot);
            int objectCount = connection.Db.WorldPlotObject.Iter()
                .Count(o => string.Equals(o.PlotId, selectedPlot.PlotId, StringComparison.Ordinal));
            float y = 108;
            void Line(string label, string value, Color? color = null)
            {
                Rl.DrawText(label, 312, (int)y, 11, CDim);
                string shown = value.Length > 39 ? value.Substring(0, 36) + "..." : value;
                Rl.DrawText(shown, 418, (int)y, 12, color ?? CTxt);
                y += 27;
            }

            Rl.DrawText(selectedPlot.PlotId, 312, 98, 17, CGold);
            y = 130;
            Line("SCENE", selectedPlot.SceneId);
            Line("OWNER", mine ? "YOU" : selectedPlot.Owned ? selectedPlot.Owner.ToString() : "UNOWNED", mine ? CGreen : CTxt);
            Line("PRICE", selectedPlot.Price.ToString(CultureInfo.InvariantCulture) + " GOLD", CGold);
            Line("SALE STATUS", selectedPlot.IsLocked ? "LOCKED" : selectedPlot.IsForSale ? "FOR SALE" : "NOT FOR SALE");
            Line("OBJECTS", objectCount + " / " + selectedPlot.MaxObjects);
            Line("REVISION", selectedPlot.Revision.ToString(CultureInfo.InvariantCulture));
            Line("X BOUNDS", selectedPlot.MinX.ToString("0.##", CultureInfo.InvariantCulture) + " .. " + selectedPlot.MaxX.ToString("0.##", CultureInfo.InvariantCulture));
            Line("Y BOUNDS", selectedPlot.MinY.ToString("0.##", CultureInfo.InvariantCulture) + " .. " + selectedPlot.MaxY.ToString("0.##", CultureInfo.InvariantCulture));
            Line("Z BOUNDS", selectedPlot.MinZ.ToString("0.##", CultureInfo.InvariantCulture) + " .. " + selectedPlot.MaxZ.ToString("0.##", CultureInfo.InvariantCulture));

            bool canBuy = !selectedPlot.Owned && selectedPlot.IsForSale && !selectedPlot.IsLocked;
            if (Btn(new Rectangle(312, 394, 300, 30), "BUY PLOT  /  " + selectedPlot.Price + " GOLD", canBuy))
            {
                try
                {
                    // The existing player NetClient owns this subscription and identity.
                    // The server reducer remains authoritative for price, gold and ownership.
                    connection.Reducers.PurchaseWorldPlot(selectedPlot.PlotId);
                    Say("Purchase request sent for " + selectedPlot.PlotId + ". Waiting for server confirmation.");
                }
                catch (Exception ex) { Say("Purchase failed to submit: " + ex.Message); }
            }

            bool sceneExists = SceneManager.Exists(selectedPlot.SceneId);
            bool sceneInBuild = SceneManager.BuildScenes.Any(s =>
                string.Equals(s, selectedPlot.SceneId, StringComparison.OrdinalIgnoreCase));
            bool canVisit = !selectedPlot.IsLocked || mine;
            if (sceneExists && sceneInBuild)
            {
                if (Btn(new Rectangle(312, 432, 300, 30),
                    string.Equals(SceneManager.CurrentName, selectedPlot.SceneId, StringComparison.OrdinalIgnoreCase)
                        ? "ALREADY IN THIS SCENE"
                        : (_plotGateEntryPending && string.Equals(_pendingPlotGatePlotId, selectedPlot.PlotId, StringComparison.Ordinal)
                            ? "CHECKING GATE..." : "ENTER PLOT SCENE"),
                    canVisit && !_plotGateEntryPending &&
                    !string.Equals(SceneManager.CurrentName, selectedPlot.SceneId, StringComparison.OrdinalIgnoreCase)))
            {
                if (net.Conn is null || !net.Ready)
                {
                    Say("Connect to RiftWorld before requesting plot entry.");
                }
                else
                {
                    _plotGateEntryPending = true;
                    _pendingPlotGatePlotId = selectedPlot.PlotId;
                    _pendingPlotGateSceneId = selectedPlot.SceneId;
                    _pendingPlotGateStartedUtc = DateTime.UtcNow;

                    global::Game3D.RiftWorldCommandResult request =
                        global::Game3D.RiftWorldCommandBus.Dispatch(
                            new global::Game3D.WorldPlotGateAdmissionCommand(selectedPlot.PlotId));

                    if (!request.Accepted)
                    {
                        _plotGateEntryPending = false;
                        _pendingPlotGatePlotId = string.Empty;
                        _pendingPlotGateSceneId = string.Empty;
                        Say("Could not submit gate-entry request: " + request.Message);
                    }
                    else
                    {
                        Say("Checking plot entry with the RiftWorld server...");
                    }
                }
            }
            }
            else
            {
                string why = !sceneExists ? "SCENE FILE NOT PRESENT ON THIS CLIENT" : "SCENE NOT INCLUDED IN BUILD SETTINGS";
                Rl.DrawText(why, 312, 441, 10, CRed);
            }
        }

        Rl.DrawText("Purchases are validated by SpacetimeDB. Scene entry requires the scene asset in this client build.",
            16, 472, 10, CDim);
    }
    // WORLD PLOTS / RUNTIME HUD END
    void DrawEditOverlay(int sw, int sh)
    {
        Plain();
        foreach (var n in _order)
        {
            var w = _w[n];
            if (!w.Show) continue;
            Rl.DrawRectangleLinesEx(new Rectangle(w.X, w.Y, w.W * w.S, w.H * w.S), 2, CEdit);
            float ly = Math.Max(0, w.Y - 20);
            Rl.DrawRectangleRec(new Rectangle(w.X, ly, 110, 18), CHead);
            Rl.DrawText(n + "  x" + w.S.ToString("0.00"), (int)w.X + 4, (int)ly + 3, 12, CEdit);
            if (Btn(new Rectangle(w.X + 110, ly, 22, 18), "-")) { w.S = Math.Clamp(w.S * 0.9f, 0.5f, 3f); SaveLayout(); }
            if (Btn(new Rectangle(w.X + 132, ly, 22, 18), "+")) { w.S = Math.Clamp(w.S * 1.1f, 0.5f, 3f); SaveLayout(); }
        }
        var b = new Rectangle(sw / 2f - 250, 96, 500, 62);
        Panel(b, null);
        Rl.DrawText("UI LAYOUT MODE - drag windows, mouse wheel or -/+ to scale", (int)b.X + 14, (int)b.Y + 10, 14, CEdit);
        if (Btn(new Rectangle(b.X + 14, b.Y + 30, 100, 24), "All -")) { foreach (var w in _w.Values) w.S = Math.Clamp(w.S * 0.9f, 0.5f, 3f); SaveLayout(); }
        if (Btn(new Rectangle(b.X + 120, b.Y + 30, 100, 24), "All +")) { foreach (var w in _w.Values) w.S = Math.Clamp(w.S * 1.1f, 0.5f, 3f); SaveLayout(); }
        if (Btn(new Rectangle(b.X + 226, b.Y + 30, 140, 24), "Reset layout")) ResetLayout();
        if (Btn(new Rectangle(b.X + 372, b.Y + 30, 114, 24), "Done (F9)", true, true)) _edit = false;
    }

    // ---- ADMIN STUDIO (dynamic editor) ----
    List<Row> BuildRows(DbConnection c, int tab)
    {
        var rows = new List<Row>();
        string B(bool b) => b ? "true" : "false";
        switch (tab)
        {
            case 0:
                foreach (var s in c.Db.WorldAdminSettings.Iter().Take(1))
                    rows.Add(new Row { Key = s.Id.ToString(), Title = "World rules", F = {
                        new Fld("WaveSpawnCount", s.WaveSpawnCount.ToString(), 'u'),
                        new Fld("BossesEnabled", B(s.BossesEnabled), 'b'),
                        new Fld("RespawnEnabled", B(s.RespawnEnabled), 'b'),
                        new Fld("AbilityDamageMultiplierPercent", s.AbilityDamageMultiplierPercent.ToString(), 'u') } });
                break;
            case 1:
                foreach (var a in c.Db.AbilityDefinition.Iter().OrderBy(x => x.Code))
                    rows.Add(new Row { Key = a.Id.ToString(), Title = a.Name, F = {
                        new Fld("Code", a.Code, 't', true), new Fld("Name", a.Name, 't', true),
                        new Fld("Power", a.Power.ToString(), 'u'), new Fld("RequiredLevel", a.RequiredLevel.ToString(), 'u'),
                        new Fld("Enabled", B(a.Enabled), 'b'), new Fld("IsHealing", B(a.IsHealing), 'b') } });
                break;
            case 2:
                foreach (var p in c.Db.PlayerCharacter.Iter().OrderBy(x => x.Name))
                    rows.Add(new Row { Key = p.Identity.ToString(), Title = p.Name, F = {
                        new Fld("Name", p.Name, 't', true), new Fld("Level", p.Level.ToString(), 'u'),
                        new Fld("Experience", p.Experience.ToString(), 'u'), new Fld("Health", p.Health.ToString(), 'u'),
                        new Fld("MaxHealth", p.MaxHealth.ToString(), 'u'), new Fld("Gold", p.Gold.ToString(), 'u'),
                        new Fld("X", p.X.ToString(), 'i'), new Fld("Y", p.Y.ToString(), 'i') } });
                break;
            case 3:
                foreach (var m in c.Db.Monster.Iter().OrderBy(x => x.Id))
                    rows.Add(new Row { Key = m.Id.ToString(), Title = "#" + m.Id + " " + m.Name, F = {
                        new Fld("Name", m.Name, 't', true), new Fld("Level", m.Level.ToString(), 'u'),
                        new Fld("IsBoss", B(m.IsBoss), 'b'), new Fld("IsAlive", B(m.IsAlive), 'b'),
                        new Fld("Health", m.Health.ToString(), 'u'), new Fld("MaxHealth", m.MaxHealth.ToString(), 'u'),
                        new Fld("X", m.X.ToString(), 'i'), new Fld("Y", m.Y.ToString(), 'i') } });
                break;
            case 4:
                foreach (var r in c.Db.RiftInstance.Iter().OrderBy(x => x.Id))
                    rows.Add(new Row { Key = r.Id.ToString(), Title = "#" + r.Id + " " + r.Name, F = {
                        new Fld("Name", r.Name, 't', true), new Fld("IsActive", B(r.IsActive), 'b'),
                        new Fld("X", r.X.ToString(), 'i'), new Fld("Y", r.Y.ToString(), 'i') } });
                break;
            case 5:
                foreach (var i in c.Db.InventoryItem.Iter().OrderBy(x => x.Id))
                    rows.Add(new Row { Key = i.Id.ToString(), Title = "#" + i.Id + " " + i.Name, F = {
                        new Fld("Name", i.Name, 't', true), new Fld("Rarity", i.Rarity, 't', true),
                        new Fld("Power", i.Power.ToString(), 'u'), new Fld("Owner", i.Owner.ToString(), 't', true) } });
                break;
            case 6:
                foreach (var entity in c.Db.@WorldStream.WorldEntity.Iter()
                    .OrderBy(x => x.Scene).ThenBy(x => x.Kind).ThenBy(x => x.EntityId))
                {
                    string shortId = entity.EntityId.Length > 12 ? entity.EntityId.Substring(0, 12) : entity.EntityId;
                    string position = "(" + entity.X.ToString("0.##", CultureInfo.InvariantCulture) + ", " +
                        entity.Y.ToString("0.##", CultureInfo.InvariantCulture) + ", " +
                        entity.Z.ToString("0.##", CultureInfo.InvariantCulture) + ")";
                    rows.Add(new Row { Key = entity.EntityId, Title = entity.Kind + " / " + shortId, F = {
                        new Fld("EntityId", entity.EntityId, 't', true),
                        new Fld("Owner", entity.Owner.ToString(), 't', true),
                        new Fld("Scene", entity.Scene, 't', true),
                        new Fld("Kind", entity.Kind, 't', true),
                        new Fld("Archetype", entity.Archetype, 't', true),
                        new Fld("Chunk", entity.ChunkX + ", " + entity.ChunkY, 't', true),
                        new Fld("Position XYZ", position, 't', true),
                        new Fld("Revision", entity.Revision.ToString(), 't', true) } });
                }
                break;
        }
        return rows;
    }

    void Edit(NetClient net, Row row, Fld f, string nv)
    {
        try
        {
            var r = net.Conn!.Reducers;
            string V(string n) => n == f.Name ? nv : row.F.First(x => x.Name == n).Val;
            if (_tab == 0)
                r.AdminSetWorldRules(uint.Parse(V("WaveSpawnCount")), V("BossesEnabled") == "true",
                    V("RespawnEnabled") == "true", uint.Parse(V("AbilityDamageMultiplierPercent")));
            else if (_tab == 1 && f.Name == "Enabled")
                r.AdminSetAbilityEnabled(V("Code"), nv == "true");
            else
                r.AdminEditRow(Tables[_tab], row.Key, f.Name + "=" + nv);
        }
        catch (Exception ex) { Say(ex.Message); }
    }

    void Quick(NetClient net, Row row, params string[] lines)
    {
        try { net.Conn!.Reducers.AdminEditRow(Tables[_tab], row.Key, string.Join("\n", lines)); }
        catch (Exception ex) { Say(ex.Message); }
    }

    string Val(Row row, string name) => row.F.First(x => x.Name == name).Val;

    void DrawAdmin(NetClient net)
    {
        var c = net.Conn!;
        bool admin = IsAdmin(net);
        var win = new Rectangle(0, 0, 760, 530);
        Panel(win, "RIFTWORLD / ADMIN STUDIO   (F10 closes)" + (admin ? "" : "   [READ-ONLY - not admin]"));
        if (Btn(new Rectangle(win.Width - 30, 4, 22, 22), "X")) _admin = false;

        for (int t = 0; t < TabNames.Length; t++)
            if (Btn(new Rectangle(win.X + 10 + t * 106, win.Y + 36, 102, 26), TabNames[t], true, _tab == t))
            { _tab = t; _sel = ""; _scroll = 0; _confirm = ""; }

        var rows = BuildRows(c, _tab);
        var list = new Rectangle(win.X + 10, win.Y + 72, 220, 410);
        Rl.DrawRectangleRec(list, CDark); Rl.DrawRectangleLinesEx(list, 1, CGoldDim);
        const int per = 15;
        if (Hit(list) && !_edit) _scroll -= (int)_wheel;
        _scroll = Math.Clamp(_scroll, 0, Math.Max(0, rows.Count - per));
        if (_sel == "" && rows.Count > 0) _sel = rows[0].Key;
        for (int i = 0; i < per && i + _scroll < rows.Count; i++)
        {
            var row = rows[i + _scroll];
            var rr = new Rectangle(list.X + 2, list.Y + 2 + i * 26, list.Width - 4, 24);
            if (row.Key == _sel) Rl.DrawRectangleRec(rr, CBtnOn);
            else if (Hit(rr)) Rl.DrawRectangleRec(rr, CBtnHot);
            string title = row.Title.Length > 24 ? row.Title.Substring(0, 24) : row.Title;
            Rl.DrawText(title, (int)rr.X + 6, (int)rr.Y + 5, 14, CTxt);
            if (_lmb && Hit(rr)) { _sel = row.Key; _confirm = ""; }
        }
        Rl.DrawText(rows.Count + " rows", (int)list.X + 4, (int)(list.Y + list.Height + 4), 12, CDim);

        var d = new Rectangle(win.X + 240, win.Y + 72, 510, 410);
        Rl.DrawRectangleRec(d, CDark); Rl.DrawRectangleLinesEx(d, 1, CGoldDim);
        var cur = rows.FirstOrDefault(r => r.Key == _sel);
        if (cur == null)
        {
            Rl.DrawText("Nothing here yet.", (int)d.X + 16, (int)d.Y + 16, 16, CDim);
        }
        else
        {
            Rl.DrawText(cur.Title, (int)d.X + 14, (int)d.Y + 10, 20, CGold);
            if (_tab == 6) Rl.DrawText("PLAYER SYNC: " + net.WorldStreamStatus, (int)d.X + 250, (int)d.Y + 14, 13, CGreen);
            float y = d.Y + 44;
            foreach (var f in cur.F)
            {
                Rl.DrawText(f.Name, (int)d.X + 14, (int)y + 4, 14, CDim);
                string shown = f.Val.Length > 14 ? f.Val.Substring(0, 12) + ".." : f.Val;
                Rl.DrawText(shown, (int)d.X + 220, (int)y + 4, 14, f.Ro ? CDim : CTxt);
                if (!f.Ro && f.Kind == 'b')
                {
                    if (Btn(new Rectangle(d.X + 330, y, 90, 24), f.Val == "true" ? "ON" : "OFF", admin, f.Val == "true"))
                        Edit(net, cur, f, f.Val == "true" ? "false" : "true");
                }
                else if (!f.Ro && (f.Kind == 'u' || f.Kind == 'i') && long.TryParse(f.Val, out long v))
                {
                    long[] steps = { -10, -1, 1, 10 };
                    for (int k = 0; k < 4; k++)
                    {
                        string lbl = steps[k] > 0 ? "+" + steps[k] : steps[k].ToString();
                        if (Btn(new Rectangle(d.X + 330 + k * 40, y, 36, 24), lbl, admin))
                        {
                            long nv = v + steps[k];
                            if (f.Kind == 'u' && nv < 0) nv = 0;
                            Edit(net, cur, f, nv.ToString());
                        }
                    }
                }
                y += 30;
            }

            var ar = new Rectangle(d.X + 12, d.Y + d.Height - 38, 150, 28);
            float ax = ar.X;
            bool A(string text, bool on = true) { var b = new Rectangle(ax, ar.Y, 150, 28); ax += 158; return Btn(b, text, on); }
            switch (_tab)
            {
                case 0: if (A("Spawn extra wave", admin)) try { c.Reducers.AdminSpawnExtraWave(); } catch (Exception ex) { Say(ex.Message); } break;
                case 1: if (A("Learn (me)")) try { c.Reducers.LearnAbility(Val(cur, "Code")); } catch (Exception ex) { Say(ex.Message); } break;
                case 2: if (A("Full heal", admin)) Quick(net, cur, "Health=" + Val(cur, "MaxHealth")); break;
                case 3:
                    if (A("Kill", admin)) Quick(net, cur, "Health=0", "IsAlive=false");
                    if (A("Revive", admin)) Quick(net, cur, "Health=" + Val(cur, "MaxHealth"), "IsAlive=true");
                    break;
                case 4: if (A("Open demo rift", admin)) try { c.Reducers.OpenDemoRift(); } catch (Exception ex) { Say(ex.Message); } break;
            }
            if (_tab >= 2 && _tab <= 5)
            {
                bool armed = _confirm == cur.Key;
                if (A(armed ? "CLICK AGAIN: DELETE" : "Delete", admin))
                {
                    if (armed)
                    {
                        try { c.Reducers.AdminDeleteRow(Tables[_tab], cur.Key); } catch (Exception ex) { Say(ex.Message); }
                        _confirm = ""; _sel = "";
                    }
                    else _confirm = cur.Key;
                }
            }
        }
        Rl.DrawText(admin ? "Admin identity OK - changes are validated by the server."
                          : "This identity is not the admin: edit buttons are disabled.",
            (int)win.X + 12, (int)(win.Y + win.Height - 26), 13, admin ? CGreen : CRed);
    }

    void DrawChat(NetClient net)
    {
        Panel(new Rectangle(0, 0, 420, 220), null);
        var msgs = net.Conn!.Db.RiftChat.Iter().OrderBy(m => m.Id).TakeLast(8).ToList();
        for (int i = 0; i < msgs.Count; i++)
        {
            string who = msgs[i].Sender.ToString();
            string who6 = who.Length > 6 ? who.Substring(0, 6) : who;
            string line = who6 + ": " + msgs[i].Text;
            if (line.Length > 52) line = line.Substring(0, 52) + "..";
            Rl.DrawText(line, 10, 10 + i * 20, 14, CTxt);
        }
        var f = new Rectangle(10, 182, 400, 26);
        Rl.DrawRectangleRec(f, CDark);
        Rl.DrawRectangleLinesEx(f, 1, _chatFocus ? CGold : CGoldDim);
        if (_lmb) _chatFocus = Hit(f);
        if (_chatFocus)
        {
            TextInput(ref _chat, 120);
            if (Rl.IsKeyPressed(KeyboardKey.Enter))
            {
                string t = _chat.Trim();
                if (t.Length > 0) try { net.Conn!.Reducers.SendRiftChat(t); } catch (Exception ex) { Say(ex.Message); }
                _chat = ""; _chatFocus = false;
            }
            if (Rl.IsKeyPressed(KeyboardKey.Escape)) _chatFocus = false;
        }
        string caret = _chatFocus && ((int)(Rl.GetTime() * 2) % 2 == 0) ? "_" : "";
        Rl.DrawText(_chat.Length == 0 && !_chatFocus ? "Click here to chat..." : _chat + caret, 16, 187, 14, _chat.Length == 0 && !_chatFocus ? CDim : CTxt);
    }}

