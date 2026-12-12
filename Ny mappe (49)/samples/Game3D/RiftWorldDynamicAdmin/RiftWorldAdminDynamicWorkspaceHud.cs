#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Raylib_cs;
using RiftWorld.Net;
using SharpEngine.Graphics3D;
using SharpEngine.Graphics3D.Editor;
using Game3D.RiftWorldDynamicAdmin;
using Rl = Raylib_cs.Raylib;

namespace Game3D;

/// <summary>
/// Main F8 workspace surface. The workspace catalog and controller own navigation
/// and state; every write is sent through RiftWorldAdminWorkspaceBusTransport to the
/// existing RiftWorldCommandBus and its one shared NetClient connection.
/// </summary>
public static class RiftWorldAdminDynamicWorkspaceHud
{
    private static bool _configured;
    private static string _search = string.Empty;
    private static float _navigationScroll;
    private static float _editorScroll;
    private static readonly Dictionary<string, float> _editorScrollById = new(StringComparer.OrdinalIgnoreCase);
    private static string _status = "Workspace ready.";

    private static string _playerIdentity = string.Empty;
    private static string _plotId = "plot-001"; // Plots & Ownership editor
    private static string _gatePlotId = "plot-001";
    private static string _dungeonPlotId = "plot-001";
    private static string _townPlotId = "plot-001";
    private static string _memberIdentity = string.Empty;
    private static string _memberRole = "visitor";
    private static bool _memberGranted = true;
    private static float _waves = 5;
    private static float _damagePercent = 100;
    private static bool _bossesEnabled = true;
    private static bool _respawnEnabled = true;
    private static string _abilityCode = "mend";
    private static bool _abilityEnabled = true;
    private static string _ruleId = "gate-rule-001";
    private static string _subjectType = "item";
    private static string _matchValue = "Warden's Relic";
    private static string _gateEffect = "deny";
    private static string _gateMessage = "This item is not permitted inside this plot.";
    private static bool _gateRuleEnabled = true;
    private static string _listingId = string.Empty;
    private static string _bidAmount = "100";
    private static string _townXpAmount = "50";
    private static string _townDamageAmount = "100";
    private static string _townDamageSource = "admin-workspace";
    private static string _dungeonType = "standard";
    private static string _difficulty = "normal";
    private static float _partySize = 4;
    private static bool _dungeonEnabled = true;
    private static string _eventType = "admin.workspace.test";
    private static string _eventPayload = "{\"source\":\"game3d-admin-workspace\",\"message\":\"test event\"}";
    private static string _moduleId = "overview";
    private static bool _moduleEnabled = true;

    private static readonly Color Panel = new(12, 15, 22, 238);
    private static readonly Color PanelSoft = new(20, 24, 33, 242);
    private static readonly Color Border = new(91, 77, 53, 255);
    private static readonly Color Gold = new(231, 190, 112, 255);
    private static readonly Color Text = new(230, 230, 224, 255);
    private static readonly Color Muted = new(156, 164, 176, 255);
    private static readonly Color Good = new(100, 205, 132, 255);
    private static readonly Color Warning = new(235, 185, 90, 255);
    private static readonly Color Bad = new(222, 105, 96, 255);

    public static void DrawPage(Rectangle area, World world)
    {
        EnsureConfigured();
        var controller = RiftWorldDynamicAdminWorkspace.Controller;
        var state = controller.State;

        Rl.DrawRectangleRec(area, Panel);
        Rl.DrawRectangleLinesEx(area, 1f, Border);
        Gui.SetScope(0x52574457);

        float x = area.X + 8;
        float y = area.Y + 5;
        Gui.TextSized(x, y, "RIFTWORLD  /  DYNAMIC ADMIN WORKSPACE", 13, Gold, bold: true);
        y += 20;
        NetClient? player = NetClient.Current;
        string connection = RiftWorldAdminSession.CanAdmin
            ? "ADMIN AUTHORIZED"
            : RiftWorldAdminSession.IsSubscribed ? "PLAYER LINK READY / ADMIN READ-ONLY" : "WAITING FOR SHARED CONNECTION";
        Gui.TextSized(x, y, Gui.FitText(connection, area.Width - 18), 8,
            RiftWorldAdminSession.CanAdmin ? Good : Warning);

        float navWidth = Math.Clamp(area.Width * 0.32f, 105f, 132f);
        float navY = area.Y + 43;
        float navHeight = area.Height - 50;
        var navigation = new Rectangle(area.X + 7, navY, navWidth, navHeight);
        Rl.DrawRectangleRec(navigation, PanelSoft);
        Rl.DrawRectangleLinesEx(navigation, 1f, Border);
        Gui.TextSized(navigation.X + 7, navigation.Y + 5, "SUB-EDITORS", 8, Gold, bold: true);

        string previousSearch = _search;
        Gui.TextField(new Rectangle(navigation.X + 5, navigation.Y + 20, navigation.Width - 10, 21),
            "rw-workspace-search", ref _search, "Filter editors");
        if (!string.Equals(previousSearch, _search, StringComparison.Ordinal))
            DispatchLocal(new SetAdminWorkspaceSearchCommand(_search));

        float listTop = navigation.Y + 45;
        var listArea = new Rectangle(navigation.X + 3, listTop, navigation.Width - 6, navigation.Height - 49);
        var visible = controller.VisibleEditors;
        Gui.BeginScroll(listArea, ref _navigationScroll, MathF.Max(listArea.Height, visible.Count * 23f + 4f));
        try
        {
            float buttonY = listArea.Y + 2;
            foreach (AdminEditorDescriptor editor in visible)
            {
                var button = new Rectangle(listArea.X + 2, buttonY, listArea.Width - 4, 20);
                bool selected = string.Equals(editor.Id, state.SelectedEditorId, StringComparison.OrdinalIgnoreCase);
                if (Gui.Button(button, Gui.FitText(editor.Title, button.Width - 8), selected))
                    DispatchLocal(new SelectAdminEditorCommand(editor.Id));
                buttonY += 23;
            }
        }
        finally
        {
            Gui.EndScroll(listArea);
        }

        float bodyX = navigation.X + navigation.Width + 7;
        float bodyY = navY;
        float bodyWidth = MathF.Max(100f, area.X + area.Width - bodyX - 7);
        float bodyHeight = navHeight;
        var body = new Rectangle(bodyX, bodyY, bodyWidth, bodyHeight);
        Rl.DrawRectangleRec(body, PanelSoft);
        Rl.DrawRectangleLinesEx(body, 1f, Border);

        if (RiftWorldAdminEditorCatalog.TryGet(controller.State.SelectedEditorId, out AdminEditorDescriptor selectedEditor))
        {
            _editorScroll = _editorScrollById.TryGetValue(selectedEditor.Id, out float savedScroll)
                ? savedScroll : 0f;
            Gui.BeginScroll(body, ref _editorScroll, EditorContentHeight(selectedEditor.Id, body.Height));
            try
            {
                var scrolledBody = new Rectangle(body.X, body.Y - _editorScroll, body.Width, body.Height);
                DrawEditor(scrolledBody, selectedEditor, player);
            }
            finally
            {
                Gui.EndScroll(body);
                _editorScrollById[selectedEditor.Id] = _editorScroll;
            }
        }
        else
        {
            DrawMessage(body, "No sub-editor selected.", Warning);
        }

        var statusRect = new Rectangle(body.X + 5, body.Y + body.Height - 34, body.Width - 10, 29);
        Rl.DrawRectangleRec(statusRect, Panel);
        Rl.DrawRectangleLinesEx(statusRect, 1f, Border);
        string status = string.IsNullOrWhiteSpace(_status) ? controller.State.StatusMessage : _status;
        Gui.TextSized(statusRect.X + 5, statusRect.Y + 7,
            Gui.FitText(status, statusRect.Width - 10), 8,
            status.Contains("rejected", StringComparison.OrdinalIgnoreCase) || status.Contains("failed", StringComparison.OrdinalIgnoreCase)
                ? Bad : controller.State.IsBusy ? Warning : Muted);
    }

    private static void EnsureConfigured()
    {
        if (_configured) return;
        RiftWorldDynamicAdminWorkspace.Configure(new RiftWorldAdminWorkspaceBusTransport());
        _configured = true;
    }

    private static float EditorContentHeight(string editorId, float viewportHeight)
        => editorId switch
        {
            "town-economy" => MathF.Max(viewportHeight, 650f),
            "gate" => MathF.Max(viewportHeight, 470f),
            "world-rules" => MathF.Max(viewportHeight, 390f),
            "world-plots" => MathF.Max(viewportHeight, 430f),
            "dungeons" => MathF.Max(viewportHeight, 390f),
            "async-idc" => MathF.Max(viewportHeight, 390f),
            "modules" => MathF.Max(viewportHeight, 390f),
            _ => viewportHeight
        };

    private static void DrawEditor(Rectangle body, AdminEditorDescriptor editor, NetClient? player)
    {
        float x = body.X + 8;
        float y = body.Y + 7;
        float width = body.Width - 16;
        Gui.TextSized(x, y, Gui.FitText(editor.Title.ToUpperInvariant(), width), 11, Gold, bold: true);
        y += 17;
        Gui.TextSized(x, y, Gui.FitText(editor.Description, width), 8, Muted);
        y += 24;

        float bottom = body.Y + EditorContentHeight(editor.Id, body.Height) - 42;
        switch (editor.Id)
        {
            case "overview": DrawOverview(x, ref y, width, player, bottom); break;
            case "players": DrawPlayers(x, ref y, width, bottom); break;
            case "world-rules": DrawWorldRules(x, ref y, width, bottom); break;
            case "abilities": DrawAbilities(x, ref y, width, bottom); break;
            case "world-plots": DrawPlots(x, ref y, width, bottom); break;
            case "gate": DrawGate(x, ref y, width, bottom); break;
            case "town-economy": DrawTownEconomy(x, ref y, width, bottom); break;
            case "dungeons": DrawDungeons(x, ref y, width, bottom); break;
            case "world3d": DrawWorld3D(x, ref y, width, bottom); break;
            case "async-idc": DrawAsyncIdc(x, ref y, width, bottom); break;
            case "multiplayer": DrawMultiplayer(x, ref y, width, player, bottom); break;
            case "worldstream": DrawWorldStream(x, ref y, width, player, bottom); break;
            case "diskshape": DrawDiskShape(x, ref y, width, bottom); break;
            case "activity": DrawActivity(x, ref y, width, bottom); break;
            case "modules": DrawModules(x, ref y, width, bottom); break;
            default: DrawMessage(body, "No local editor is registered for " + editor.Id + ".", Warning); break;
        }
    }

    private static void DrawOverview(float x, ref float y, float width, NetClient? player, float bottom)
    {
        TextLine(x, ref y, width, "ADMIN SESSION  " + RiftWorldAdminSession.StatusText,
            RiftWorldAdminSession.CanAdmin ? Good : Warning);
        TextLine(x, ref y, width, "PLAYER SESSION  " + (player?.Status ?? "NOT STARTED"),
            player?.Ready == true ? Good : Muted);
        TextLine(x, ref y, width, "SCENE  " + SceneManager.CurrentName, Text);
        TextLine(x, ref y, width, "PLAYERS  " + RiftWorldAdminSession.Players.Count + "   MONSTERS  " + RiftWorldAdminSession.Monsters.Count, Text);
        TextLine(x, ref y, width, "ABILITIES  " + RiftWorldAdminSession.Abilities.Count + "   RIFTS  " + RiftWorldAdminSession.Rifts.Count, Text);
        TextLine(x, ref y, width, "PLOTS  " + CountRows("WorldPlotParcel") + "   GATE RULES  " + CountRows("WorldPlotGateRule"), Text);
        TextLine(x, ref y, width, "AUCTIONS  " + CountRows("WorldPlotTownAuctionListing") + "   DUNGEONS  " + CountRows("WorldPlotDungeonConfig"), Text);
        y += 5;
        ActionButton(x, ref y, width, "REFRESH WORKSPACE", () => Run(new RefreshAdminEditorOperation("overview")), true, bottom);
        ActionButton(x, ref y, width, "PRINT ADMIN DASHBOARD", () =>
            _status = RiftWorldAdminSession.CanAdmin
                ? "Dashboard request is available from Legacy Studio's existing command queue."
                : "Administrator authorization is required.", RiftWorldAdminSession.CanAdmin, bottom);
    }

    private static void DrawPlayers(float x, ref float y, float width, float bottom)
    {
        TextLine(x, ref y, width, "SUBSCRIBED CHARACTER ROWS  " + RiftWorldAdminSession.Players.Count, Text);
        Field(x, ref y, width, "Player identity", "rw-player-identity", ref _playerIdentity, "identity string");
        ActionButton(x, ref y, width, "INSPECT PLAYER CACHE", () =>
            Run(new InspectPlayerOperation(string.IsNullOrWhiteSpace(_playerIdentity) ? NetClient.Current?.Identity ?? string.Empty : _playerIdentity)),
            !string.IsNullOrWhiteSpace(_playerIdentity) || !string.IsNullOrWhiteSpace(NetClient.Current?.Identity), bottom);
        TextLine(x, ref y, width, "Player data remains read from the existing subscribed SpacetimeDB cache.", Muted);
    }

    private static void DrawWorldRules(float x, ref float y, float width, float bottom)
    {
        FloatFieldRow(x, ref y, width, "Wave count", "rw-world-waves", ref _waves, 0f, 100f);
        FloatFieldRow(x, ref y, width, "Damage %", "rw-world-damage", ref _damagePercent, 0f, 2000f);
        CheckRow(x, ref y, width, "Bosses enabled", "rw-world-bosses", ref _bossesEnabled);
        CheckRow(x, ref y, width, "Respawn waves", "rw-world-respawn", ref _respawnEnabled);
        ActionButton(x, ref y, width, "APPLY WORLD RULES", () => Run(new UpdateWorldRulesOperation(
            (int)MathF.Round(_waves), _bossesEnabled ? 1 : 0, _respawnEnabled, _damagePercent)), RiftWorldAdminSession.CanAdmin, bottom);
    }

    private static void DrawAbilities(float x, ref float y, float width, float bottom)
    {
        TextLine(x, ref y, width, "ABILITY DEFINITIONS  " + RiftWorldAdminSession.Abilities.Count, Text);
        Field(x, ref y, width, "Ability code", "rw-ability-code", ref _abilityCode, "e.g. mend");
        CheckRow(x, ref y, width, "Ability enabled", "rw-ability-enabled", ref _abilityEnabled);
        ActionButton(x, ref y, width, "SAVE ABILITY STATE", () => Run(new SetAbilityEnabledOperation(_abilityCode, _abilityEnabled)), RiftWorldAdminSession.CanAdmin, bottom);
    }

    private static void DrawPlots(float x, ref float y, float width, float bottom)
    {
        TextLine(x, ref y, width, "SUBSCRIBED PLOT ROWS  " + CountRows("WorldPlotParcel"), Text);
        Field(x, ref y, width, "Plot ID", "rw-plot-id", ref _plotId, "plot-001");
        ActionButton(x, ref y, width, "INSPECT PLOT CACHE", () => Run(new InspectPlotOperation(_plotId)), !string.IsNullOrWhiteSpace(_plotId), bottom);
        y += 3;
        Field(x, ref y, width, "Member identity", "rw-plot-member", ref _memberIdentity, "player identity");
        Field(x, ref y, width, "Member role", "rw-plot-role", ref _memberRole, "visitor / builder / manager");
        CheckRow(x, ref y, width, "Grant membership", "rw-plot-grant", ref _memberGranted);
        ActionButton(x, ref y, width, "SAVE PLOT ACCESS", () => Run(new UpdatePlotAccessOperation(_plotId, _memberIdentity, _memberRole, _memberGranted)),
            RiftWorldAdminSession.CanAdmin || NetClient.Current?.Ready == true, bottom);
    }

    private static void DrawGate(float x, ref float y, float width, float bottom)
    {
        Field(x, ref y, width, "Plot ID", "rw-gate-plot", ref _gatePlotId, "plot-001");
        Field(x, ref y, width, "Rule ID", "rw-gate-rule", ref _ruleId, "gate-rule-001");
        Field(x, ref y, width, "Subject type", "rw-gate-subject", ref _subjectType, "item / level / role");
        Field(x, ref y, width, "Match value", "rw-gate-match", ref _matchValue, "matching value");
        Field(x, ref y, width, "Effect", "rw-gate-effect", ref _gateEffect, "allow or deny");
        Field(x, ref y, width, "Message", "rw-gate-message", ref _gateMessage, "Admission message");
        CheckRow(x, ref y, width, "Rule enabled", "rw-gate-enabled", ref _gateRuleEnabled);
        ActionButton(x, ref y, width, "SAVE GATE RULE", () => Run(new UpsertGateRuleOperation(
            _ruleId, _subjectType, _matchValue, _gateEffect, _gateRuleEnabled, _gatePlotId, _gateMessage)),
            RiftWorldAdminSession.CanAdmin || NetClient.Current?.Ready == true, bottom);
        TextLine(x, ref y, width, "The server validates plot ownership and gate permissions.", Muted);
    }

    private static void DrawTownEconomy(float x, ref float y, float width, float bottom)
    {
        TextLine(x, ref y, width, "AUCTIONS  " + CountRows("WorldPlotTownAuctionListing") + "   NPC BUYERS  " + CountRows("WorldPlotNpcBuyer"), Text);
        Field(x, ref y, width, "Plot ID", "rw-town-plot", ref _townPlotId, "plot-001");
        Field(x, ref y, width, "Listing ID", "rw-town-listing", ref _listingId, "auction listing ID");
        Field(x, ref y, width, "Bid amount", "rw-town-bid", ref _bidAmount, "whole gold amount");
        bool validBid = ulong.TryParse(_bidAmount, NumberStyles.None, CultureInfo.InvariantCulture, out ulong parsedBid) && parsedBid > 0;
        ActionButton(x, ref y, width, "PLACE PLAYER BID", () => Run(new PlaceTownAuctionBidOperation(_listingId, parsedBid)),
            NetClient.Current?.Ready == true && !string.IsNullOrWhiteSpace(_listingId) && validBid, bottom, requireConfirmation: true);
        Field(x, ref y, width, "Town XP award", "rw-town-xp", ref _townXpAmount, "whole XP amount");
        bool validXp = uint.TryParse(_townXpAmount, NumberStyles.None, CultureInfo.InvariantCulture, out uint parsedXp) && parsedXp > 0 && parsedXp <= 5000;
        ActionButton(x, ref y, width, "AWARD TOWN XP", () => Run(new AwardTownExperienceOperation(_townPlotId, parsedXp)),
            RiftWorldAdminSession.CanAdmin && validXp && !string.IsNullOrWhiteSpace(_townPlotId), bottom, requireConfirmation: true);
        Field(x, ref y, width, "Building damage", "rw-town-damage", ref _townDamageAmount, "whole damage amount");
        bool validDamage = uint.TryParse(_townDamageAmount, NumberStyles.None, CultureInfo.InvariantCulture, out uint parsedDamage) && parsedDamage > 0 && parsedDamage <= 1000000;
        Field(x, ref y, width, "Damage source", "rw-town-damage-source", ref _townDamageSource, "source");
        ActionButton(x, ref y, width, "DAMAGE TOWN BUILDING", () => Run(new DamageTownBuildingOperation(_townPlotId, parsedDamage, _townDamageSource)),
            RiftWorldAdminSession.CanAdmin && validDamage && !string.IsNullOrWhiteSpace(_townPlotId), bottom, requireConfirmation: true);
        ActionButton(x, ref y, width, "SEED NPC BUYERS", () => Run(new SeedTownNpcBuyersOperation()), RiftWorldAdminSession.CanAdmin, bottom, requireConfirmation: true);
        ActionButton(x, ref y, width, "RUN NPC AUCTION", () => Run(new RunTownNpcAuctionOperation(_listingId)), RiftWorldAdminSession.CanAdmin && !string.IsNullOrWhiteSpace(_listingId), bottom, requireConfirmation: true);
        ActionButton(x, ref y, width, "SETTLE AUCTION", () => Run(new SettleTownAuctionOperation(_listingId)), RiftWorldAdminSession.CanAdmin && !string.IsNullOrWhiteSpace(_listingId), bottom, requireConfirmation: true);
        ActionButton(x, ref y, width, "PROCESS AUCTION TICK", () => Run(new ProcessTownAuctionTickOperation()), RiftWorldAdminSession.CanAdmin, bottom, requireConfirmation: true);
    }

    private static void DrawDungeons(float x, ref float y, float width, float bottom)
    {
        Field(x, ref y, width, "Plot ID", "rw-dungeon-plot", ref _dungeonPlotId, "owned plot ID");
        Field(x, ref y, width, "Dungeon type", "rw-dungeon-type", ref _dungeonType, "standard / boss / raid");
        Field(x, ref y, width, "Difficulty", "rw-dungeon-difficulty", ref _difficulty, "normal / hard / nightmare");
        FloatFieldRow(x, ref y, width, "Max party", "rw-dungeon-party", ref _partySize, 1f, 64f);
        CheckRow(x, ref y, width, "Dungeon enabled", "rw-dungeon-enabled", ref _dungeonEnabled);
        ActionButton(x, ref y, width, "SAVE DUNGEON CONFIG", () => Run(new ConfigureWorldPlotDungeonOperation(
            _dungeonPlotId, _dungeonEnabled, _dungeonType, _difficulty, (uint)Math.Clamp((int)MathF.Round(_partySize), 1, 64))),
            RiftWorldAdminSession.CanAdmin || NetClient.Current?.Ready == true, bottom);
        TextLine(x, ref y, width, "Only the plot owner or a WorldPlot administrator can configure the dungeon.", Muted);
    }

    private static void DrawWorld3D(float x, ref float y, float width, float bottom)
    {
        TextLine(x, ref y, width, "SCENE UPLOAD SESSIONS  " + CountRows("RiftWorldWorld3DSceneUploadSession"), Text);
        TextLine(x, ref y, width, "Scene saves are a chunked begin / upload / commit operation.", Muted);
        TextLine(x, ref y, width, "The existing uploader remains in Legacy Studio; this workspace does not replace its scene serialization.", Muted);
        ActionButton(x, ref y, width, "OPEN LEGACY STUDIO", () => global::RiftWorldAdminHud.OpenLegacyStudio(), true, bottom);
    }

    private static void DrawAsyncIdc(float x, ref float y, float width, float bottom)
    {
        TextLine(x, ref y, width, "ASYNC OUTBOX ROWS  " + CountRows("RiftWorldAsyncEventOutbox"), Text);
        Field(x, ref y, width, "Event type", "rw-idc-type", ref _eventType, "plot.changed");
        Field(x, ref y, width, "Payload JSON", "rw-idc-payload", ref _eventPayload, "JSON payload");
        ActionButton(x, ref y, width, "PUBLISH ASYNC EVENT", () => Run(new PublishAsyncWorldEventOperation(_eventType, _eventPayload)), RiftWorldAdminSession.CanAdmin, bottom);
        TextLine(x, ref y, width, "Event replay is not exposed by the supplied backend schema; publish uses the existing root reducer.", Muted);
    }

    private static void DrawMultiplayer(float x, ref float y, float width, NetClient? player, float bottom)
    {
        TextLine(x, ref y, width, "REMOTE PLAYERS  " + (player?.WorldStreamRemotePlayers ?? 0), Text);
        TextLine(x, ref y, width, "PLAYER CONNECTION  " + (player?.Status ?? "NOT STARTED"), player?.Ready == true ? Good : Warning);
        ActionButton(x, ref y, width, "REFRESH ROSTER VIEW", () => Run(new RefreshMultiplayerRosterOperation()), true, bottom);
    }

    private static void DrawWorldStream(float x, ref float y, float width, NetClient? player, float bottom)
    {
        TextLine(x, ref y, width, "WORLDSTREAM  " + (player?.WorldStreamStatus ?? "WAITING"), player?.Ready == true ? Good : Warning);
        TextLine(x, ref y, width, "REMOTE PLAYERS  " + (player?.WorldStreamRemotePlayers ?? 0), Text);
        TextLine(x, ref y, width, "PLAYER ENTITY  " + (player?.WorldStreamPlayerEntityId ?? "NOT REGISTERED"), Muted);
        ActionButton(x, ref y, width, "INSPECT CURRENT REGION", () => Run(new InspectWorldStreamOperation(SceneManager.CurrentName)), player?.Ready == true, bottom);
    }

    private static void DrawDiskShape(float x, ref float y, float width, float bottom)
    {
        TextLine(x, ref y, width, "DISKSHAPE STORAGE", Gold);
        TextLine(x, ref y, width, "The existing DiskShapeJsonBridge is attached by RiftWorldConnectionHub.", Muted);
        TextLine(x, ref y, width, "No second SpacetimeDB connection is created by this editor.", Muted);
        ActionButton(x, ref y, width, "INSPECT DISKSHAPE STATUS", () => Run(new InspectDiskShapeOperation("current")), true, bottom);
    }

    private static void DrawActivity(float x, ref float y, float width, float bottom)
    {
        TextLine(x, ref y, width, "LAST WORKSPACE RESULT", Gold);
        TextLine(x, ref y, width, Gui.FitText(_status, width), Muted);
        TextLine(x, ref y, width, "Reducer commits and failures continue to use the existing admin callback log.", Muted);
        ActionButton(x, ref y, width, "REFRESH ACTIVITY VIEW", () => Run(new LoadAdminActivityOperation(100)), true, bottom);
    }

    private static void DrawModules(float x, ref float y, float width, float bottom)
    {
        Field(x, ref y, width, "Module ID", "rw-module-id", ref _moduleId, "existing module ID");
        CheckRow(x, ref y, width, "Module enabled", "rw-module-enabled", ref _moduleEnabled);
        ActionButton(x, ref y, width, "SAVE MODULE ENABLED STATE", () => Run(new SetAdminModuleEnabledOperation(_moduleId, _moduleEnabled)), RiftWorldAdminSession.CanAdmin, bottom);
        TextLine(x, ref y, width, "Built-in modules are managed by the existing server manifest reducers.", Muted);
    }

    private static void Field(float x, ref float y, float width, string label, string id, ref string value, string hint)
    {
        float labelWidth = MathF.Min(86f, width * 0.36f);
        Gui.TextSized(x, y + 5, Gui.FitText(label, labelWidth - 3), 8, Muted);
        Gui.TextField(new Rectangle(x + labelWidth, y, MathF.Max(70f, width - labelWidth), 24), id, ref value, hint);
        y += 28;
    }

    private static void FloatFieldRow(float x, ref float y, float width, string label, string id, ref float value, float min, float max)
    {
        float labelWidth = MathF.Min(86f, width * 0.36f);
        Gui.TextSized(x, y + 5, Gui.FitText(label, labelWidth - 3), 8, Muted);
        Gui.FloatField(new Rectangle(x + labelWidth, y, MathF.Max(70f, width - labelWidth), 24), id, ref value, 1f, integer: true);
        value = Math.Clamp(value, min, max);
        y += 28;
    }

    private static void CheckRow(float x, ref float y, float width, string label, string id, ref bool value)
    {
        Gui.Checkbox(new Rectangle(x, y, width, 23), id, label, ref value);
        y += 25;
    }

    private static string _armedConfirmation = string.Empty;

    private static void ActionButton(
        float x, ref float y, float width, string label, Action action, bool enabled, float bottom,
        bool requireConfirmation = false)
    {
        if (y + 26 > bottom) return;
        string buttonLabel = requireConfirmation && _armedConfirmation == label
            ? "CONFIRM  " + label
            : requireConfirmation ? label + "  (confirm)" : label;

        if (Gui.Button(new Rectangle(x, y, width, 23), buttonLabel, enabled: enabled))
        {
            if (requireConfirmation && _armedConfirmation != label)
            {
                _armedConfirmation = label;
                _status = "Click again to confirm: " + label + ".";
            }
            else
            {
                _armedConfirmation = string.Empty;
                action();
            }
        }
        y += 27;
    }

    private static void TextLine(float x, ref float y, float width, string value, Color color)
    {
        Gui.TextSized(x, y, Gui.FitText(value, width), 8, color);
        y += 16;
    }

    private static void DrawMessage(Rectangle area, string message, Color color)
    {
        Gui.TextSized(area.X + 8, area.Y + 8, Gui.FitText(message, area.Width - 16), 9, color);
    }

    private static int CountRows(string accessor)
    {
        try
        {
            object? db = RiftWorldAdminSession.Connection?.Db;
            object? table = db?.GetType().GetProperty(accessor)?.GetValue(db);
            if (table is null) return 0;
            var iter = table.GetType().GetMethods().FirstOrDefault(m => m.Name == "Iter" && m.GetParameters().Length == 0);
            if (iter?.Invoke(table, null) is not IEnumerable rows) return 0;
            int count = 0;
            foreach (object? _ in rows) count++;
            return count;
        }
        catch
        {
            return 0;
        }
    }

    private static void DispatchLocal(RiftWorldAdminWorkspaceCommand command)
    {
        try
        {
            var result = RiftWorldDynamicAdminWorkspace.Controller.DispatchAsync(command).AsTask().GetAwaiter().GetResult();
            _status = ResultMessage(result);
        }
        catch (Exception ex)
        {
            _status = "Workspace navigation failed: " + ex.GetBaseException().Message;
        }
    }

    private static void Run(RiftWorldAdminOperation operation)
    {
        try
        {
            var result = RiftWorldDynamicAdminWorkspace.Controller.DispatchAsync(
                new ExecuteAdminOperationCommand(operation)).AsTask().GetAwaiter().GetResult();
            _status = ResultMessage(result);
        }
        catch (Exception ex)
        {
            _status = "Operation failed: " + ex.GetBaseException().Message;
        }
    }

    private static string ResultMessage(RiftWorldAdminOperationResult result) => result switch
    {
        AdminOperationAccepted x => x.Message,
        AdminOperationRejected x => "Rejected: " + x.Message,
        AdminOperationOffline x => "Offline: " + x.Message,
        AdminOperationConflict x => "Conflict: " + x.Message,
        AdminOperationValidationError x => "Validation: " + x.Message
    };
}
