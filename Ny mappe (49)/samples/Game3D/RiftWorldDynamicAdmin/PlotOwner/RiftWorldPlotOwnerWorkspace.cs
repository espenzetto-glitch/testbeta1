#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Linq;
using Raylib_cs;
using RiftWorld.Net;
using SharpEngine.Graphics3D;
using SpacetimeDB.Types;
using Rl = Raylib_cs.Raylib;

namespace Game3D;

/// <summary>
/// Creates one local owner-editor instance for every plot owned by the current
/// SpacetimeDB identity. All reads use NetClient's existing subscribed cache;
/// all writes use RiftWorldCommandBus and server-side owner checks.
/// </summary>
public static class RiftWorldPlotOwnerWorkspace
{
    // RIFTWORLD_LIVE_PLOT_VISITORS_PAGE_V1
    private enum Page { Overview, Plot, Gate, Access, Dungeon, Town, Physical, Visitors, Automation, Security, NavmeshAi , Npcs } // RIFTWORLD_PLOT_AI_NPC_PAGE_V1 // RIFTWORLD_PLOT_AI_WORKSPACE_PAGE_V1 // RIFTWORLD_PLOT_AI_WORKSPACE_PAGE_V1

    private sealed class PlotEditorInstance
    {
        public string PlotId = string.Empty;
        public Page CurrentPage;
        public bool MonitorEnabled;
        public bool PolicyEnabled;
        public string AccessMode = "public";
        public uint MinimumLevel = 1;
        public bool AllowBuild;
        public bool AllowStations;
        public bool AllowStorage;
        public long PolicyUpdated;
        public bool HasPolicy;
        public string InviteIdentity = string.Empty;
        public string InviteRole = "visitor";
        public bool InviteInputFocused;
        // RIFTWORLD_LIVE_PLOT_VISITORS_PAGE_STATE_V1
        public int VisitorPage;
        public bool DungeonEnabled;
        public string DungeonType = "dungeon";
        public string DungeonDifficulty = "normal";
        public uint MaxPartySize = 4;
        public long DungeonUpdatedTicks;
        public bool HasDungeonConfig;
        public string LastGateAdmissionRequestId = string.Empty;
        public string LastDungeonRequestId = string.Empty;
        public string Status = "Owner workspace ready.";
        public DateTime StatusAtUtc = DateTime.UtcNow;
    }

    private static readonly Dictionary<string, PlotEditorInstance> Instances = new(StringComparer.Ordinal);
    private static readonly string[] Pages = { "OVERVIEW", "PLOT", "GATE", "ACCESS", "DUNGEON", "TOWN", "PHYSICAL DEBUG", "LIVE VISITORS", "AUTOMATION", "SECURITY & HISTORY", "NAVMESH AI / SERVER CURSOR" , "NPC MANAGEMENT" }; // RIFTWORLD_PLOT_PRESENCE_AUTOMATION_UI_V1 // RIFTWORLD_PLOT_AI_NPC_PAGE_V1
    private static readonly string[] AccessModes = { "public", "members", "invite-only", "private" };
    private static readonly string[] Roles = { "visitor", "builder", "manager" };
    private static readonly string[] DungeonTypes = { "dungeon", "raid", "arena", "challenge" };
    private static readonly string[] Difficulties = { "easy", "normal", "hard", "nightmare" };

    private static string _selectedPlotId = string.Empty;
    private static bool _open;

    // RIFTWORLD_PLOT_OWNER_UI_SCALING_V2
    // Ctrl + mouse wheel scales the F6 workspace. Scale is saved per client profile.
    private static float _uiScale = 1f;
    private static bool _uiScaleLoaded;
    private static bool _uiTransformActive;
    private static float _activeUiZoom = 1f;
    private static Vector2 _activeUiOffset;
    private static Vector2 _activeUiTarget;

    public static bool IsOpen => _open;
    public static string SelectedPlotId => _selectedPlotId;

    /// <summary>Called from the existing Program.DrawHud callback after GameUi.Frame.</summary>
    public static void Draw(NetClient net, World world)
    {
        if (net is null || !net.Ready || net.Conn is null)
        {
            if (_open)
                DrawStatus("Waiting for the shared RiftWorld connection...");
            return;
        }

        var ownedPlots = net.Conn.Db.WorldPlotParcel.Iter()
            .Where(plot => plot.Owned && SameIdentity(plot.Owner.ToString(), net.Identity))
            .OrderBy(plot => plot.PlotId, StringComparer.Ordinal)
            .ToList();

        ReconcileInstances(net.Conn, ownedPlots);
        if (ownedPlots.Count == 0)
        {
            _open = false;
            _selectedPlotId = string.Empty;
            WorldPlotGatePhysicalDebugger.SelectPlot(string.Empty);
            return;
        }

        if (string.IsNullOrWhiteSpace(_selectedPlotId) || ownedPlots.All(p => p.PlotId != _selectedPlotId))
            _selectedPlotId = ownedPlots[0].PlotId;

        // F6 opens the per-plot owner workspace. F7 enables the physical gate debugger.
        if (Rl.IsKeyPressed(KeyboardKey.F6)) _open = !_open;
        if (Rl.IsKeyPressed(KeyboardKey.F7)) TogglePhysicalDebug();

        var selected = ownedPlots.First(p => p.PlotId == _selectedPlotId);
        PlotEditorInstance instance = Instances[selected.PlotId];
        WorldPlotGatePhysicalDebugger.SelectPlot(selected.PlotId);

        LoadUiScaleOnce();
        bool uiControlDown = Rl.IsKeyDown(KeyboardKey.LeftControl) || Rl.IsKeyDown(KeyboardKey.RightControl);
        bool uiShiftDown = Rl.IsKeyDown(KeyboardKey.LeftShift) || Rl.IsKeyDown(KeyboardKey.RightShift);
        if (_open && uiControlDown && !uiShiftDown)
        {
            float wheel = Rl.GetMouseWheelMove();
            if (MathF.Abs(wheel) > 0.001f)
            {
                _uiScale = Math.Clamp(_uiScale + wheel * 0.05f, 0.65f, GetMaxUiScale());
                SaveUiScale();
            }
        }

        // Keep the action bar in ordinary screen space; scale only the F6 window.
        DrawActionBar(ownedPlots, instance);
        if (_open)
        {
            Vector2 uiCenter = new(Rl.GetScreenWidth() * 0.5f, Rl.GetScreenHeight() * 0.5f);
            _activeUiOffset = uiCenter;
            _activeUiTarget = uiCenter;
            _activeUiZoom = _uiScale;
            Camera2D uiCamera = new()
            {
                Offset = _activeUiOffset,
                Target = _activeUiTarget,
                Rotation = 0f,
                Zoom = _activeUiZoom
            };
            Rl.BeginMode2D(uiCamera);
            _uiTransformActive = true;
            try
            {
                DrawWorkspace(net.Conn, world, selected, instance);
            }
            finally
            {
                _uiTransformActive = false;
                Rl.EndMode2D();
            }
        }
    }

    private static void ReconcileInstances(DbConnection connection, IReadOnlyList<WorldPlotParcel> ownedPlots)
    {
        var ownedIds = new HashSet<string>(ownedPlots.Select(p => p.PlotId), StringComparer.Ordinal);
        foreach (string stale in Instances.Keys.Where(id => !ownedIds.Contains(id)).ToList())
            Instances.Remove(stale);

        foreach (WorldPlotParcel plot in ownedPlots)
        {
            if (!Instances.TryGetValue(plot.PlotId, out PlotEditorInstance? instance))
            {
                instance = new PlotEditorInstance { PlotId = plot.PlotId };
                Instances.Add(plot.PlotId, instance);
            }

            var policy = connection.Db.WorldPlotGatePolicy.Iter().FirstOrDefault(row => row.PlotId == plot.PlotId);
            // RIFTWORLD_PLOT_OWNER_NULL_ROW_GUARDS_V1: no policy row is a normal state for a new plot.
            if (policy is not null && !string.IsNullOrWhiteSpace(policy.PlotId) && (!instance.HasPolicy || policy.UpdatedUnixMicroseconds != instance.PolicyUpdated))
            {
                instance.HasPolicy = true;
                instance.PolicyUpdated = policy.UpdatedUnixMicroseconds;
                instance.PolicyEnabled = policy.Enabled;
                instance.AccessMode = NormalizeAccessMode(policy.AccessMode);
                instance.MinimumLevel = Math.Max(1u, policy.MinimumPlayerLevel);
                instance.AllowBuild = policy.AllowVisitorsToBuild;
                instance.AllowStations = policy.AllowVisitorsToUseStations;
                instance.AllowStorage = policy.AllowVisitorsToOpenStorage;
            }

            var monitor = connection.Db.WorldPlotGateMonitor.Iter().FirstOrDefault(row => row.PlotId == plot.PlotId);
            instance.MonitorEnabled = monitor is not null && !string.IsNullOrWhiteSpace(monitor.PlotId) && monitor.Enabled;

            var dungeon = connection.Db.WorldPlotDungeonConfig.Iter().FirstOrDefault(row => row.PlotId == plot.PlotId);
            if (dungeon is not null && !string.IsNullOrWhiteSpace(dungeon.PlotId))
            {
                long dungeonUpdatedTicks = dungeon.UpdatedAt is { } updatedAt
                    ? Convert.ToInt64(updatedAt.MicrosecondsSinceUnixEpoch, CultureInfo.InvariantCulture)
                    : 0L;
                if (!instance.HasDungeonConfig || dungeonUpdatedTicks != instance.DungeonUpdatedTicks)
                {
                    instance.HasDungeonConfig = true;
                    instance.DungeonUpdatedTicks = dungeonUpdatedTicks;
                    instance.DungeonEnabled = dungeon.Enabled;
                    instance.DungeonType = string.IsNullOrWhiteSpace(dungeon.DungeonType) ? "dungeon" : dungeon.DungeonType;
                    instance.DungeonDifficulty = string.IsNullOrWhiteSpace(dungeon.Difficulty) ? "normal" : dungeon.Difficulty;
                    instance.MaxPartySize = Math.Clamp(dungeon.MaxPartySize, 1u, 64u);
                }
            }

            if (!string.IsNullOrWhiteSpace(instance.LastGateAdmissionRequestId))
            {
                var admission = connection.Db.WorldPlotGateAdmissionResult.Iter()
                    .FirstOrDefault(row => row.RequestId == instance.LastGateAdmissionRequestId);
                if (admission is not null && !string.IsNullOrWhiteSpace(admission.RequestId))
                {
                    SetStatus(instance, "Gate admission " + (admission.Approved ? "APPROVED" : "DENIED") + ": " + admission.Message);
                    instance.LastGateAdmissionRequestId = string.Empty;
                }
            }

            if (!string.IsNullOrWhiteSpace(instance.LastDungeonRequestId))
            {
                var request = connection.Db.WorldPlotDungeonInstanceRequest.Iter()
                    .FirstOrDefault(row => row.RequestId == instance.LastDungeonRequestId);
                if (request is not null && !string.IsNullOrWhiteSpace(request.RequestId) && !string.Equals(request.Status, "queued", StringComparison.OrdinalIgnoreCase))
                {
                    SetStatus(instance, "Dungeon request " + request.Status.ToUpperInvariant() + ": " + request.Error);
                    instance.LastDungeonRequestId = string.Empty;
                }
            }
        }
    }

    private static void DrawActionBar(IReadOnlyList<WorldPlotParcel> plots, PlotEditorInstance instance)
    {
        int sw = Rl.GetScreenWidth();
        int sh = Rl.GetScreenHeight();
        float width = MathF.Min(sw - 24, 790);
        float x = (sw - width) * 0.5f;
        float y = sh - 58;
        Rl.DrawRectangleRounded(new Rectangle(x, y, width, 46), 0.14f, 8, new Color(10, 15, 27, 238));
        Rl.DrawRectangleLinesEx(new Rectangle(x, y, width, 46), 1.5f, new Color(202, 169, 96, 255));

        float bx = x + 9;
        if (ActionButton(new Rectangle(bx, y + 7, 116, 32), "PLOT OWNER  F6", true, _open)) _open = !_open;
        bx += 122;
        if (ActionButton(new Rectangle(bx, y + 7, 104, 32), "PLOT  " + Short(instance.PlotId), true, false))
        {
            int index = plots.ToList().FindIndex(p => p.PlotId == instance.PlotId);
            _selectedPlotId = plots[(index + 1) % plots.Count].PlotId;
        }
        bx += 110;
        if (ActionButton(new Rectangle(bx, y + 7, 75, 32), "GATE", true, instance.CurrentPage == Page.Gate)) OpenPage(Page.Gate);
        bx += 81;
        if (ActionButton(new Rectangle(bx, y + 7, 82, 32), "ACCESS", true, instance.CurrentPage == Page.Access)) OpenPage(Page.Access);
        bx += 88;
        if (ActionButton(new Rectangle(bx, y + 7, 91, 32), "DUNGEON", true, instance.CurrentPage == Page.Dungeon)) OpenPage(Page.Dungeon);
        bx += 97;
        if (ActionButton(new Rectangle(bx, y + 7, 77, 32), "TOWN", true, instance.CurrentPage == Page.Town)) OpenPage(Page.Town);
        bx += 83;
        if (ActionButton(new Rectangle(bx, y + 7, 104, 32), "3D GATE  F7", true, WorldPlotGatePhysicalDebugger.Enabled)) TogglePhysicalDebug();
    }

    // RIFTWORLD_PLOT_OWNER_UI_SCALING_V2
    private static string UiScalePath => System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "RiftWorld", "plot-owner-ui-" + NetClient.Profile + ".txt");

    private static float GetMaxUiScale()
    {
        float screenWidth = MathF.Max(1f, Rl.GetScreenWidth());
        float screenHeight = MathF.Max(1f, Rl.GetScreenHeight());
        float baseWidth = MathF.Max(1f, MathF.Min(screenWidth - 36f, 900f));
        float baseHeight = MathF.Max(1f, MathF.Min(screenHeight - 100f, 610f));
        float fitX = (screenWidth - 48f) / baseWidth;
        float fitY = (screenHeight - 48f) / baseHeight;
        return Math.Clamp(MathF.Min(1.40f, MathF.Min(fitX, fitY)), 0.65f, 1.40f);
    }

    private static void LoadUiScaleOnce()
    {
        if (_uiScaleLoaded) return;
        _uiScaleLoaded = true;
        try
        {
            if (System.IO.File.Exists(UiScalePath) &&
                float.TryParse(System.IO.File.ReadAllText(UiScalePath), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out float saved) && float.IsFinite(saved))
                _uiScale = Math.Clamp(saved, 0.65f, GetMaxUiScale());
        }
        catch { _uiScale = 1f; }
    }

    private static void SaveUiScale()
    {
        try
        {
            string? directory = System.IO.Path.GetDirectoryName(UiScalePath);
            if (!string.IsNullOrWhiteSpace(directory)) System.IO.Directory.CreateDirectory(directory);
            System.IO.File.WriteAllText(UiScalePath, _uiScale.ToString("0.###", CultureInfo.InvariantCulture));
        }
        catch { }
    }

    private static Vector2 GetUiMousePosition()
    {
        Vector2 screenMouse = Rl.GetMousePosition();
        if (!_uiTransformActive || _activeUiZoom <= 0.001f) return screenMouse;
        return new Vector2(
            (screenMouse.X - _activeUiOffset.X) / _activeUiZoom + _activeUiTarget.X,
            (screenMouse.Y - _activeUiOffset.Y) / _activeUiZoom + _activeUiTarget.Y);
    }
    private static void DrawWorkspace(DbConnection connection, World world, WorldPlotParcel plot, PlotEditorInstance instance)
    {
        int sw = Rl.GetScreenWidth();
        int sh = Rl.GetScreenHeight();
        float width = MathF.Min(sw - 36, 900);
        float height = MathF.Min(sh - 100, 610);
        float x = (sw - width) * 0.5f;
        float y = MathF.Max(24, (sh - height) * 0.5f - 14);

        Rl.DrawRectangleRounded(new Rectangle(x, y, width, height), 0.025f, 12, new Color(9, 14, 26, 246));
        Rl.DrawRectangleLinesEx(new Rectangle(x, y, width, height), 2, new Color(205, 174, 105, 255));
        Rl.DrawRectangle((int)(x + 2), (int)(y + 2), (int)(width - 4), 48, new Color(28, 37, 58, 255));
        Rl.DrawText("PLOT OWNER INSTANCE  /  " + plot.PlotId, (int)x + 18, (int)y + 14, 20, new Color(232, 211, 164, 255));
        Rl.DrawText("SERVER-OWNED  ·  PER-PLOT WORKSPACE  ·  F6 CLOSE", (int)(x + width - 365), (int)y + 19, 11, new Color(153, 165, 184, 255));

        float navX = x + 14;
        float navY = y + 62;
        float navW = 174;
        Rl.DrawRectangleRounded(new Rectangle(navX, navY, navW, height - 78), 0.04f, 8, new Color(17, 24, 39, 255));
        for (int i = 0; i < Pages.Length; i++)
        {
            Page page = (Page)i;
            if (ActionButton(new Rectangle(navX + 8, navY + 10 + i * 42, navW - 16, 34), Pages[i], true, instance.CurrentPage == page))
                instance.CurrentPage = page;
        }

        float contentX = navX + navW + 18;
        float contentY = navY + 8;
        float contentW = width - (contentX - x) - 18;
        DrawPage(connection, world, plot, instance, contentX, contentY, contentW, height - 112);

        float footerY = y + height - 35;
        Rl.DrawText(Clip(instance.Status, 110), (int)x + 18, (int)footerY, 11, new Color(171, 188, 203, 255));
        if (ActionButton(new Rectangle(x + width - 104, footerY - 7, 86, 26), "CLOSE", true, false)) _open = false;
    }

    private static void DrawPage(DbConnection connection, World world, WorldPlotParcel plot, PlotEditorInstance instance,
        float x, float y, float width, float height)
    {
        switch (instance.CurrentPage)
        {
            case Page.Overview: DrawOverview(connection, world, plot, instance, x, y, width); break;
            case Page.Plot: DrawPlot(plot, instance, x, y, width); break;
            case Page.Gate: DrawGate(plot, instance, x, y, width); break;
            case Page.Access: DrawAccess(connection, plot, instance, x, y, width); break;
            case Page.Dungeon: DrawDungeon(plot, instance, x, y, width); break;
            case Page.Town: DrawTown(connection, plot, instance, x, y, width); break;
            case Page.Physical: DrawPhysical(plot, instance, x, y, width); break;
            // RIFTWORLD_LIVE_PLOT_VISITORS_PAGE_DISPATCH_V1
            case Page.Visitors: DrawLiveVisitors(connection, plot, instance, x, y, width); break;
            case Page.Automation: DrawAutomation(connection, plot, instance, x, y, width); break;
            case Page.Security: DrawSecurity(connection, plot, instance, x, y, width); break;
            case Page.NavmeshAi: RiftWorldPlotAiStudio.Draw(connection, plot, x, y, width, height, GetUiMousePosition()); break;
            case Page.Npcs: RiftWorldPlotAiNpcStudio.Draw(connection, plot, x, y, width, height, GetUiMousePosition()); break; // RIFTWORLD_PLOT_AI_NPC_PAGE_V1
        }
    }

    private static void DrawOverview(DbConnection connection, World world, WorldPlotParcel plot, PlotEditorInstance instance, float x, float y, float width)
    {
        Heading(x, y, "YOUR PLOT INSTANCE"); y += 34;
        Text(x, y, "PLOT  " + plot.PlotId); y += 24;
        Text(x, y, "SCENE  " + plot.SceneId); y += 24;
        Text(x, y, "OWNER  " + Short(plot.Owner.ToString()) + "  ·  REVISION  " + plot.Revision); y += 24;
        Text(x, y, "BOUNDS  X[" + F(plot.MinX) + ", " + F(plot.MaxX) + "]  Z[" + F(plot.MinZ) + ", " + F(plot.MaxZ) + "]"); y += 30;

        int objects = connection.Db.WorldPlotObject.Iter().Count(o => o.PlotId == plot.PlotId);
        int members = connection.Db.WorldPlotGateMember.Iter().Count(m => m.PlotId == plot.PlotId);
        int invitations = connection.Db.WorldPlotGateInvitation.Iter().Count(i => i.PlotId == plot.PlotId && !i.Revoked);
        int rules = connection.Db.WorldPlotGateRule.Iter().Count(r => r.PlotId == plot.PlotId && r.Enabled);
        var town = connection.Db.WorldPlotTown.Iter().FirstOrDefault(t => t.PlotId == plot.PlotId);
        var dungeon = connection.Db.WorldPlotDungeonConfig.Iter().FirstOrDefault(d => d.PlotId == plot.PlotId);

        Tile(x, y, 145, "OBJECTS", objects.ToString(CultureInfo.InvariantCulture));
        Tile(x + 153, y, 145, "GATE MEMBERS", members.ToString(CultureInfo.InvariantCulture));
        Tile(x + 306, y, 145, "INVITATIONS", invitations.ToString(CultureInfo.InvariantCulture));
        Tile(x + 459, y, 145, "ACTIVE RULES", rules.ToString(CultureInfo.InvariantCulture));
        y += 82;
        Tile(x, y, 145, "TOWN LEVEL", town is null || string.IsNullOrWhiteSpace(town.PlotId) ? "Not created" : town.Level.ToString(CultureInfo.InvariantCulture));
        Tile(x + 153, y, 145, "DUNGEON", dungeon is null || string.IsNullOrWhiteSpace(dungeon.PlotId) ? "Not configured" : (dungeon.Enabled ? "ENABLED" : "DISABLED"));
        Tile(x + 306, y, 145, "FOR SALE", plot.IsForSale ? "YES" : "NO");
        Tile(x + 459, y, 145, "LOCK STATE", plot.IsLocked ? "LOCKED" : "OPEN");
        y += 88;
        TextDim(x, y, "This editor instance exists because the current identity owns this parcel."); y += 23;
        TextDim(x, y, "Every change is revalidated by the existing Maincloud reducers. Client visibility is not authorization.");
        if (ActionButton(new Rectangle(x, y + 42, 175, 34), "OPEN PLOT SCENE", true, false))
        {
            try { SceneManager.Open(world, plot.SceneId); SetStatus(instance, "Opened scene " + plot.SceneId + "."); }
            catch (Exception ex) { SetStatus(instance, "Scene open failed: " + ex.Message); }
        }
        if (ActionButton(new Rectangle(x + 185, y + 42, 175, 34), "PHYSICAL GATE DEBUG", true, WorldPlotGatePhysicalDebugger.Enabled))
        {
            WorldPlotGatePhysicalDebugger.Toggle(plot.PlotId);
            instance.CurrentPage = Page.Physical;
        }
    }

    private static void DrawPlot(WorldPlotParcel plot, PlotEditorInstance instance, float x, float y, float width)
    {
        Heading(x, y, "PLOT CONTROL"); y += 34;
        Text(x, y, "Plot ID: " + plot.PlotId); y += 24;
        Text(x, y, "Native scene: " + plot.SceneId); y += 24;
        Text(x, y, "Parcel revision: " + plot.Revision); y += 24;
        Text(x, y, "Current price: " + plot.Price.ToString("N0", CultureInfo.InvariantCulture) + " gold"); y += 24;
        Text(x, y, "Maximum persisted objects: " + plot.MaxObjects); y += 34;
        TextDim(x, y, "Ownership, sale price and lock state are server-controlled. This panel does not bypass the existing purchase or admin reducers."); y += 44;
        Text(x, y, "Sale state: " + (plot.IsForSale ? "FOR SALE" : "NOT FOR SALE") + "     Lock state: " + (plot.IsLocked ? "LOCKED" : "UNLOCKED"));
    }

    private static void DrawGate(WorldPlotParcel plot, PlotEditorInstance instance, float x, float y, float width)
    {
        Heading(x, y, "GATE POLICY AND MONITOR"); y += 36;
        Text(x, y, "Gate monitor: " + (instance.MonitorEnabled ? "ENABLED" : "DISABLED") + "   Policy: " + (instance.PolicyEnabled ? "ENABLED" : "DISABLED")); y += 28;
        if (ActionButton(new Rectangle(x, y, 206, 34), instance.MonitorEnabled ? "DISABLE GATE MONITOR" : "ENABLE GATE MONITOR", true, instance.MonitorEnabled))
        {
            var result = RiftWorldCommandBus.Dispatch(new WorldPlotGateConfigureCommand(plot.PlotId, !instance.MonitorEnabled));
            SetStatus(instance, result.Message);
        }
        if (ActionButton(new Rectangle(x + 218, y, 206, 34), "ENSURE GATE MONITOR", true, false))
        {
            var result = RiftWorldCommandBus.Dispatch(new WorldPlotGateEnsureCommand(plot.PlotId));
            SetStatus(instance, result.Message);
        }
        y += 48;
        if (ActionButton(new Rectangle(x, y, 206, 34), "POLICY: " + instance.AccessMode.ToUpperInvariant(), true, false))
        {
            int index = Array.IndexOf(AccessModes, instance.AccessMode);
            instance.AccessMode = AccessModes[(index + 1 + AccessModes.Length) % AccessModes.Length];
        }
        if (ActionButton(new Rectangle(x + 218, y, 94, 34), "LEVEL -", instance.MinimumLevel > 1, false)) instance.MinimumLevel--;
        if (ActionButton(new Rectangle(x + 320, y, 94, 34), "LEVEL +", instance.MinimumLevel < 1000, false)) instance.MinimumLevel++;
        Text(x + 425, y + 9, "Minimum level: " + instance.MinimumLevel); y += 49;

        if (ActionButton(new Rectangle(x, y, 206, 32), "POLICY " + (instance.PolicyEnabled ? "ON" : "OFF"), true, instance.PolicyEnabled)) instance.PolicyEnabled = !instance.PolicyEnabled;
        if (ActionButton(new Rectangle(x + 218, y, 206, 32), "VISITOR BUILD " + OnOff(instance.AllowBuild), true, instance.AllowBuild)) instance.AllowBuild = !instance.AllowBuild;
        y += 43;
        if (ActionButton(new Rectangle(x, y, 206, 32), "VISITOR STATIONS " + OnOff(instance.AllowStations), true, instance.AllowStations)) instance.AllowStations = !instance.AllowStations;
        if (ActionButton(new Rectangle(x + 218, y, 206, 32), "VISITOR STORAGE " + OnOff(instance.AllowStorage), true, instance.AllowStorage)) instance.AllowStorage = !instance.AllowStorage;
        y += 49;
        if (ActionButton(new Rectangle(x, y, 260, 38), "SAVE GATE POLICY TO MAIN CLOUD", true, false))
        {
            var result = RiftWorldCommandBus.Dispatch(new WorldPlotGateSavePolicyCommand(
                plot.PlotId, instance.PolicyEnabled, instance.AccessMode, instance.MinimumLevel,
                instance.AllowBuild, instance.AllowStations, instance.AllowStorage));
            SetStatus(instance, result.Message);
        }
        if (ActionButton(new Rectangle(x + 272, y, 190, 38), "TEST SERVER ADMISSION", true, false))
        {
            instance.LastGateAdmissionRequestId = Guid.NewGuid().ToString("N");
            var result = RiftWorldCommandBus.Dispatch(new WorldPlotGatePolicyAdmissionCommand(plot.PlotId, instance.LastGateAdmissionRequestId));
            SetStatus(instance, result.Message + " Waiting for the subscribed admission decision.");
            if (!result.Accepted) instance.LastGateAdmissionRequestId = string.Empty;
        }
        y += 52;
        TextDim(x, y, "The server checks ownership, Gate policy, invitations, members, rules and inventory. A queued request is not an approval.");
    }

    // RIFTWORLD_PLOT_PRESENCE_AUTOMATION_UI_V1
    private static bool IsFreshPlotOccupant(long updatedAtUnixMicroseconds, long nowUnixMicroseconds)
    {
        long age = nowUnixMicroseconds - updatedAtUnixMicroseconds;
        return updatedAtUnixMicroseconds > 0 && age <= 45_000_000L && age >= -5_000_000L;
    }

    private static void DrawLiveVisitors(DbConnection connection, WorldPlotParcel plot, PlotEditorInstance instance,
        float x, float y, float width)
    {
        Heading(x, y, "PLOT PRESENCE  /  OWNER + VISITORS"); y += 34;
        long nowMicroseconds = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 1_000L;

        // The root occupant table is server-calculated from scene AND plot bounds.
        // Unlike the old scene-only WorldPlayer query, this does not list people
        // elsewhere in the same scene. The owner is intentionally retained.
        var occupants = connection.Db.WorldPlotGateOccupant.Iter()
            .Where(row => row.PlotId == plot.PlotId)
            .Where(row => IsFreshPlotOccupant(row.LastSeenUnixMicroseconds, nowMicroseconds))
            .OrderBy(row => row.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(row => row.PlayerIdentity, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var ownerPresence = occupants.FirstOrDefault(row => SameIdentity(row.PlayerIdentity, plot.Owner.ToString()));
        string ownerName = ownerPresence is null || string.IsNullOrWhiteSpace(ownerPresence.DisplayName)
            ? Short(plot.Owner.ToString())
            : ownerPresence.DisplayName;
        var visitors = occupants
            .Where(row => !SameIdentity(row.PlayerIdentity, plot.Owner.ToString()))
            .ToList();

        var members = connection.Db.WorldPlotGateMember.Iter()
            .Where(row => row.PlotId == plot.PlotId).ToList();
        var invitations = connection.Db.WorldPlotGateInvitation.Iter()
            .Where(row => row.PlotId == plot.PlotId && !row.Revoked && row.ExpiresUnixMicroseconds > nowMicroseconds)
            .ToList();
        var blocks = connection.Db.WorldPlotGateBlock.Iter()
            .Where(row => row.PlotId == plot.PlotId).ToList();

        Text(x, y, "PLOT  " + plot.PlotId + "    SCENE  " + plot.SceneId); y += 24;
        // RIFTWORLD_PLOT_OWNER_VISIBLE_OWNER_ROW_V1
        Rectangle ownerRow = new(x, y, width, 34);
        Rl.DrawRectangleRounded(ownerRow, 0.08f, 5, new Color(27, 40, 59, 255));
        Rl.DrawRectangleLinesEx(ownerRow, 1, GoldDim);
        Text(x + 10, y + 3, "YOU / OWNER  " + Clip(ownerName, 34));
        TextDim(x + width - 150, y + 10, ownerPresence is null ? "OUTSIDE PLOT" : "INSIDE PLOT");
        y += 42;
        Text(x, y, "PEOPLE INSIDE  " + occupants.Count.ToString(CultureInfo.InvariantCulture) +
            "    VISITORS  " + visitors.Count.ToString(CultureInfo.InvariantCulture)); y += 27;

        const int pageSize = 7;
        int pageCount = Math.Max(1, (visitors.Count + pageSize - 1) / pageSize);
        instance.VisitorPage = Math.Clamp(instance.VisitorPage, 0, pageCount - 1);
        int first = instance.VisitorPage * pageSize;
        int last = Math.Min(visitors.Count, first + pageSize);

        if (visitors.Count == 0)
        {
            TextDim(x, y, "No other players currently have fresh presence inside this plot's bounds.");
            y += 31;
        }
        else
        {
            for (int index = first; index < last; index++)
            {
                var visitor = visitors[index];
                string identity = visitor.PlayerIdentity;
                var member = members.FirstOrDefault(row => SameIdentity(row.MemberIdentity, identity));
                var activeInvitation = invitations.FirstOrDefault(row => SameIdentity(row.TargetIdentity, identity));
                var block = blocks.FirstOrDefault(row => SameIdentity(row.PlayerIdentity, identity));
                string role = block is not null || (member is not null && string.Equals(member.Role, "blocked", StringComparison.OrdinalIgnoreCase))
                    ? "blocked"
                    : member is not null && !string.IsNullOrWhiteSpace(member.Role)
                        ? member.Role.ToLowerInvariant()
                        : activeInvitation is not null && !string.IsNullOrWhiteSpace(activeInvitation.Role)
                            ? activeInvitation.Role.ToLowerInvariant()
                            : "visitor";

                string displayName = string.IsNullOrWhiteSpace(visitor.DisplayName) ? "Unknown player" : visitor.DisplayName;
                Text(x, y + 2, Clip(displayName, 24) + "  Â·  " + Short(identity));
                TextDim(x, y + 20, "ROLE  " + role.ToUpperInvariant());

                float actionX = x + width - 184;
                if (string.Equals(role, "blocked", StringComparison.OrdinalIgnoreCase))
                {
                    if (ActionButton(new Rectangle(actionX + 82, y + 8, 92, 27), "UNBLOCK", true, false))
                    {
                        var result = RiftWorldCommandBus.Dispatch(new WorldPlotGateUnblockPlayerCommand(plot.PlotId, identity));
                        if (member is not null && string.Equals(member.Role, "blocked", StringComparison.OrdinalIgnoreCase))
                            RiftWorldCommandBus.Dispatch(new WorldPlotGateRemoveMemberCommand(plot.PlotId, identity));
                        SetStatus(instance, result.Message);
                    }
                }
                else
                {
                    if (member is null && activeInvitation is null &&
                        ActionButton(new Rectangle(actionX, y + 8, 82, 27), "GRANT", true, false))
                    {
                        var result = RiftWorldCommandBus.Dispatch(new WorldPlotGateSetMemberCommand(plot.PlotId, identity, "visitor"));
                        SetStatus(instance, result.Message);
                    }
                    if (ActionButton(new Rectangle(actionX + 88, y + 8, 86, 27), "BLOCK", true, false))
                    {
                        var result = RiftWorldCommandBus.Dispatch(new WorldPlotGateBlockPlayerCommand(
                            plot.PlotId, identity, "Blocked by the plot owner."));
                        SetStatus(instance, result.Message);
                    }
                }
                y += 43;
            }

            if (pageCount > 1)
            {
                y += 2;
                if (ActionButton(new Rectangle(x, y, 92, 27), "PREVIOUS", instance.VisitorPage > 0, false))
                    instance.VisitorPage--;
                Text(x + 104, y + 7, "PAGE " + (instance.VisitorPage + 1) + " / " + pageCount);
                if (ActionButton(new Rectangle(x + width - 92, y, 92, 27), "NEXT", instance.VisitorPage < pageCount - 1, false))
                    instance.VisitorPage++;
                y += 33;
            }
        }

        TextDim(x, y + 4, "The owner is always shown; the owner is marked inside only while physically within the plot bounds."); y += 21;
        TextDim(x, y + 4, "BLOCK prevents future admission. It does not teleport a player already inside.");
    }

    private static void DrawAutomation(DbConnection connection, WorldPlotParcel plot, PlotEditorInstance instance,
        float x, float y, float width)
    {
        Heading(x, y, "PLOT PRESENCE AUTOMATION"); y += 28;
        TextDim(x, y, "Rules react to owner/visitor entry and exit events. Actions are stored as intents for future consumers."); y += 24;

        var rules = connection.Db.PlotPresenceAutomation.AutomationRule.Iter()
            .Where(row => row.PlotId == plot.PlotId)
            .OrderBy(row => row.EventType, StringComparer.Ordinal)
            .ThenBy(row => row.RuleId, StringComparer.Ordinal)
            .ToList();
        var recentEvents = connection.Db.PlotPresenceAutomation.PresenceEvent.Iter()
            .Where(row => row.PlotId == plot.PlotId)
            .OrderByDescending(row => row.OccurredUnixMicroseconds)
            .Take(5)
            .ToList();
        var intents = connection.Db.PlotPresenceAutomation.AutomationIntent.Iter()
            .Where(row => row.PlotId == plot.PlotId)
            .ToList();
        int pending = intents.Count(row => string.Equals(row.Status, "pending", StringComparison.OrdinalIgnoreCase));

        Text(x, y, "RULES  " + rules.Count + "    RECENT EVENTS  " + recentEvents.Count + "    PENDING INTENTS  " + pending); y += 28;

        float bw = MathF.Max(150, (width - 12) * 0.5f);
        if (ActionButton(new Rectangle(x, y, bw, 29), "ADD OWNER ENTERED", true, false))
            AddPresenceAutomationRule(plot.PlotId, "owner_entered", instance);
        if (ActionButton(new Rectangle(x + bw + 12, y, bw, 29), "ADD OWNER LEFT", true, false))
            AddPresenceAutomationRule(plot.PlotId, "owner_left", instance);
        y += 36;
        if (ActionButton(new Rectangle(x, y, bw, 29), "ADD VISITOR ENTERED", true, false))
            AddPresenceAutomationRule(plot.PlotId, "visitor_entered", instance);
        if (ActionButton(new Rectangle(x + bw + 12, y, bw, 29), "ADD VISITOR LEFT", true, false))
            AddPresenceAutomationRule(plot.PlotId, "visitor_left", instance);
        y += 43;

        Heading(x, y, "AUTOMATION RULES"); y += 25;
        if (rules.Count == 0)
        {
            TextDim(x, y, "No rules yet. Add one above to start recording matching events as intents."); y += 22;
        }
        foreach (var rule in rules.Take(5))
        {
            Text(x, y + 2, Clip(rule.EventType.ToUpperInvariant() + "  â†’  " + rule.ActionType.ToUpperInvariant(), 56));
            TextDim(x, y + 18, (rule.Enabled ? "ENABLED" : "DISABLED") + "  Â·  " + Short(rule.RuleId));
            if (ActionButton(new Rectangle(x + width - 90, y + 4, 82, 26), "DELETE", true, false))
            {
                var result = RiftWorldCommandBus.Dispatch(
                    new WorldPlotPresenceAutomationDeleteRuleCommand(plot.PlotId, rule.RuleId));
                SetStatus(instance, result.Message);
            }
            y += 39;
        }

        y += 2;
        Heading(x, y, "RECENT PRESENCE EVENTS"); y += 24;
        if (recentEvents.Count == 0)
        {
            TextDim(x, y, "No owner/visitor entry or exit events have been recorded yet."); y += 20;
        }
        foreach (var presenceEvent in recentEvents.Take(4))
        {
            TextDim(x, y, presenceEvent.EventType.ToUpperInvariant() + "  Â·  " + Clip(presenceEvent.DisplayName, 22));
            y += 19;
        }
        TextDim(x, y + 4, "Queued intents are not executed automatically. NPC, gate and notification consumers can be added later.");
    }

    private static void AddPresenceAutomationRule(string plotId, string eventType, PlotEditorInstance instance)
    {
        var result = RiftWorldCommandBus.Dispatch(new WorldPlotPresenceAutomationUpsertRuleCommand(
            plotId, Guid.NewGuid().ToString("N"), eventType, "log_event", "{}", true));
        SetStatus(instance, result.Message);
    }
    private static void DrawAccess(DbConnection connection, WorldPlotParcel plot, PlotEditorInstance instance, float x, float y, float width)
    {
        Heading(x, y, "VISITORS, MEMBERS AND INVITATIONS"); y += 36;
        Text(x, y, "Target player identity (paste the full SpacetimeDB identity):"); y += 24;
        DrawTextBox(new Rectangle(x, y, MathF.Min(440, width - 12), 34), instance.InviteIdentity, instance.InviteInputFocused,
            value => instance.InviteIdentity = value, 160);
        y += 47;
        if (ActionButton(new Rectangle(x, y, 150, 32), "ROLE: " + instance.InviteRole.ToUpperInvariant(), true, false))
        {
            int index = Array.IndexOf(Roles, instance.InviteRole);
            instance.InviteRole = Roles[(index + 1 + Roles.Length) % Roles.Length];
        }
        if (ActionButton(new Rectangle(x + 162, y, 150, 32), "ADD MEMBER", !string.IsNullOrWhiteSpace(instance.InviteIdentity), false))
        {
            var result = RiftWorldCommandBus.Dispatch(new WorldPlotGateSetMemberCommand(plot.PlotId, instance.InviteIdentity.Trim(), instance.InviteRole));
            SetStatus(instance, result.Message);
        }
        if (ActionButton(new Rectangle(x + 324, y, 168, 32), "SEND 24H INVITE", !string.IsNullOrWhiteSpace(instance.InviteIdentity), false))
        {
            var result = RiftWorldCommandBus.Dispatch(new WorldPlotGateCreateInvitationCommand(
                plot.PlotId, Guid.NewGuid().ToString("N"), instance.InviteIdentity.Trim(), 1440u, instance.InviteRole));
            SetStatus(instance, result.Message);
        }
        y += 49;

        var members = connection.Db.WorldPlotGateMember.Iter().Where(m => m.PlotId == plot.PlotId).OrderBy(m => m.MemberIdentity).ToList();
        var invites = connection.Db.WorldPlotGateInvitation.Iter().Where(i => i.PlotId == plot.PlotId && !i.Revoked).OrderByDescending(i => i.ExpiresUnixMicroseconds).ToList();
        Text(x, y, "MEMBERS  " + members.Count + "    ACTIVE INVITATIONS  " + invites.Count); y += 26;
        foreach (var member in members.Take(6))
        {
            Text(x, y, Short(member.MemberIdentity) + "   ·   " + member.Role);
            if (ActionButton(new Rectangle(x + 410, y - 5, 116, 26), "REMOVE", true, false))
            {
                var result = RiftWorldCommandBus.Dispatch(new WorldPlotGateRemoveMemberCommand(plot.PlotId, member.MemberIdentity));
                SetStatus(instance, result.Message);
            }
            y += 31;
        }
        if (members.Count > 6) TextDim(x, y, "Additional members are available in the subscribed table.");
        y += 20;
        foreach (var invite in invites.Take(4))
        {
            bool active = invite.ExpiresUnixMicroseconds > DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() * 1000;
            TextDim(x, y, Short(invite.TargetIdentity) + "   ·   " + invite.Role + "   ·   " + (active ? "ACTIVE" : "EXPIRED"));
            if (ActionButton(new Rectangle(x + 410, y - 5, 116, 26), "REVOKE", true, false))
            {
                var result = RiftWorldCommandBus.Dispatch(new WorldPlotGateRevokeInvitationCommand(plot.PlotId, invite.InvitationId));
                SetStatus(instance, result.Message);
            }
            y += 27;
        }
        TextDim(x, y + 8, "Only the owner, a manager or a RiftWorld administrator can change access. The backend enforces this for every reducer.");
    }

    // RIFTWORLD_PLOT_OWNER_SECURITY_HISTORY_PAGE_V1
    private static void DrawSecurity(DbConnection connection, WorldPlotParcel plot, PlotEditorInstance instance,
        float x, float y, float width)
    {
        Heading(x, y, "SECURITY & ACCESS HISTORY"); y += 27;
        TextDim(x, y, "Recent gate decisions and blocked identities for this plot. Owner actions are checked by the server."); y += 25;

        var blocks = connection.Db.WorldPlotGateBlock.Iter()
            .Where(row => row.PlotId == plot.PlotId)
            .OrderByDescending(row => row.CreatedUnixMicroseconds)
            .ToList();
        var audits = connection.Db.WorldPlotGateAudit.Iter()
            .Where(row => row.PlotId == plot.PlotId)
            .OrderByDescending(row => row.CreatedUnixMicroseconds)
            .Take(5)
            .ToList();
        var admissions = connection.Db.WorldPlotGateAdmissionResult.Iter()
            .Where(row => row.PlotId == plot.PlotId)
            .ToList();

        int allowed = audits.Count(row => row.Allowed);
        int denied = audits.Count(row => !row.Allowed);
        float tileWidth = (width - 24) / 3f;
        Tile(x, y, tileWidth, "BLOCKED PLAYERS", blocks.Count.ToString(CultureInfo.InvariantCulture));
        Tile(x + tileWidth + 12, y, tileWidth, "ADMISSION RESULTS", admissions.Count.ToString(CultureInfo.InvariantCulture));
        Tile(x + (tileWidth + 12) * 2, y, tileWidth, "RECENT ALLOW / DENY", allowed + " / " + denied);
        y += 78;

        Heading(x, y, "BLOCKED IDENTITIES"); y += 24;
        if (blocks.Count == 0)
        {
            TextDim(x, y, "No players are currently listed as blocked for this plot."); y += 22;
        }
        else
        {
            foreach (var block in blocks.Take(3))
            {
                Text(x, y + 1, "PLAYER  " + Short(block.PlayerIdentity));
                TextDim(x, y + 19, Clip(block.Reason, 62) + "  Â·  BY " + Short(block.BlockedBy));
                if (ActionButton(new Rectangle(x + width - 96, y + 5, 88, 27), "UNBLOCK", true, false))
                {
                    var result = RiftWorldCommandBus.Dispatch(
                        new WorldPlotGateUnblockPlayerCommand(plot.PlotId, block.PlayerIdentity));
                    var member = connection.Db.WorldPlotGateMember.Iter().FirstOrDefault(row =>
                        row.PlotId == plot.PlotId && SameIdentity(row.MemberIdentity, block.PlayerIdentity));
                    if (member is not null && string.Equals(member.Role, "blocked", StringComparison.OrdinalIgnoreCase))
                        RiftWorldCommandBus.Dispatch(new WorldPlotGateRemoveMemberCommand(plot.PlotId, block.PlayerIdentity));
                    SetStatus(instance, result.Message);
                }
                y += 40;
            }
            if (blocks.Count > 3)
            {
                TextDim(x, y, "Showing the 3 newest block records. Total: " + blocks.Count); y += 20;
            }
        }

        y += 3;
        Heading(x, y, "RECENT GATE AUDIT"); y += 23;
        if (audits.Count == 0)
        {
            TextDim(x, y, "No gate audit records have been received for this plot yet."); y += 22;
        }
        else
        {
            foreach (var audit in audits)
            {
                string stamp;
                try
                {
                    stamp = DateTimeOffset.FromUnixTimeMilliseconds(audit.CreatedUnixMicroseconds / 1000)
                        .ToString("HH:mm:ss 'UTC'", CultureInfo.InvariantCulture);
                }
                catch { stamp = "TIME N/A"; }
                string decision = audit.Allowed ? "ALLOWED" : "DENIED";
                Text(x, y + 1, stamp + "  " + decision + "  " + Clip(audit.Action, 30));
                TextDim(x, y + 18, Clip(audit.Message, 80) + "  Â·  " + Short(audit.ActorIdentity));
                y += 37;
            }
        }
        TextDim(x, y + 3, "UNBLOCK removes the active block and any matching blocked member role; audit entries remain read-only.");
    }
    private static void DrawDungeon(WorldPlotParcel plot, PlotEditorInstance instance, float x, float y, float width)
    {
        Heading(x, y, "PLOT DUNGEON INSTANCE"); y += 36;
        Text(x, y, "Configured: " + (instance.HasDungeonConfig ? "YES" : "NO") + "   ·   Enabled: " + OnOff(instance.DungeonEnabled)); y += 31;
        if (ActionButton(new Rectangle(x, y, 190, 34), "DUNGEON " + (instance.DungeonEnabled ? "ENABLED" : "DISABLED"), true, instance.DungeonEnabled)) instance.DungeonEnabled = !instance.DungeonEnabled;
        if (ActionButton(new Rectangle(x + 202, y, 190, 34), "TYPE: " + instance.DungeonType.ToUpperInvariant(), true, false))
        {
            int index = Array.IndexOf(DungeonTypes, instance.DungeonType);
            instance.DungeonType = DungeonTypes[(index + 1 + DungeonTypes.Length) % DungeonTypes.Length];
        }
        y += 46;
        if (ActionButton(new Rectangle(x, y, 190, 34), "DIFFICULTY: " + instance.DungeonDifficulty.ToUpperInvariant(), true, false))
        {
            int index = Array.IndexOf(Difficulties, instance.DungeonDifficulty);
            instance.DungeonDifficulty = Difficulties[(index + 1 + Difficulties.Length) % Difficulties.Length];
        }
        if (ActionButton(new Rectangle(x + 202, y, 92, 34), "PARTY -", instance.MaxPartySize > 1, false)) instance.MaxPartySize--;
        if (ActionButton(new Rectangle(x + 304, y, 92, 34), "PARTY +", instance.MaxPartySize < 64, false)) instance.MaxPartySize++;
        Text(x + 409, y + 8, "Max " + instance.MaxPartySize); y += 54;
        if (ActionButton(new Rectangle(x, y, 238, 38), "SAVE DUNGEON CONFIG", true, false))
        {
            var result = RiftWorldCommandBus.Dispatch(new WorldPlotConfigureDungeonCommand(
                plot.PlotId, instance.DungeonEnabled, instance.DungeonType, instance.DungeonDifficulty, instance.MaxPartySize));
            SetStatus(instance, result.Message);
        }
        if (ActionButton(new Rectangle(x + 250, y, 238, 38), "REQUEST DUNGEON INSTANCE", instance.HasDungeonConfig && instance.DungeonEnabled, false))
        {
            instance.LastDungeonRequestId = Guid.NewGuid().ToString("N");
            var result = RiftWorldCommandBus.Dispatch(new WorldPlotDungeonRequestCommand(plot.PlotId, instance.LastDungeonRequestId));
            SetStatus(instance, result.Message + " Waiting for the subscribed receiver result.");
            if (!result.Accepted) instance.LastDungeonRequestId = string.Empty;
        }
        y += 54;
        TextDim(x, y, "The main module validates the plot owner and queues the request to the configured Dungeons receiver. This action does not create a local fake instance.");
    }

    private static void DrawTown(DbConnection connection, WorldPlotParcel plot, PlotEditorInstance instance, float x, float y, float width)
    {
        Heading(x, y, "TOWN ECONOMY  /  SERVER STATE"); y += 36;
        var town = connection.Db.WorldPlotTown.Iter().FirstOrDefault(t => t.PlotId == plot.PlotId);
        if (town is null || string.IsNullOrWhiteSpace(town.PlotId))
        {
            TextDim(x, y, "No town-hall progression row exists for this plot yet.");
            return;
        }
        Text(x, y, "TOWN LEVEL  " + town.Level); y += 25;
        Text(x, y, "EXPERIENCE  " + town.Experience.ToString("N0", CultureInfo.InvariantCulture)); y += 25;
        Text(x, y, "HEALTH  " + town.Health + " / " + town.MaxHealth); y += 25;
        Text(x, y, "BUILD OBJECTS  " + town.CountedBuildObjects); y += 25;
        Text(x, y, "TOWN HALL  " + (town.HasSeenTownHall ? "DISCOVERED" : "NOT DISCOVERED")); y += 35;
        var listings = connection.Db.WorldPlotTownAuctionListing.Iter().Where(a => a.PlotId == plot.PlotId).OrderByDescending(a => a.CreatedUtcTicks).Take(6).ToList();
        Text(x, y, "AUCTION LISTINGS  " + listings.Count); y += 26;
        foreach (var listing in listings)
        {
            TextDim(x, y, listing.ListingId + "  ·  " + listing.HighestBid.ToString("N0", CultureInfo.InvariantCulture) + " gold  ·  " + (listing.IsClosed ? "CLOSED" : "OPEN"));
            y += 24;
        }
        TextDim(x, y + 8, "This owner view is read-only for auction settlement. Existing auction reducers remain authoritative.");
    }

    private static void DrawPhysical(WorldPlotParcel plot, PlotEditorInstance instance, float x, float y, float width)
    {
        Heading(x, y, "PHYSICAL GATE DEBUGGER"); y += 36;
        Text(x, y, "Target plot: " + plot.PlotId); y += 26;
        Text(x, y, "Scene: " + plot.SceneId); y += 26;
        Text(x, y, "3D overlay: " + (WorldPlotGatePhysicalDebugger.Enabled ? "ACTIVE" : "OFF")); y += 27;
        Text(x, y, "Gate object: " + WorldPlotGatePhysicalDebugger.GateObjectName); y += 25;
        Text(x, y, "Portal anchor: " + WorldPlotGatePhysicalDebugger.AnchorPosition); y += 25;
        Text(x, y, "Detected components: " + WorldPlotGatePhysicalDebugger.ComponentSummary); y += 25;
        Text(x, y, "Collider: " + WorldPlotGatePhysicalDebugger.ColliderDetails); y += 27;
        TextDim(x, y, WorldPlotGatePhysicalDebugger.Status); y += 38;
        if (ActionButton(new Rectangle(x, y, 220, 36), WorldPlotGatePhysicalDebugger.Enabled ? "HIDE PHYSICAL OVERLAY" : "SHOW PHYSICAL OVERLAY", true, WorldPlotGatePhysicalDebugger.Enabled))
            WorldPlotGatePhysicalDebugger.Toggle(plot.PlotId);
        y += 48;
        if (ActionButton(new Rectangle(x, y, 220, 36), "OPEN PLOT SCENE", true, false))
        {
            try { SceneManager.Open(WorldPlotGatePhysicalDebugger.CurrentWorld ?? throw new InvalidOperationException("World not available."), plot.SceneId); }
            catch (Exception ex) { SetStatus(instance, ex.Message); }
        }
        TextDim(x, y + 52, "Read-only 3D diagnostics: the debugger adds runtime-only frame/trigger markers at the actual ScenePortal transform. It never edits or serializes collider geometry.");
    }

    private static string NormalizeAccessMode(string? value)
    {
        string normalized = value?.Trim() ?? string.Empty;
        return normalized.Length == 0 ? "public" : normalized.ToLowerInvariant();
    }
    private static void DrawTextBox(Rectangle rect, string value, bool focused, Action<string> set, int maxLength)
    {
        Vector2 mouse = GetUiMousePosition();
        bool hot = Rl.CheckCollisionPointRec(mouse, rect);
        if (hot && Rl.IsMouseButtonPressed(MouseButton.Left))
        {
            if (_selectedPlotId.Length > 0 && Instances.TryGetValue(_selectedPlotId, out PlotEditorInstance? instance))
                instance.InviteInputFocused = true;
        }
        Rl.DrawRectangleRec(rect, focused ? new Color(37, 49, 69, 255) : new Color(20, 28, 43, 255));
        Rl.DrawRectangleLinesEx(rect, 1, focused ? Gold : Muted);
        Rl.DrawText(value.Length == 0 ? "Click and type identity..." : Clip(value, 64), (int)rect.X + 9, (int)rect.Y + 10, 13, value.Length == 0 ? Muted : White);
        if (!focused) return;
        int code;
        while ((code = Rl.GetCharPressed()) > 0)
            if (code >= 32 && code < 127 && value.Length < maxLength) value += (char)code;
        if (Rl.IsKeyPressed(KeyboardKey.Backspace) && value.Length > 0) value = value[..^1];
        if (Rl.IsKeyPressed(KeyboardKey.Enter))
        {
            if (_selectedPlotId.Length > 0 && Instances.TryGetValue(_selectedPlotId, out PlotEditorInstance? instance))
                instance.InviteInputFocused = false;
        }
        set(value);
    }

    private static void OpenPage(Page page)
    {
        _open = true;
        if (Instances.TryGetValue(_selectedPlotId, out PlotEditorInstance? instance))
            instance.CurrentPage = page;
    }

    private static void TogglePhysicalDebug()
    {
        if (string.IsNullOrWhiteSpace(_selectedPlotId)) return;
        WorldPlotGatePhysicalDebugger.Toggle(_selectedPlotId);
        OpenPage(Page.Physical);
    }

    private static bool ActionButton(Rectangle rect, string label, bool enabled, bool active)
    {
        Vector2 mouse = GetUiMousePosition();
        bool hot = enabled && Rl.CheckCollisionPointRec(mouse, rect);
        Rl.DrawRectangleRounded(rect, 0.12f, 5, !enabled ? new Color(20, 24, 34, 255) : active ? new Color(90, 72, 37, 255) : hot ? new Color(54, 67, 92, 255) : new Color(30, 40, 60, 255));
        Rl.DrawRectangleLinesEx(rect, 1, enabled ? GoldDim : new Color(64, 70, 80, 255));
        int textWidth = Rl.MeasureText(label, 12);
        Rl.DrawText(label, (int)(rect.X + (rect.Width - textWidth) * 0.5f), (int)(rect.Y + (rect.Height - 12) * 0.5f), 12, enabled ? White : Muted);
        return hot && Rl.IsMouseButtonPressed(MouseButton.Left);
    }

    private static void Tile(float x, float y, float width, string title, string value)
    {
        Rectangle rect = new(x, y, width, 66);
        Rl.DrawRectangleRounded(rect, 0.08f, 5, new Color(20, 29, 44, 255));
        Rl.DrawRectangleLinesEx(rect, 1, GoldDim);
        Rl.DrawText(title, (int)x + 9, (int)y + 9, 10, Muted);
        Rl.DrawText(Clip(value, 22), (int)x + 9, (int)y + 31, 18, Gold);
    }

    private static void Heading(float x, float y, string text) => Rl.DrawText(text, (int)x, (int)y, 17, Gold);
    private static void Text(float x, float y, string text) => Rl.DrawText(Clip(text, 104), (int)x, (int)y, 13, White);
    private static void TextDim(float x, float y, string text) => Rl.DrawText(Clip(text, 120), (int)x, (int)y, 11, Muted);
    private static void DrawStatus(string text) => Rl.DrawText(Clip(text, 100), 14, 100, 12, Gold);
    private static void SetStatus(PlotEditorInstance instance, string status) { instance.Status = status; instance.StatusAtUtc = DateTime.UtcNow; }
    private static bool SameIdentity(string left, string right) => NormalizeIdentity(left) == NormalizeIdentity(right);
    private static string NormalizeIdentity(string value) => (value ?? string.Empty).Replace("0x", string.Empty, StringComparison.OrdinalIgnoreCase).Trim().ToLowerInvariant();
    private static string Short(string value) => value.Length <= 18 ? value : value[..8] + "..." + value[^6..];
    private static string Clip(string value, int max) => string.IsNullOrEmpty(value) || value.Length <= max ? value : value[..Math.Max(0, max - 1)] + "…";
    private static string F(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
    private static string OnOff(bool value) => value ? "ON" : "OFF";
    private static readonly Color Gold = new(210, 177, 111, 255);
    private static readonly Color GoldDim = new(113, 94, 59, 255);
    private static readonly Color White = new(233, 236, 241, 255);
    private static readonly Color Muted = new(145, 158, 178, 255);
}
