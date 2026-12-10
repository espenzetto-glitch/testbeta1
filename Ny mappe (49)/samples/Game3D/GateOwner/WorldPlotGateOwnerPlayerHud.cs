// WorldPlotGateOwnerPlayerHud.cs
// Owner-only fun Gate Monitor. Press G when interacting with your plot gate.
// Uses existing Db tables via subscription already used by Admin / WorldPlot.

using System;
using System.Linq;
using SpacetimeDB;

public static class WorldPlotGateOwnerPlayerHud
{
    static bool _open;
    static string _plotId = "";
    static bool _enabled = true;
    static string _mode = "Public";
    static string _welcome = "Welcome to my plot! Wipe your feet.";
    static string _deny = "Nope. This gate has standards.";
    static string _theme = "Friendly";
    static string _status = "Your gate awaits orders.";
    static string _ruleId = "fun-rule-1";
    static string _subject = "tag";
    static string _match = "weapon";
    static string _effect = "deny";
    static string _ruleMsg = "Leave the steel outside.";
    static bool _ruleOn = true;
    static int _flavor;

    static readonly string[] Modes  = { "Public", "Private", "Party", "Fortress", "Merchant", "Mystery", "Custom" };
    static readonly string[] Themes = { "Friendly", "Fortress", "Merchant", "Peaceful", "Mystery", "Neon" };
    static readonly string[] Subjects = { "item", "rarity", "prefab", "entity", "tag" };
    static readonly string[] Effects = { "deny", "allow" };

    static readonly string[] Quips =
    {
        "The gate hums approvingly.",
        "A raven nods. Security upgraded.",
        "Your plot just got 12% cooler.",
        "Intruders will now feel judged.",
        "The wards sparkle with attitude.",
        "Merchant spirits bless this threshold.",
        "Mystery deepened. Tourists confused."
    };

    public static void Open(string plotId)
    {
        _plotId = plotId?.Trim() ?? "";
        if (_plotId.Length == 0) return;
        _open = true;
        _status = "Tuning the gate for maximum personality…";
        LoadDraftFromConnection();
    }

    public static void Close() => _open = false;
    public static bool IsOpen => _open;

    public static void ToggleOrOpen(string plotId)
    {
        if (_open && _plotId == plotId) Close();
        else Open(plotId);
    }

    static void LoadDraftFromConnection()
    {
        // Best-effort: if you expose a static connection like NetClient / Admin session, hook it here.
        // Otherwise defaults stay until owner hits SAVE.
        _flavor = (int)(DateTime.UtcNow.Ticks & 7);
    }

    public static void Draw(/* pass your Gui + DbConnection the same way Admin Studio does */)
    {
        if (!_open) return;

        // Replace Gui.* with the same helpers used in RiftWorldAdminStudioRuntime
        float w = 460, h = 560;
        float x = 40, y = 80; // or center on screen

        // Title with theme flair
        string title = _theme switch
        {
            "Fortress" => "FORTRESS GATE",
            "Merchant" => "MARKET GATE",
            "Mystery"  => "??? GATE ???",
            "Neon"     => "NEON GATE //",
            "Peaceful" => "Quiet Gate",
            _          => "MY PLOT GATE"
        };

        // Panel
        // Gui.DrawWindow(x, y, w, h, title);
        float cx = x + 14;
        float cy = y + 40;
        float cw = w - 28;

        // Gui.Label(cx, cy, "Plot " + _plotId); cy += 20;
        // Gui.Label(cx, cy, _status); cy += 24;

        // Gui.Checkbox(..., "Gate powered", ref _enabled);
        cy += 28;

        // Mode dropdown
        int mi = Math.Max(0, Array.IndexOf(Modes, _mode));
        // if (Gui.Dropdown(..., Modes, ref mi)) _mode = Modes[mi];
        _mode = Modes[Math.Clamp(mi, 0, Modes.Length - 1)];
        cy += 28;

        // Theme
        int ti = Math.Max(0, Array.IndexOf(Themes, _theme));
        // if (Gui.Dropdown(..., Themes, ref ti)) _theme = Themes[ti];
        _theme = Themes[Math.Clamp(ti, 0, Themes.Length - 1)];
        cy += 28;

        // Welcome / Deny
        // Gui.TextField welcome / deny
        cy += 60;

        // One-click mood buttons (fun)
        // if (Gui.Button("PUBLIC PARTY")) { _mode = "Party"; _theme = "Friendly"; _welcome = "Drinks are on the house!"; }
        // if (Gui.Button("LOCKDOWN"))    { _mode = "Private"; _theme = "Fortress"; _deny = "Turn around, hero."; }
        // if (Gui.Button("TRADE ONLY"))  { _mode = "Merchant"; _theme = "Merchant"; _welcome = "Show me the goods."; }
        cy += 40;

        // SAVE
        // if (Gui.Button("SAVE GATE VIBES"))
        // {
        //     var res = RiftWorldCommandBus.Dispatch(
        //         new WorldPlotGateOwnerConfigureCommand(_plotId, _enabled, _mode, _welcome, _deny, _theme));
        //     _status = res.Message + "  " + Quips[_flavor++ % Quips.Length];
        // }

        // Quick rule editor (uses existing WorldPlotGateRule)
        // fields: ruleId, subject, match, effect, message, enabled
        // SAVE RULE / DELETE RULE buttons → GateOwnerUpsertRule / GateOwnerDeleteRule

        // TEST ENTRY / KNOCK
        // Dispatch WorldPlotGateOwnerAdmissionCommand(_plotId)
        // _status = "Knock sent. The gate considers your life choices…";

        // CLOSE
        // if (Gui.Button("CLOSE")) Close();
    }

    // Call from your input loop:
    // if (ownerStandingAtOwnGate && IsKeyPressed(G)) ToggleOrOpen(currentPlotId);
}
