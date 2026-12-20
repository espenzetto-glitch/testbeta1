// RIFTWORLD_ADMIN_STUDIO_ASYNC_IDC_RUNTIME_V1
#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using Raylib_cs;
using RiftWorld.Net;
using SharpEngine.Graphics3D;
using SharpEngine.Graphics3D.Editor;
using SpacetimeDB;
using SpacetimeDB.Types;
using Rl = Raylib_cs.Raylib;

namespace Game3D;

/// <summary>
/// Runtime renderer and local view registry for the RiftWorld Admin Studio.
/// The server manifest controls ordering, titles, descriptions and enabled state;
/// view rendering is resolved only from this locally-installed allow-list.
/// No remote C# or JavaScript is downloaded or executed.
/// </summary>
public static class RiftWorldAdminStudioRuntime
{
    private sealed record ModuleDescriptor(
        string ModuleId,
        string Title,
        string Description,
        string ViewId,
        uint SortOrder,
        bool Enabled,
        string ConfigJson);

    private static readonly ModuleDescriptor[] BuiltInModules =
    {
        new("overview", "Overview", "Live state and connection overview.", "overview", 0, true, "{}"),
        new("players", "Players", "Characters, levels, balances and player session data.", "players", 10, true, "{}"),
        new("world-rules", "World Rules", "Encounter settings, waves, bosses and respawn policy.", "world-rules", 20, true, "{}"),
        new("abilities", "Abilities", "Ability catalog, learning and enable state.", "abilities", 30, true, "{}"),
        new("world-plots", "World Plots", "Land ownership, plot scenes and persistent build data.", "world-plots", 40, true, "{}"),
        new("gate", "Gate System", "Per-plot entry rules and server inventory admission requests.", "gate", 50, true, "{}"),
        new("town-economy", "Town Economy", "Town progression, NPC buyers, auctions and bids.", "town-economy", 60, true, "{}"),
        new("worldstream", "WorldStream", "Live world presence and multiplayer streaming status.", "worldstream", 70, true, "{}"),
        new("diskshape", "DiskShape", "Persistent shape and event records.", "diskshape", 80, true, "{}"),
        new("world3d", "World3D Cloud", "Upload the currently open plot scene through the existing Async IDC path.", "world3d", 90, true, "{}"),
        new("async-idc", "Async IDC", "Outbox health and asynchronous admin event publishing.", "async-idc", 100, true, "{}"),
        new("activity", "Activity", "Recent local admin, reducer and synchronization messages.", "activity", 110, true, "{}"),
        new("modules", "Module Manager", "Configure the server-backed Admin Studio navigation manifest.", "modules", 120, true, "{}")
    };

    private static readonly HashSet<string> LocalViewAllowList = new(StringComparer.Ordinal)
    {
        "overview", "players", "world-rules", "abilities", "world-plots", "gate",
        "town-economy", "worldstream", "diskshape", "world3d", "async-idc", "activity", "modules"
    };

    private static readonly Color Panel = new(12, 15, 22, 238);
    private static readonly Color PanelSoft = new(20, 24, 33, 242);
    private static readonly Color Border = new(91, 77, 53, 255);
    private static readonly Color Gold = new(231, 190, 112, 255);
    private static readonly Color Text = new(230, 230, 224, 255);
    private static readonly Color Muted = new(156, 164, 176, 255);
    private static readonly Color Good = new(100, 205, 132, 255);
    private static readonly Color Warning = new(235, 185, 90, 255);
    private static readonly Color Bad = new(222, 105, 96, 255);

    private static string _selectedModuleId = "overview";
    private static string _lastScrolledModuleId = "overview";
    private static float _contentScroll;
    private static string _status = "Admin Studio ready.";
    private static string _selectedPlotId = "plot-001";
    private static string _gatePlotDraftId = "";
    private static bool _gateEnabledDraft;
    private static string _gateRuleId = "gate-rule-001";
    private static string _gateSubjectType = "item";
    private static string _gateMatchValue = "Warden's Relic";
    private static string _gateEffect = "deny";
    private static string _gateMessage = "This item is not permitted inside this plot.";
    private static bool _gateRuleEnabled = true;
    private static bool _worldDraftLoaded;
    private static int _worldDraftRevision = -1;
    private static float _waveDraft = 5;
    private static float _damageDraft = 100;
    private static bool _bossDraft = true;
    private static bool _respawnDraft = true;
    private static string _abilityCode = "mend";
    private static string _monsterId = "0";
    private static string _moduleDraftId = "custom-module";
    private static string _moduleDraftTitle = "Custom Module";
    private static string _moduleDraftDescription = "A configured Admin Studio module.";
    private static string _moduleDraftViewId = "overview";
    private static string _moduleDraftSortOrder = "200";
    private static string _moduleDraftConfig = "{}";
    private static bool _moduleDraftEnabled = true;

    /// <summary>Draws inside the existing runtime Admin HUD GUI frame.</summary>
    public static void DrawPage(Rectangle area, World world)
    {
        DbConnection? connection = RiftWorldAdminSession.Connection;
        List<ModuleDescriptor> modules = LoadModules(connection);
        if (!modules.Any(module => string.Equals(module.ModuleId, _selectedModuleId, StringComparison.Ordinal)))
            _selectedModuleId = "overview";

        Gui.SetScope(0x52575354);
        Rl.DrawRectangleRec(area, Panel);
        Rl.DrawRectangleLinesEx(area, 1f, Border);

        float x = area.X + 9;
        float y = area.Y + 7;
        Gui.TextSized(x, y, "RIFTWORLD  /  ADMIN STUDIO", 15, Gold, bold: true);
        y += 23;
        string link = RiftWorldAdminSession.CanAdmin
            ? "ADMIN LINK  AUTHORIZED"
            : RiftWorldAdminSession.IsSubscribed ? "ADMIN LINK  READ-ONLY" : "ADMIN LINK  " + RiftWorldAdminSession.StatusText;
        Gui.TextSized(x, y, Gui.FitText(link, area.Width - 22), 9, RiftWorldAdminSession.CanAdmin ? Good : Warning);

        float navWidth = Math.Clamp(area.Width * 0.31f, 105f, 132f);
        float navY = area.Y + 54;
        float navHeight = area.Height - 63;
        var nav = new Rectangle(area.X + 7, navY, navWidth, navHeight);
        Rl.DrawRectangleRec(nav, PanelSoft);
        Rl.DrawRectangleLinesEx(nav, 1f, Border);
        Gui.TextSized(nav.X + 7, nav.Y + 6, "MODULES", 9, Gold, bold: true);

        const float buttonHeight = 22f;
        float buttonY = nav.Y + 24;
        foreach (ModuleDescriptor module in modules.Take(16))
        {
            var button = new Rectangle(nav.X + 5, buttonY, nav.Width - 10, buttonHeight);
            bool selected = string.Equals(_selectedModuleId, module.ModuleId, StringComparison.Ordinal);
            string label = Gui.FitText(module.Title + (module.Enabled ? "" : "  [OFF]"), button.Width - 8);
            if (Gui.Button(button, label, selected, module.Enabled || module.ModuleId == "modules"))
                _selectedModuleId = module.ModuleId;
            buttonY += 24;
        }

        float bodyX = nav.X + nav.Width + 7;
        float bodyY = navY;
        float bodyWidth = MathF.Max(80, area.X + area.Width - bodyX - 7);
        float bodyHeight = navHeight;
        var body = new Rectangle(bodyX, bodyY, bodyWidth, bodyHeight);
        Rl.DrawRectangleRec(body, PanelSoft);
        Rl.DrawRectangleLinesEx(body, 1f, Border);

        ModuleDescriptor? selectedModule = modules.FirstOrDefault(module =>
            string.Equals(module.ModuleId, _selectedModuleId, StringComparison.Ordinal));
        if (selectedModule is null)
        {
            DrawNotice(body, "No Admin Studio module is selected.", Warning);
            return;
        }

        Gui.SetScope(0x52575360 ^ StringComparer.Ordinal.GetHashCode(selectedModule.ModuleId));
        Gui.TextSized(body.X + 8, body.Y + 7,
            Gui.FitText(selectedModule.Title.ToUpperInvariant(), body.Width - 16), 13, Gold, bold: true);
        Gui.TextSized(body.X + 8, body.Y + 26,
            Gui.FitText(selectedModule.Description, body.Width - 16), 8, Muted);
        var content = new Rectangle(body.X + 7, body.Y + 43, body.Width - 14, body.Height - 49);

        if (!selectedModule.Enabled && selectedModule.ModuleId != "modules")
        {
            DrawNotice(content, "This module is disabled in the server manifest. Re-enable it from Module Manager.", Warning);
            return;
        }

        if (!LocalViewAllowList.Contains(selectedModule.ViewId))
        {
            DrawNotice(content,
                "The server manifest contains this module, but its local renderer is not installed. ViewId: " + selectedModule.ViewId,
                Warning);
            return;
        }

        if (!string.Equals(_lastScrolledModuleId, selectedModule.ModuleId, StringComparison.Ordinal))
        {
            _lastScrolledModuleId = selectedModule.ModuleId;
            _contentScroll = 0;
        }
        float scrollContentHeight = selectedModule.ViewId switch
        {
            "gate" => 620f,
            "modules" => 700f,
            "abilities" => 500f,
            "world-rules" => 440f,
            "world3d" => 500f,
            _ => content.Height
        };
        Gui.BeginScroll(content, ref _contentScroll, scrollContentHeight);
        try
        {
            var scrolledContent = new Rectangle(content.X, content.Y - _contentScroll, content.Width, content.Height);
            switch (selectedModule.ViewId)
            {
                case "overview": DrawOverview(scrolledContent); break;
                case "players": DrawPlayers(scrolledContent); break;
                case "world-rules": DrawWorldRules(scrolledContent); break;
                case "abilities": DrawAbilities(scrolledContent); break;
                case "world-plots": DrawWorldPlots(scrolledContent, connection); break;
                case "gate": DrawGate(scrolledContent, connection); break;
                case "town-economy": DrawTownEconomy(scrolledContent, connection); break;
                case "worldstream": DrawWorldStream(scrolledContent); break;
                case "diskshape": DrawDiskShape(scrolledContent, connection); break;
                case "world3d": DrawWorld3D(scrolledContent, world, connection); break;
                case "async-idc": DrawAsyncIdc(scrolledContent, connection); break;
                case "activity": DrawActivity(scrolledContent); break;
                case "modules": DrawModuleManager(scrolledContent, modules); break;
                default: DrawNotice(scrolledContent, "No local view renderer is registered for " + selectedModule.ViewId, Warning); break;
            }
        }
        finally
        {
            Gui.EndScroll(content);
        }
    }

    private static List<ModuleDescriptor> LoadModules(DbConnection? connection)
    {
        var modules = BuiltInModules.ToDictionary(module => module.ModuleId, StringComparer.Ordinal);
        foreach (object row in ReadRows(connection, "RiftWorldAdminStudioModule"))
        {
            string id = ReadString(row, "ModuleId");
            if (id.Length == 0) continue;
            var descriptor = new ModuleDescriptor(
                id,
                ReadString(row, "Title", id),
                ReadString(row, "Description"),
                ReadString(row, "ViewId"),
                ReadUInt(row, "SortOrder", 500),
                ReadBool(row, "Enabled", true),
                ReadString(row, "ConfigJson", "{}"));
            modules[id] = descriptor;
        }

        // Keep every local built-in available even when the manifest table contains
        // only a few custom entries. Server rows may override built-in metadata.
        return modules.Values
            .OrderBy(module => module.SortOrder)
            .ThenBy(module => module.Title, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static void DrawOverview(Rectangle r)
    {
        float x = r.X + 5;
        float y = r.Y + 4;
        DbConnection? connection = RiftWorldAdminSession.Connection;
        NetClient? player = NetClient.Current;
        DrawText(ref y, x, r.Width, "ADMIN SESSION  " + RiftWorldAdminSession.StatusText,
            RiftWorldAdminSession.CanAdmin ? Good : Warning);
        DrawText(ref y, x, r.Width, "PLAYER SESSION  " + (player?.Status ?? "NOT STARTED"),
            player?.Ready == true ? Good : Muted);
        DrawText(ref y, x, r.Width, "SCENE  " + SceneManager.CurrentName, Text);
        DrawText(ref y, x, r.Width, "REMOTE PLAYERS  " + (player?.WorldStreamRemotePlayers ?? 0), Text);
        y += 4;
        DrawText(ref y, x, r.Width, "DATABASE SNAPSHOT", Gold);
        DrawText(ref y, x, r.Width, "CHARACTERS  " + RiftWorldAdminSession.Players.Count, Text);
        DrawText(ref y, x, r.Width, "MONSTERS  " + RiftWorldAdminSession.Monsters.Count, Text);
        DrawText(ref y, x, r.Width, "RIFTS  " + RiftWorldAdminSession.Rifts.Count, Text);
        DrawText(ref y, x, r.Width, "INVENTORY ROWS  " + RiftWorldAdminSession.Inventory.Count, Text);
        DrawText(ref y, x, r.Width, "ABILITIES  " + RiftWorldAdminSession.Abilities.Count, Text);
        DrawText(ref y, x, r.Width, "PLOT ROWS  " + ReadRows(connection, "WorldPlotParcel").Count, Text);
        DrawText(ref y, x, r.Width, "GATE RULES  " + ReadRows(connection, "WorldPlotGateRule").Count, Text);
        DrawText(ref y, x, r.Width, "TOWN AUCTIONS  " + ReadRows(connection, "WorldPlotTownAuctionListing").Count, Text);
        y += 5;
        DrawText(ref y, x, r.Width, "QUICK ACTIONS", Gold);
        if (Button(r, x, ref y, "SPAWN EXTRA WAVE", RiftWorldAdminSession.CanAdmin))
        {
            RiftWorldAdminSession.SpawnExtraWave();
            _status = "Spawn-extra-wave request queued through the existing command bus.";
        }
        if (Button(r, x, ref y, "PRINT ADMIN DASHBOARD", RiftWorldAdminSession.CanAdmin))
        {
            RiftWorldAdminSession.PrintDashboard();
            _status = "Dashboard request queued.";
        }
        DrawNotice(new Rectangle(x, MathF.Min(y + 2, r.Y + r.Height - 43), r.Width - 10, 35), _status,
            _status.Contains("ERROR", StringComparison.OrdinalIgnoreCase) ? Bad : Muted);
    }

    private static void DrawPlayers(Rectangle r)
    {
        float x = r.X + 5;
        float y = r.Y + 4;
        DrawText(ref y, x, r.Width, "SERVER-SUBSCRIBED CHARACTER CACHE", Gold);
        IReadOnlyList<PlayerCharacter> players = RiftWorldAdminSession.Players;
        DrawText(ref y, x, r.Width, "TOTAL CHARACTERS  " + players.Count, Text);
        foreach (PlayerCharacter player in players.Take(7))
        {
            string name = ReadString(player!, "Name", "Player");
            string level = ReadString(player!, "Level", "?");
            string gold = ReadString(player!, "Gold", "?");
            DrawText(ref y, x, r.Width, name + "  |  LV " + level + "  |  GOLD " + gold, Text);
        }
        if (players.Count == 0)
            DrawText(ref y, x, r.Width, "No player rows are currently available in the shared subscription.", Muted);
        y += 5;
        DrawText(ref y, x, r.Width, "IDENTITY AND WALLET OPERATIONS REMAIN SERVER-AUTHORITATIVE.", Muted);
    }

    private static void DrawWorldRules(Rectangle r)
    {
        EnsureWorldDraft();
        float x = r.X + 5;
        float y = r.Y + 4;
        float w = r.Width - 10;
        DrawText(ref y, x, w, "GLOBAL ENCOUNTER SETTINGS", Gold);
        DrawFieldLabel(x, y, "Wave count");
        Gui.FloatField(new Rectangle(x, y + 14, w, 24), "studio-wave-count", ref _waveDraft, 1f, integer: true);
        y += 45;
        DrawFieldLabel(x, y, "Ability damage multiplier (%)");
        Gui.FloatField(new Rectangle(x, y + 14, w, 24), "studio-damage-multiplier", ref _damageDraft, 1f, integer: true);
        y += 45;
        Gui.Checkbox(new Rectangle(x, y, w, 25), "studio-bosses", "Boss spawning enabled", ref _bossDraft, RiftWorldAdminSession.CanAdmin);
        y += 30;
        Gui.Checkbox(new Rectangle(x, y, w, 25), "studio-respawn", "Respawn waves enabled", ref _respawnDraft, RiftWorldAdminSession.CanAdmin);
        y += 36;
        if (Gui.Button(new Rectangle(x, y, w, 29), "APPLY WORLD RULES", enabled: RiftWorldAdminSession.CanAdmin))
        {
            if (!float.IsFinite(_waveDraft) || !float.IsFinite(_damageDraft) || _waveDraft < 0 || _damageDraft < 0 ||
                _waveDraft > uint.MaxValue || _damageDraft > uint.MaxValue)
                _status = "Invalid world rule values. Enter non-negative whole numbers.";
            else
            {
                RiftWorldAdminSession.ApplyWorldRules((uint)MathF.Round(_waveDraft), _bossDraft, _respawnDraft,
                    (uint)MathF.Round(_damageDraft));
                _status = "World-rules update queued; server table synchronization is the confirmation.";
            }
        }
        y += 37;
        DrawNotice(new Rectangle(x, y, w, MathF.Max(30, r.Y + r.Height - y - 2)), _status, Muted);
    }

    private static void EnsureWorldDraft()
    {
        if (_worldDraftLoaded && _worldDraftRevision == RiftWorldAdminSession.SettingsRevision) return;
        _worldDraftLoaded = true;
        _worldDraftRevision = RiftWorldAdminSession.SettingsRevision;
        object? settings = RiftWorldAdminSession.Settings;
        if (settings is null) return;
        _waveDraft = ReadFloat(settings, "WaveSpawnCount", _waveDraft);
        _damageDraft = ReadFloat(settings, "AbilityDamageMultiplierPercent", _damageDraft);
        _bossDraft = ReadBool(settings, "BossesEnabled", _bossDraft);
        _respawnDraft = ReadBool(settings, "RespawnEnabled", _respawnDraft);
    }

    private static void DrawAbilities(Rectangle r)
    {
        float x = r.X + 5;
        float y = r.Y + 4;
        float w = r.Width - 10;
        DrawText(ref y, x, w, "ABILITY CATALOG  " + RiftWorldAdminSession.Abilities.Count, Gold);
        DrawFieldLabel(x, y, "Ability code");
        Gui.TextField(new Rectangle(x, y + 14, w, 25), "studio-ability-code", ref _abilityCode, "e.g. mend");
        y += 45;
        DrawFieldLabel(x, y, "Target monster ID");
        Gui.TextField(new Rectangle(x, y + 14, w, 25), "studio-monster-id", ref _monsterId, "unsigned monster ID");
        y += 45;
        Gui.Checkbox(new Rectangle(x, y, w, 24), "studio-ability-enabled", "Ability enabled", ref _abilityRuleEnabled, RiftWorldAdminSession.CanAdmin);
        y += 31;
        if (Button(r, x, ref y, "LEARN ABILITY", RiftWorldAdminSession.CanAdmin))
        {
            RiftWorldAdminSession.LearnAbility(_abilityCode.Trim());
            _status = "Learn-ability request queued.";
        }
        if (Button(r, x, ref y, "SET ABILITY ENABLED STATE", RiftWorldAdminSession.CanAdmin))
        {
            RiftWorldAdminSession.SetAbilityEnabled(_abilityCode.Trim(), _abilityRuleEnabled);
            _status = "Ability state update queued.";
        }
        if (Button(r, x, ref y, "CAST ON MONSTER", RiftWorldAdminSession.CanAdmin))
        {
            if (ulong.TryParse(_monsterId, NumberStyles.None, CultureInfo.InvariantCulture, out ulong id))
            {
                RiftWorldAdminSession.CastAbility(_abilityCode.Trim(), id);
                _status = "Ability cast request queued.";
            }
            else _status = "Monster ID must be a non-negative integer.";
        }
        y += 3;
        foreach (object ability in RiftWorldAdminSession.Abilities.Cast<object>().Take(4))
            DrawText(ref y, x, w, ReadString(ability, "Code", ReadString(ability, "Name", "Ability")) +
                "  |  " + ReadString(ability, "Power", "") + " power", Text);
        DrawNotice(new Rectangle(x, MathF.Min(y + 2, r.Y + r.Height - 34), w,
            MathF.Max(25, r.Y + r.Height - y - 2)), _status, Muted);
    }

    private static bool _abilityRuleEnabled = true;

    private static void DrawWorldPlots(Rectangle r, DbConnection? connection)
    {
        float x = r.X + 5;
        float y = r.Y + 4;
        float w = r.Width - 10;
        List<object> plots = ReadRows(connection, "WorldPlotParcel");
        DrawText(ref y, x, w, "PERSISTENT PARCEL DIRECTORY  " + plots.Count, Gold);
        foreach (object plot in plots.Take(5))
        {
            string id = ReadString(plot, "PlotId");
            string scene = ReadString(plot, "SceneId");
            string owner = ReadString(plot, "Owner", "unowned");
            string state = ReadBool(plot, "Owned") ? "OWNED" : ReadBool(plot, "IsForSale") ? "FOR SALE" : "UNOWNED";
            if (Button(r, x, ref y, Gui.FitText(id + "  |  " + state, w - 2), true))
                _selectedPlotId = id;
            DrawText(ref y, x + 4, w - 4, "SCENE " + scene + "  /  OWNER " + Short(owner), Muted);
        }
        if (plots.Count == 0)
            DrawText(ref y, x, w, "No plot rows are currently available.", Muted);
        y += 3;
        DrawText(ref y, x, w, "SELECTED PLOT  " + _selectedPlotId, Text);
        if (Button(r, x, ref y, "OPEN GATE RULES", true)) _selectedModuleId = "gate";
        if (Button(r, x, ref y, "OPEN TOWN ECONOMY", true)) _selectedModuleId = "town-economy";
        DrawText(ref y, x, w, "Native placement and plot replication continue through the existing WorldPlot integration.", Muted);
    }

    private static void DrawGate(Rectangle r, DbConnection? connection)
    {
        float x = r.X + 5;
        float y = r.Y + 3;
        float w = r.Width - 10;
        Gui.TextSized(x, y, "PLOT ID", 9, Muted);
        Gui.TextField(new Rectangle(x, y + 13, w, 24), "studio-gate-plot", ref _selectedPlotId, "plot-001");
        y += 42;
        if (!string.Equals(_gatePlotDraftId, _selectedPlotId, StringComparison.Ordinal))
        {
            _gatePlotDraftId = _selectedPlotId;
            object? monitor = FindRow(connection, "WorldPlotGateMonitor", "PlotId", _selectedPlotId);
            _gateEnabledDraft = monitor is not null && ReadBool(monitor, "Enabled");
        }
        Gui.Checkbox(new Rectangle(x, y, w, 24), "studio-gate-enabled", "Gate monitor enabled", ref _gateEnabledDraft, RiftWorldAdminSession.CanAdmin);
        y += 27;
        if (Button(r, x, ref y, "SAVE GATE MONITOR", RiftWorldAdminSession.CanAdmin))
            SetStatus(RiftWorldCommandBus.Dispatch(new WorldPlotGateConfigureCommand(_selectedPlotId.Trim(), _gateEnabledDraft)));

        DrawText(ref y, x, w, "RULE CONFIGURATION", Gold);
        Gui.TextField(new Rectangle(x, y, w, 23), "studio-gate-rule-id", ref _gateRuleId, "gate-rule-id");
        y += 27;
        string[] subjects = { "item", "key", "rarity", "player", "prefab", "entity", "tag" };
        int subjectIndex = Math.Max(0, Array.IndexOf(subjects, _gateSubjectType));
        if (Gui.Dropdown(new Rectangle(x, y, w, 23), "studio-gate-subject", subjects, ref subjectIndex, RiftWorldAdminSession.CanAdmin))
            _gateSubjectType = subjects[Math.Clamp(subjectIndex, 0, subjects.Length - 1)];
        y += 27;
        Gui.TextField(new Rectangle(x, y, w, 23), "studio-gate-match", ref _gateMatchValue, "exact match value");
        y += 27;
        string[] effects = { "deny", "allow" };
        int effectIndex = Math.Max(0, Array.IndexOf(effects, _gateEffect));
        if (Gui.Dropdown(new Rectangle(x, y, w, 23), "studio-gate-effect", effects, ref effectIndex, RiftWorldAdminSession.CanAdmin))
            _gateEffect = effects[Math.Clamp(effectIndex, 0, effects.Length - 1)];
        y += 27;
        Gui.TextField(new Rectangle(x, y, w, 23), "studio-gate-message", ref _gateMessage, "rejection message");
        y += 27;
        Gui.Checkbox(new Rectangle(x, y, w, 23), "studio-gate-rule-enabled", "Rule enabled", ref _gateRuleEnabled, RiftWorldAdminSession.CanAdmin);
        y += 28;
        if (Button(r, x, ref y, "SAVE / UPDATE RULE", RiftWorldAdminSession.CanAdmin))
            SetStatus(RiftWorldCommandBus.Dispatch(new WorldPlotGateUpsertRuleCommand(
                _selectedPlotId.Trim(), _gateRuleId.Trim(), _gateSubjectType, _gateMatchValue.Trim(),
                _gateEffect, _gateMessage, _gateRuleEnabled)));
        if (Button(r, x, ref y, "DELETE RULE", RiftWorldAdminSession.CanAdmin))
            SetStatus(RiftWorldCommandBus.Dispatch(new WorldPlotGateDeleteRuleCommand(_selectedPlotId.Trim(), _gateRuleId.Trim())));
        if (Button(r, x, ref y, "TEST MY INVENTORY", NetClient.Current?.Ready == true))
            SetStatus(RiftWorldCommandBus.Dispatch(new WorldPlotGateAdmissionCommand(_selectedPlotId.Trim())));

        List<object> rules = ReadRows(connection, "WorldPlotGateRule")
            .Where(row => string.Equals(ReadString(row, "PlotId"), _selectedPlotId, StringComparison.Ordinal))
            .ToList();
        DrawText(ref y, x, w, "SERVER RULES  " + rules.Count + "  /  " + _status, Muted);
        foreach (object rule in rules.Take(2))
            DrawText(ref y, x, w, Gui.FitText(ReadString(rule, "RuleId") + "  " +
                ReadString(rule, "Effect") + "  " + ReadString(rule, "SubjectType") + "=" +
                ReadString(rule, "MatchValue"), w), Text);
        DrawNotice(new Rectangle(x, MathF.Min(y + 2, r.Y + r.Height - 31), w,
            MathF.Max(24, r.Y + r.Height - y - 2)),
            "Note: this UI configures the server gate rules. The physical SharpEngine collision/entry trigger still must call RequestWorldPlotGateEntry; a client-only UI is not an enforcement boundary.", Warning);
    }

    private static void DrawTownEconomy(Rectangle r, DbConnection? connection)
    {
        float x = r.X + 5;
        float y = r.Y + 4;
        float w = r.Width - 10;
        DrawText(ref y, x, w, "TOWN ECONOMY SNAPSHOT", Gold);
        DrawText(ref y, x, w, "TOWNS  " + ReadRows(connection, "WorldPlotTown").Count, Text);
        DrawText(ref y, x, w, "AUCTION LISTINGS  " + ReadRows(connection, "WorldPlotTownAuctionListing").Count, Text);
        DrawText(ref y, x, w, "BIDS  " + ReadRows(connection, "WorldPlotTownAuctionBid").Count, Text);
        DrawText(ref y, x, w, "NPC BUYERS  " + ReadRows(connection, "WorldPlotNpcBuyer").Count, Text);
        y += 6;
        if (Button(r, x, ref y, "SEED NPC BUYERS", RiftWorldAdminSession.CanAdmin))
            InvokeTownReducer(connection, "SeedWorldPlotNpcBuyers");
        if (Button(r, x, ref y, "PROCESS AUCTION TICK", RiftWorldAdminSession.CanAdmin))
            InvokeTownReducer(connection, "ProcessWorldPlotTownAuctionTick");
        if (Button(r, x, ref y, "OPEN TOWN AUCTION PAGE", true))
            _status = "The existing full auction panel remains available from the editor workspace; this in-play page exposes its service controls and live counts.";
        DrawNotice(new Rectangle(x, MathF.Min(y + 2, r.Y + r.Height - 36), w,
            MathF.Max(27, r.Y + r.Height - y - 2)), _status, Muted);
    }

    private static void InvokeTownReducer(DbConnection? connection, string reducer)
    {
        if (!RiftWorldAdminSession.CanAdmin || connection is null)
        {
            _status = "Town economy admin connection is not authorized.";
            return;
        }
        try
        {
            TownAuctionReducerInvoker.Invoke(connection, reducer);
            _status = reducer + " queued through the existing shared admin connection.";
        }
        catch (Exception ex)
        {
            _status = "TOWN ERROR: " + ex.GetBaseException().Message;
        }
    }

    private static void DrawWorldStream(Rectangle r)
    {
        float x = r.X + 5;
        float y = r.Y + 4;
        float w = r.Width - 10;
        NetClient? player = NetClient.Current;
        DrawText(ref y, x, w, "PLAYER WORLDSTREAM LINK", Gold);
        DrawText(ref y, x, w, "CONNECTION  " + (player?.Status ?? "NOT STARTED"), player?.Ready == true ? Good : Warning);
        DrawText(ref y, x, w, "WORLDSTREAM  " + (player?.WorldStreamStatus ?? "NOT AVAILABLE"), Text);
        DrawText(ref y, x, w, "REMOTE PLAYERS  " + (player?.WorldStreamRemotePlayers ?? 0), Text);
        DrawText(ref y, x, w, "LAST SYNC  " + (player?.WorldStreamLastSync ?? "Never"), Text);
        DrawText(ref y, x, w, "ENTITY ID  " + (player?.WorldStreamPlayerEntityId ?? "-"), Muted);
        DrawNotice(new Rectangle(x, y + 3, w, MathF.Max(30, r.Y + r.Height - y - 4)),
            "Player networking keeps its existing player identity and NetClient. Admin tools continue to use the shared admin connection.", Muted);
    }

    private static void DrawDiskShape(Rectangle r, DbConnection? connection)
    {
        float x = r.X + 5;
        float y = r.Y + 4;
        float w = r.Width - 10;
        DrawText(ref y, x, w, "DISKSHAPE DATABASE BRIDGE", Gold);
        DrawText(ref y, x, w, "SHAPES  " + ReadRows(connection, "DiskShape").Count, Text);
        DrawText(ref y, x, w, "EVENTS  " + ReadRows(connection, "DiskEvent").Count, Text);
        DrawText(ref y, x, w, "SOURCE LINKS  " + ReadRows(connection, "DiskShapeSourceLink").Count, Text);
        DrawText(ref y, x, w, "STATUS  " + (connection is null ? "WAITING FOR ADMIN DB" : "READING SHARED SUBSCRIPTION"),
            connection is null ? Warning : Good);
        DrawNotice(new Rectangle(x, y + 3, w, MathF.Max(30, r.Y + r.Height - y - 4)),
            "The existing DiskShapeJsonBridge remains responsible for its file synchronization and CRUD behaviour; this page reports the shared server snapshot without creating another bridge.", Muted);
    }

    private static void DrawWorld3D(Rectangle r, World world, DbConnection? connection)
    {
        float x = r.X + 5;
        float y = r.Y + 4;
        float w = r.Width - 10;
        DrawText(ref y, x, w, "WORLD3D ASYNC SCENE DELIVERY", Gold);
        DrawText(ref y, x, w, "ACTIVE SCENE  " + SceneManager.CurrentName, Text);
        DrawText(ref y, x, w, "UPLOAD STATUS  " + RiftWorldWorld3DSceneSync.RuntimeStatus, Muted);
        if (connection is null)
        {
            DrawNotice(new Rectangle(x, y + 5, w, 42), "Shared admin database is not connected.", Warning);
            return;
        }

        List<WorldPlotParcel> plots = connection.Db.WorldPlotParcel.Iter()
            .OrderBy(plot => plot.PlotId, StringComparer.Ordinal)
            .ToList();
        DrawText(ref y, x, w, "PLOT SCENES  " + plots.Count, Text);
        foreach (WorldPlotParcel plot in plots.Take(4))
        {
            if (Button(r, x, ref y, Gui.FitText(plot.PlotId + "  /  " + plot.SceneId, w - 2), true))
                _selectedPlotId = plot.PlotId;
        }
        WorldPlotParcel? selected = plots.FirstOrDefault(plot =>
            string.Equals(plot.PlotId, _selectedPlotId, StringComparison.Ordinal));
        if (selected is null)
        {
            DrawText(ref y, x, w, "Select a plot above.", Warning);
            return;
        }
        DrawText(ref y, x, w, "SELECTED  " + selected.PlotId + "  /  " + selected.SceneId, Text);
        bool sceneMatches = string.Equals(SceneManager.CurrentName, selected.SceneId, StringComparison.OrdinalIgnoreCase);
        DrawText(ref y, x, w, sceneMatches ? "LOCAL SCENE MATCHES PLOT" : "OPEN THE SELECTED PLOT SCENE FIRST",
            sceneMatches ? Good : Warning);
        // RIFTWORLD_MAINCLOUD_ADMIN_STUDIO_UPLOAD_V1
        if (Button(r, x, ref y, "UPLOAD CURRENT SCENE TO MAIN RIFTWORLD CLOUD", sceneMatches && RiftWorldAdminSession.CanAdmin))
        {
            RiftWorldMainCloudSceneClient.UploadCurrentScene(connection, world, selected);
            _status = RiftWorldMainCloudSceneClient.Status;
        }
        if (Button(r, x, ref y, "UPLOAD CURRENT SCENE THROUGH ASYNC IDC", sceneMatches && RiftWorldAdminSession.CanAdmin && RiftWorldMainCloudSceneClient.LegacyAsyncIdcEnabled))
        {
            RiftWorldWorld3DSceneSync.UploadFromRuntime(world, selected);
            _status = RiftWorldWorld3DSceneSync.RuntimeStatus;
        }
    }

    private static void DrawAsyncIdc(Rectangle r, DbConnection? connection)
    {
        float x = r.X + 5;
        float y = r.Y + 4;
        float w = r.Width - 10;
        DrawText(ref y, x, w, "EXISTING ASYNC IDC TRANSPORT", Gold);
        DrawText(ref y, x, w, "PUBLIC SCENE UPLOAD SESSIONS  " + ReadRows(connection, "RiftWorldWorld3DSceneUploadSession").Count, Text);
        DrawText(ref y, x, w, "PUBLIC SCENE HEADS  " + ReadRows(connection, "RiftWorldWorld3DSceneHead").Count, Text);
        DrawText(ref y, x, w, "GENERIC IDC OUTBOX / FAILURES  SERVER-PRIVATE", Warning);
        y += 5;
        if (Button(r, x, ref y, "PUBLISH ADMIN STUDIO SNAPSHOT", RiftWorldAdminSession.CanAdmin))
        {
            try
            {
                string payload = JsonSerializer.Serialize(new
                {
                    source = "riftworld.admin-studio.playmode",
                    scene = SceneManager.CurrentName,
                    adminIdentity = RiftWorldAdminSession.Identity,
                    players = RiftWorldAdminSession.Players.Count,
                    plots = ReadRows(connection, "WorldPlotParcel").Count,
                    gateRules = ReadRows(connection, "WorldPlotGateRule").Count,
                    towns = ReadRows(connection, "WorldPlotTown").Count,
                    auctions = ReadRows(connection, "WorldPlotTownAuctionListing").Count
                });
                RiftWorldCommandResult result = RiftWorldAsyncIdcClient.Publish("admin.studio.snapshot", payload);
                _status = result.Message;
            }
            catch (Exception ex)
            {
                _status = "ASYNC IDC ERROR: " + ex.GetBaseException().Message;
            }
        }
        DrawNotice(new Rectangle(x, y + 4, w, MathF.Max(30, r.Y + r.Height - y - 5)),
            "This uses PublishRiftWorldAsyncEvent and the existing receiver configuration. Generic outbox/failure rows are not public in the client schema, so verify delivery in the existing receiver/private document. No second transport or connection is created. " + _status,
            Muted);
    }

    private static void DrawActivity(Rectangle r)
    {
        float x = r.X + 5;
        float y = r.Y + 4;
        float w = r.Width - 10;
        DrawText(ref y, x, w, "RECENT RIFTWORLD SESSION LOG", Gold);
        IReadOnlyList<string> messages = RiftWorldAdminSession.RecentLogs(12);
        foreach (string message in messages.Take(11))
            DrawText(ref y, x, w, Gui.FitText(message, w), Text, 12);
        if (messages.Count == 0)
            DrawText(ref y, x, w, "No session messages have been recorded yet.", Muted);
    }

    private static void DrawModuleManager(Rectangle r, List<ModuleDescriptor> modules)
    {
        float x = r.X + 5;
        float y = r.Y + 3;
        float w = r.Width - 10;
        DrawText(ref y, x, w, "SERVER-BACKED MODULE MANIFEST", Gold);
        foreach (ModuleDescriptor module in modules.Take(4))
        {
            string state = module.Enabled ? "ON" : "OFF";
            if (Button(r, x, ref y, Gui.FitText(module.Title + "  /  " + state, w - 2), true))
                LoadModuleDraft(module);
        }
        y += 2;
        DrawText(ref y, x, w, "MODULE ID", Muted, 9);
        Gui.TextField(new Rectangle(x, y, w, 22), "studio-module-id", ref _moduleDraftId, "module-id");
        y += 25;
        DrawText(ref y, x, w, "TITLE", Muted, 9);
        Gui.TextField(new Rectangle(x, y, w, 22), "studio-module-title", ref _moduleDraftTitle, "display title");
        y += 25;
        DrawText(ref y, x, w, "DESCRIPTION", Muted, 9);
        Gui.TextField(new Rectangle(x, y, w, 22), "studio-module-description", ref _moduleDraftDescription, "description");
        y += 25;
        DrawText(ref y, x, w, "LOCAL VIEW ID", Muted, 9);
        string[] views = LocalViewAllowList.OrderBy(value => value, StringComparer.Ordinal).ToArray();
        int viewIndex = Math.Max(0, Array.IndexOf(views, _moduleDraftViewId));
        if (Gui.Dropdown(new Rectangle(x, y, w, 22), "studio-module-view", views, ref viewIndex, RiftWorldAdminSession.CanAdmin))
            _moduleDraftViewId = views[Math.Clamp(viewIndex, 0, views.Length - 1)];
        y += 25;
        DrawText(ref y, x, w, "SORT ORDER", Muted, 9);
        Gui.TextField(new Rectangle(x, y, w, 22), "studio-module-order", ref _moduleDraftSortOrder, "200");
        y += 25;
        Gui.Checkbox(new Rectangle(x, y, w, 22), "studio-module-enabled", "Module enabled", ref _moduleDraftEnabled, RiftWorldAdminSession.CanAdmin);
        y += 25;
        if (Button(r, x, ref y, "SAVE MODULE TO SPACETIMEDB", RiftWorldAdminSession.CanAdmin))
        {
            if (!uint.TryParse(_moduleDraftSortOrder, NumberStyles.None, CultureInfo.InvariantCulture, out uint order))
                _status = "Sort order must be a non-negative whole number.";
            else
            {
                string moduleId = _moduleDraftId.Trim();
                string title = _moduleDraftTitle.Trim();
                string description = _moduleDraftDescription.Trim();
                RiftWorldCommandResult command = RiftWorldCommandBus.Dispatch(new AdminStudioModuleUpsertCommand(
                    moduleId, title, description, _moduleDraftViewId, order, _moduleDraftEnabled, _moduleDraftConfig));
                SetStatus(command);
                if (command.Accepted)
                    PublishManifestEvent("admin.studio.module.upsert", new
                    {
                        moduleId, title, description, viewId = _moduleDraftViewId,
                        sortOrder = order, enabled = _moduleDraftEnabled, configJson = _moduleDraftConfig
                    });
            }
        }
        if (Button(r, x, ref y, "SET ENABLED / DISABLED", RiftWorldAdminSession.CanAdmin) && _moduleDraftId.Trim().Length > 0)
        {
            string moduleId = _moduleDraftId.Trim();
            var command = RiftWorldCommandBus.Dispatch(new AdminStudioModuleSetEnabledCommand(moduleId, _moduleDraftEnabled));
            SetStatus(command);
            if (command.Accepted)
                PublishManifestEvent("admin.studio.module.enabled", new { moduleId, enabled = _moduleDraftEnabled });
        }
        if (Button(r, x, ref y, "DELETE CUSTOM MODULE", RiftWorldAdminSession.CanAdmin) && _moduleDraftId.Trim().Length > 0)
        {
            string moduleId = _moduleDraftId.Trim();
            var command = RiftWorldCommandBus.Dispatch(new AdminStudioModuleDeleteCommand(moduleId));
            SetStatus(command);
            if (command.Accepted)
                PublishManifestEvent("admin.studio.module.delete", new { moduleId });
        }
        DrawNotice(new Rectangle(x, MathF.Min(y + 2, r.Y + r.Height - 30), w,
            MathF.Max(23, r.Y + r.Height - y - 2)),
            "The manifest stores UI metadata and selects allow-listed local views. It cannot download or execute arbitrary remote modules. " + _status,
            Muted);
    }

    private static void LoadModuleDraft(ModuleDescriptor module)
    {
        _moduleDraftId = module.ModuleId;
        _moduleDraftTitle = module.Title;
        _moduleDraftDescription = module.Description;
        _moduleDraftViewId = module.ViewId;
        _moduleDraftSortOrder = module.SortOrder.ToString(CultureInfo.InvariantCulture);
        _moduleDraftEnabled = module.Enabled;
        _moduleDraftConfig = module.ConfigJson;
    }

    private static void SetStatus(RiftWorldCommandResult result)
    {
        _status = result.Accepted
            ? result.Message + " (queued; wait for subscribed table/result updates)"
            : "ERROR: " + result.Message;
    }

    private static void PublishManifestEvent(string eventType, object payload)
    {
        try
        {
            string json = JsonSerializer.Serialize(payload);
            RiftWorldCommandResult asyncResult = RiftWorldAsyncIdcClient.Publish(eventType, json);
            _status += asyncResult.Accepted
                ? " / Async IDC event queued; verify receiver delivery in the outbox."
                : " / Async IDC event rejected: " + asyncResult.Message;
        }
        catch (Exception ex)
        {
            _status += " / Async IDC publish error: " + ex.GetBaseException().Message;
        }
    }

    private static bool Button(Rectangle bounds, float x, ref float y, string text, bool enabled)
    {
        var button = new Rectangle(x, y, MathF.Max(80, bounds.Width - 10), 23);
        bool clicked = Gui.Button(button, text, enabled: enabled);
        y += 26;
        return clicked;
    }

    private static void DrawText(ref float y, float x, float width, string text, Color? color = null, int size = 10)
    {
        Gui.TextSized(x, y, Gui.FitText(text, MathF.Max(20, width - 4)), size, color ?? Text);
        y += size + 7;
    }

    private static void DrawFieldLabel(float x, float y, string label) => Gui.TextSized(x, y, label, 9, Muted);

    private static void DrawNotice(Rectangle r, string text, Color color)
    {
        if (r.Width <= 0 || r.Height <= 0) return;
        Rl.DrawRectangleRec(r, Panel);
        Rl.DrawRectangleLinesEx(r, 1f, Border);
        Gui.TextSized(r.X + 5, r.Y + 5, Gui.FitText(text, r.Width - 10), 9, color);
    }

    private static List<object> ReadRows(DbConnection? connection, string tableName)
    {
        if (connection is null) return new List<object>();
        try
        {
            object db = connection.Db;
            Type dbType = db.GetType();
            object? table = dbType.GetProperty(tableName, BindingFlags.Instance | BindingFlags.Public)?.GetValue(db)
                ?? dbType.GetField(tableName, BindingFlags.Instance | BindingFlags.Public)?.GetValue(db);
            if (table is null) return new List<object>();
            MethodInfo? iter = table.GetType().GetMethod("Iter", BindingFlags.Instance | BindingFlags.Public,
                binder: null, types: Type.EmptyTypes, modifiers: null);
            if (iter?.Invoke(table, null) is not IEnumerable rows) return new List<object>();
            var result = new List<object>();
            foreach (object? row in rows)
                if (row is not null) result.Add(row);
            return result;
        }
        catch (Exception ex)
        {
            RiftWorldAdminSession.LogMessage("[ADMIN STUDIO] Could not read table " + tableName + ": " + ex.GetBaseException().Message);
            return new List<object>();
        }
    }

    private static object? FindRow(DbConnection? connection, string tableName, string field, string value) =>
        ReadRows(connection, tableName).FirstOrDefault(row =>
            string.Equals(ReadString(row, field), value, StringComparison.Ordinal));

    private static object? GetMember(object row, string name)
    {
        Type type = row.GetType();
        return type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public)?.GetValue(row)
            ?? type.GetField(name, BindingFlags.Instance | BindingFlags.Public)?.GetValue(row);
    }

    private static string ReadString(object row, string name, string fallback = "") =>
        Convert.ToString(GetMember(row, name), CultureInfo.InvariantCulture) ?? fallback;

    private static bool ReadBool(object row, string name, bool fallback = false)
    {
        object? value = GetMember(row, name);
        return value is null ? fallback : Convert.ToBoolean(value, CultureInfo.InvariantCulture);
    }

    private static uint ReadUInt(object row, string name, uint fallback = 0)
    {
        object? value = GetMember(row, name);
        try { return value is null ? fallback : Convert.ToUInt32(value, CultureInfo.InvariantCulture); }
        catch { return fallback; }
    }

    private static float ReadFloat(object row, string name, float fallback = 0)
    {
        object? value = GetMember(row, name);
        try { return value is null ? fallback : Convert.ToSingle(value, CultureInfo.InvariantCulture); }
        catch { return fallback; }
    }

    private static string Short(string value) =>
        string.IsNullOrWhiteSpace(value) ? "-" : value.Length <= 13 ? value : value.Substring(0, 6) + "..." + value.Substring(value.Length - 4);
}
