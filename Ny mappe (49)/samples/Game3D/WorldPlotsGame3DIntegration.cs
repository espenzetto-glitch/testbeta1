using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Reflection;
using Raylib_cs;
using RiftWorld.Net;
using RiftWorld.WorldPlots.Runtime;
using RiftWorld.WorldPlots;
using SharpEngine.Graphics3D;
using SharpEngine.Graphics3D.Editor;
using SpacetimeDB.Types;

namespace Game3D;

/// <summary>
/// Additive WorldPlots UI and native scene synchronizer.
/// Reads public plot tables through the existing admin/editor connection,
/// sends player actions through the existing NetClient connection, and never
/// creates another SpacetimeDB connection or subscription.
/// </summary>
public static class WorldPlotsGame3DIntegration
{
    private static EditorApi? _lastEditor;
    private static string _activeScene = "MainScene";
    // WORLD_PLOT_CSHARP15_PER_PLOT_SCENES_V1
    private static World? _commandWorld;
    private static WorldPlotCommandBridge<WorldPlotCommand>? _commandBridge;
    private static string _selectedPlotId = "";
    // RIFTWORLD_PLOT_GATE_MIGRATION_STATE_V1
    private static bool _gateMigrationRequested;
private static string _status = "Waiting for RiftWorld subscription.";

    // Admin create-plot draft.
    private static string _newPlotId = "plot-001";
    private static string _newSceneId = "Plot_plot-001";
    private static string _minX = "-10";
    private static string _minY = "-2";
    private static string _minZ = "-10";
    private static string _maxX = "10";
    private static string _maxY = "20";
    private static string _maxZ = "10";
    private static string _newPrice = "500";
    private static string _newMaxObjects = "200";

    // Selected plot administration draft.
    private static bool _plotForSale = true;
    private static bool _plotLocked;
    private static string _plotPrice = "500";

    // Object placement draft.
    private static string _objectId = "plot-object-001";
    private static string _prefabId = "Cube";
    private static string _objectX = "0";
    private static string _objectY = "0";
    private static string _objectZ = "0";
    private static string _rotationX = "0";
    private static string _rotationY = "0";
    private static string _rotationZ = "0";
    private static string _scaleX = "1";
    private static string _scaleY = "1";
    private static string _scaleZ = "1";
    private static string _jsonData = "{}";

    private static readonly Dictionary<string, ulong> RenderedRevisions = new(StringComparer.Ordinal);

    public static void SetActiveScene(string scene)
    {
        if (!string.IsNullOrWhiteSpace(scene))
            _activeScene = scene.Trim();
    }

    /// <summary>
    /// Call from the existing editor script's OnUpdate after FrameTick.
    /// The cache is already populated by the existing SubscribeToAllTables call.
    /// </summary>
    public static void Tick(EditorApi? editor)
    {
        if (editor is null)
            return;
        _lastEditor = editor;
        if (!RiftWorldAdminSession.IsSubscribed)
            return;

        if (!ReferenceEquals(_commandWorld, editor.World) || _commandBridge is null)
        {
            _commandWorld = editor.World;
            _commandBridge = new WorldPlotCommandBridge<WorldPlotCommand>(
                Game3DPlotAdmin.Wrap(new Game3DWorldPlotCommandDispatcher(_commandWorld, ResolveBuildConnectionForCommand)));
            RiftWorldCommandBus.RegisterWorldPlotBridge(_commandBridge);
        }

        DbConnection? connection = RiftWorldAdminSession.Connection;
        if (connection is null)
            return;

        try
        {
            // RIFTWORLD_MAINCLOUD_SCENE_EDITOR_TICK_V1
            RiftWorldMainCloudSceneClient.Tick(editor.World, connection, _activeScene);
            // RIFTWORLD_PLOT_GATE_SCENE_AUTOMIGRATION_HOOK_V1
            // Admin editor pass: add missing gates to older plot scenes once, preserving existing scene objects.
            if (RiftWorldAdminSession.CanAdmin)
                WorldPlotGateSceneBuilder.EnsureForPlots(connection.Db.WorldPlotParcel.Iter(), _activeScene);            SyncNativePlotObjects(editor.World, connection);
            RiftWorldPlotAiSceneSync.Tick(editor.World, connection, _activeScene); // RIFTWORLD_PLOT_AI_SCENE_SYNC_HOOK_V1
            RiftWorldPlotAiNpcSceneSync.Tick(editor.World, connection, _activeScene); // RIFTWORLD_PLOT_AI_NPC_SCENE_SYNC_HOOK_V1
            RiftWorldTownAuctionClient.ApplyVisualScale(editor.World, connection);
            RiftWorldTownAuctionClient.HostTick();
        }
        catch (Exception ex)
        {
            _status = "Scene sync error: " + ex.Message;
            RiftWorldAdminSession.LogMessage("[WORLD PLOTS] " + _status);
        }
    }

    // RIFTWORLD_TOWN_ECONOMY_PLAYER_WORLD_TICK_V1
    /// <summary>Runs persisted plot-object synchronization in standalone player builds.</summary>
    public static void TickPlayerWorld(World world, DbConnection connection, string activeScene)
    {
        if (world is null || connection is null) return;
        if (!string.IsNullOrWhiteSpace(activeScene))
            _activeScene = activeScene.Trim();

        if (!ReferenceEquals(_commandWorld, world) || _commandBridge is null)
        {
            _commandWorld = world;
            _commandBridge = new WorldPlotCommandBridge<WorldPlotCommand>(
                Game3DPlotAdmin.Wrap(new Game3DWorldPlotCommandDispatcher(_commandWorld, ResolveBuildConnectionForCommand)));
            RiftWorldCommandBus.RegisterWorldPlotBridge(_commandBridge);
        }

        try
        {
            // RIFTWORLD_MAINCLOUD_SCENE_PLAYER_TICK_V1
            RiftWorldMainCloudSceneClient.Tick(world, connection, _activeScene);
            SyncNativePlotObjects(world, connection);
            RiftWorldPlotAiSceneSync.Tick(world, connection, _activeScene); // RIFTWORLD_PLOT_AI_SCENE_SYNC_HOOK_V1
            RiftWorldPlotAiNpcSceneSync.Tick(world, connection, _activeScene); // RIFTWORLD_PLOT_AI_NPC_SCENE_SYNC_HOOK_V1
            RiftWorldTownAuctionClient.ApplyVisualScale(world, connection);
            RiftWorldTownAuctionClient.HostTick();
        }
        catch (Exception ex)
        {
            _status = "Player plot sync error: " + ex.Message;
        }
    }

    public static void DrawPanel(PanelBuilder ui)
    {
        ui.Heading("WORLD PLOTS  /  LAND & BUILDING");
        ui.Dim("PERSISTENT PLAYER LAND  Â·  SAVED BUILD OBJECTS  Â·  SHARED MULTIPLAYER WORLD");
        ui.Label("ACTIVE SCENE  " + _activeScene);
        ui.Label("ADMIN SESSION  " + RiftWorldAdminSession.StatusText);
        ui.Label("ADMIN IDENTITY CHECK  " + (RiftWorldAdminSession.CanAdmin
            ? "MATCH / ACTIONS ENABLED"
            : RiftWorldAdminSession.IsConnected ? "MISMATCH / READ-ONLY" : "WAITING FOR CONNECTION"));
        ui.Label("PLAYER SESSION  " + (NetClient.Current?.Status ?? "Not started"));
        // RIFTWORLD_PLOT_GATE_SCENE_STATUS_V1
        ui.Dim(WorldPlotGateSceneBuilder.Status);        ui.Dim(_status);

        // RIFTWORLD_PLOT_OWNER_PLAYER_CONNECTION_FALLBACK_V1
        DbConnection? adminConnection = null;
        if (RiftWorldAdminSession.CanAdmin && RiftWorldAdminSession.IsConnected && RiftWorldAdminSession.IsSubscribed)
            adminConnection = RiftWorldAdminSession.Connection;
        if (adminConnection is null && NetClient.Current is { Ready: true, Conn: not null } playerForPlots)
            adminConnection = playerForPlots.Conn;
        if (adminConnection is null && RiftWorldAdminSession.IsConnected && RiftWorldAdminSession.IsSubscribed)
            adminConnection = RiftWorldAdminSession.Connection;
        if (adminConnection is null)
        {
            if (!RiftWorldAdminSession.IsConnected)
            {
                ui.Separator();
                ui.Heading("ADMIN CONNECTION");
                ui.Dim("The existing RiftWorld editor connection is offline. Plot data will appear after it reconnects and subscribes.");
                if (ui.Button("CONNECT / RETRY ADMIN SESSION"))
                    RiftWorldAdminSession.RetryConnection();
            }
            else
            {
                ui.Separator();
                ui.Heading("SYNCHRONIZING WORLD DATA");
                ui.Dim("Connected to SpacetimeDB. Waiting for the shared table subscription to finish.");
                ui.Dim("The plot manager reuses the existing RiftWorld connection; it does not create a second connection.");
            }

            if (!string.IsNullOrWhiteSpace(RiftWorldAdminSession.LastError))
                ui.Dim("LAST ERROR  " + RiftWorldAdminSession.LastError);
            return;
        }

        if (!RiftWorldAdminSession.CanAdmin)
        {
            ui.Separator();
            ui.Heading("READ-ONLY MODE");
            ui.Dim("This client identity does not match RIFTWORLD_ADMIN_IDENTITY. Admin-only controls stay disabled. Plot owners can still manage the Gate Monitor on their own plots.");
            ui.Dim("The server-side reducers remain the final authority and still validate every requested operation.");
        }
        else
        {
            ui.Dim("Admin client identity check passed. The server still validates each admin request.");
        }
        List<WorldPlotParcel> plots;
        try
        {
            plots = adminConnection.Db.WorldPlotParcel.Iter()
                .OrderBy(p => p.SceneId, StringComparer.OrdinalIgnoreCase)
                .ThenBy(p => p.PlotId, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception ex)
        {
            ui.Dim("Could not read WorldPlotParcel: " + ex.Message);
            return;
        }

        ui.Separator();
        // RIFTWORLD_PLOT_GATE_MIGRATION_ONCE_V1
        if (RiftWorldAdminSession.CanAdmin && !_gateMigrationRequested)
        {
            RiftWorldCommandResult migration = RiftWorldCommandBus.Dispatch(new WorldPlotGateMigrateCommand());
            if (migration.Accepted)
                _gateMigrationRequested = true;
            _status = migration.Message;
        }
        ui.Heading("AVAILABLE LAND / PLOT DIRECTORY");
        // RIFTWORLD_PLOT_GATE_SCENE_ADMIN_BUTTON_V1
        if (RiftWorldAdminSession.CanAdmin && ui.Button("CREATE / VERIFY PHYSICAL GATES IN ALL PLOT SCENES"))
            _status = WorldPlotGateSceneBuilder.EnsureForPlots(plots, _activeScene, force: true);        ui.Label("PLOTS  " + plots.Count.ToString(CultureInfo.InvariantCulture));
        if (plots.Count == 0)
        {
            ui.Dim(RiftWorldAdminSession.CanAdmin
                ? "No plots exist yet. Create the first parcel in the administrator section below."
                : "No plots exist yet. An administrator must create the first parcel; this session is currently read-only.");
        }

        foreach (WorldPlotParcel plot in plots.Take(40))
        {
            string owner = plot.Owned ? ShortIdentity(plot.Owner.ToString()) : "UNOWNED";
            string line = $"{plot.PlotId}  Â·  {plot.SceneId}  Â·  {plot.Price} Gold  Â·  {owner}  Â·  {(plot.IsLocked ? "LOCKED" : plot.IsForSale ? "FOR SALE" : "NOT FOR SALE")}";
            line += "  |  " + WorldPlotGateMonitorGame3DIntegration.GetSummary(adminConnection, plot.PlotId);
            ui.Label(line, dim: !string.Equals(_selectedPlotId, plot.PlotId, StringComparison.Ordinal));
            if (ui.Button("SELECT  " + plot.PlotId))
            {
                _selectedPlotId = plot.PlotId;
                _plotForSale = plot.IsForSale;
                _plotLocked = plot.IsLocked;
                _plotPrice = plot.Price.ToString(CultureInfo.InvariantCulture);
                _objectId = "plot-object-" + plot.PlotId + "-01";
            }
        }

        WorldPlotParcel? selected = plots.FirstOrDefault(p =>
            string.Equals(p.PlotId, _selectedPlotId, StringComparison.Ordinal));

        if (selected is not null)
            DrawSelectedPlot(ui, selected, adminConnection);

        if (RiftWorldAdminSession.CanAdmin)
            DrawCreatePlot(ui, adminConnection);
        else
        {
            ui.Separator();
            ui.Heading("ADMINISTRATOR ACTIONS");
            ui.Dim("Plot creation and plot sale/lock settings require the authorized RiftWorld admin identity.");
        }
    }

    /// <summary>Dedicated 3D physical debugger page for database-backed plot scenes.</summary>
    public static void DrawDebuggerPanel(PanelBuilder ui)
    {
        ui.Heading("RIFTWORLD  /  PLOT PHYSICAL DEBUGGER");
        ui.Dim("INSPECT NATIVE SCENES, WORLDMAP CELLS, STREAMING STATE, BOUNDS AND DATABASE OBJECT POSITIONS");

        EditorApi? editor = _lastEditor;
        DbConnection? connection = RiftWorldAdminSession.Connection;
        if (editor is null)
        {
            ui.Dim("Open the Game3D editor and wait for RiftWorldAdminEditorScript to register.");
            return;
        }
        if (connection is null || !RiftWorldAdminSession.IsSubscribed)
        {
            ui.Dim("Waiting for the existing RiftWorld admin/editor database subscription.");
            return;
        }

        List<WorldPlotParcel> plots = connection.Db.WorldPlotParcel.Iter()
            .OrderBy(p => p.SceneId, StringComparer.OrdinalIgnoreCase)
            .ThenBy(p => p.PlotId, StringComparer.OrdinalIgnoreCase)
            .ToList();

        int forSale = plots.Count(p => p.IsForSale && !p.Owned && !p.IsLocked);
        int owned = plots.Count(p => p.Owned);
        int locked = plots.Count(p => p.IsLocked);
        ui.Label($"TOTAL PLOTS  {plots.Count}  Ã‚Â·  FOR SALE  {forSale}  Ã‚Â·  OWNED  {owned}  Ã‚Â·  LOCKED  {locked}");
        ui.Label("EDITOR SCENE  " + SceneManager.CurrentName);

        if (plots.Count == 0)
        {
            ui.Dim("No WorldPlotParcel rows are currently subscribed.");
            return;
        }

        WorldPlotParcel? selected = plots.FirstOrDefault(p =>
            string.Equals(p.PlotId, _selectedPlotId, StringComparison.Ordinal));
        if (selected is null)
        {
            selected = plots[0];
            _selectedPlotId = selected.PlotId;
        }

        ui.Separator();
        ui.Heading("PLOT / SCENE SELECTOR");
        foreach (WorldPlotParcel plot in plots.Take(40))
        {
            string state = plot.Owned ? "OWNED" : plot.IsLocked ? "LOCKED" : plot.IsForSale ? "FOR SALE" : "NOT LISTED";
            ui.Label($"{plot.PlotId}  Ã‚Â·  {plot.SceneId}  Ã‚Â·  {state}");
            if (ui.Button("INSPECT  " + plot.PlotId))
                _selectedPlotId = plot.PlotId;
        }

        selected = plots.FirstOrDefault(p => string.Equals(p.PlotId, _selectedPlotId, StringComparison.Ordinal));
        if (selected is not null)
            WorldPlotPhysicalDebugger.DrawPanel(ui, editor.World, connection, selected,
                (plotId, sceneId) => DispatchCommand(new OpenPlotScene(plotId, sceneId)));
    }
    private static void DrawSelectedPlot(PanelBuilder ui, WorldPlotParcel plot, DbConnection adminConnection)
    {
        ui.Separator();
        ui.Heading("SELECTED PLOT  /  " + plot.PlotId);
        ui.Label("SCENE  " + plot.SceneId);
        ui.Label("OWNER  " + (plot.Owned ? plot.Owner.ToString() : "Unowned"));
        ui.Label($"BOUNDS  X[{plot.MinX}, {plot.MaxX}]  Y[{plot.MinY}, {plot.MaxY}]  Z[{plot.MinZ}, {plot.MaxZ}]");
        ui.Label($"OBJECTS LIMIT  {plot.MaxObjects}  Â·  REVISION  {plot.Revision}");
        if (ui.Button("OPEN PLOT SCENE IN SHARPENGINE EDITOR"))
            DispatchCommand(new OpenPlotScene(plot.PlotId, plot.SceneId));

        NetClient? net = NetClient.Current;
        if (net is not null && net.Ready && net.Conn is not null)
        {
            PlayerCharacter? me = net.Me();
            if (me is not null)
                ui.Label("YOUR GOLD  " + me.Gold.ToString(CultureInfo.InvariantCulture));

            if (!plot.Owned && plot.IsForSale && !plot.IsLocked)
            {
                if (ui.Button("PURCHASE PLOT  /  " + plot.Price + " GOLD"))
                {
                    try
                    {
                        DispatchCommand(new BuyPlot(plot.PlotId));
                        _status = "PurchaseWorldPlot request sent. Awaiting authoritative table update.";
                    }
                    catch (Exception ex) { SetError("Purchase failed to submit: " + ex.Message); }
                }
            }
            else if (plot.Owned && string.Equals(plot.Owner.ToString(), net.Identity, StringComparison.OrdinalIgnoreCase))
                ui.Dim("You own this plot.");
        }
        else
        {
            ui.Dim("Connect the normal player client to purchase plots or build as a player.");
        }

        if (RiftWorldAdminSession.CanAdmin)
        {
            ui.Separator();
            ui.Heading("ADMIN  /  PARCEL SETTINGS");
            ui.Toggle("For Sale", ref _plotForSale);
            ui.Toggle("Locked", ref _plotLocked);
            ui.Text("Price (Gold)", ref _plotPrice);
            if (ui.Button("SAVE PLOT SETTINGS"))
            {
                if (!ulong.TryParse(_plotPrice, NumberStyles.None, CultureInfo.InvariantCulture, out ulong price))
                    SetError("Plot price must be a non-negative whole number.");
                else
                {
                    try
                    {
                        DispatchCommand(new AdminConfigurePlot(plot.PlotId, _plotForSale, _plotLocked, price));
                        _status = "AdminSetWorldPlot request sent.";
                    }
                    catch (Exception ex) { SetError("Plot settings failed to submit: " + ex.Message); }
                }
            }
        }

        DrawPlotObjects(ui, plot, adminConnection);
        DrawObjectPlacement(ui, plot, adminConnection);
        WorldPlotGateMonitorGame3DIntegration.DrawPanel(ui, plot, adminConnection);
        // RIFTWORLD_MAINCLOUD_SCENE_PANEL_V1
        RiftWorldMainCloudSceneClient.DrawPanel(ui, _lastEditor, plot, adminConnection);
        if (RiftWorldMainCloudSceneClient.LegacyAsyncIdcEnabled)
            RiftWorldWorld3DSceneSync.DrawPanel(ui, _lastEditor, plot);
    }

    private static void DrawPlotObjects(PanelBuilder ui, WorldPlotParcel plot, DbConnection adminConnection)
    {
        ui.Separator();
        ui.Heading("PERSISTED BUILD OBJECTS");
        var objects = adminConnection.Db.WorldPlotObject.Iter()
            .Where(o => string.Equals(o.PlotId, plot.PlotId, StringComparison.Ordinal))
            .OrderBy(o => o.ObjectId, StringComparer.Ordinal)
            .ToList();

        ui.Label("SAVED OBJECTS  " + objects.Count.ToString(CultureInfo.InvariantCulture));
        foreach (WorldPlotObject item in objects.Take(30))
        {
            ui.Label($"{item.ObjectId}  Â·  {item.PrefabId}  Â·  ({item.X:0.##}, {item.Y:0.##}, {item.Z:0.##})  Â·  rev {item.Revision}");
            if (ui.Button("LOAD INTO EDIT FORM  " + item.ObjectId))
            {
                _objectId = item.ObjectId;
                _prefabId = item.PrefabId;
                _objectX = F(item.X); _objectY = F(item.Y); _objectZ = F(item.Z);
                _rotationX = F(item.RotX); _rotationY = F(item.RotY); _rotationZ = F(item.RotZ);
                _scaleX = F(item.ScaleX); _scaleY = F(item.ScaleY); _scaleZ = F(item.ScaleZ);
                _jsonData = item.JsonData;
            }
        }
    }

    private static void DrawObjectPlacement(PanelBuilder ui, WorldPlotParcel plot, DbConnection adminConnection)
    {
        ui.Separator();
        ui.Heading("BUILD  /  SAVE OBJECT TO PLOT");
        ui.Dim("The server validates ownership, collaborator access, lock state, bounds, object limits and revision conflicts.");

        ui.Text("Object ID", ref _objectId);
        ui.Text("Primitive / Prefab ID", ref _prefabId);
        ui.Text("Position X", ref _objectX);
        ui.Text("Position Y", ref _objectY);
        ui.Text("Position Z", ref _objectZ);
        ui.Text("Rotation X", ref _rotationX);
        ui.Text("Rotation Y", ref _rotationY);
        ui.Text("Rotation Z", ref _rotationZ);
        ui.Text("Scale X", ref _scaleX);
        ui.Text("Scale Y", ref _scaleY);
        ui.Text("Scale Z", ref _scaleZ);
        ui.Text("JSON Data", ref _jsonData);

        DbConnection? actionConnection = GetBuildConnection(plot.PlotId, adminConnection);
        if (actionConnection is null)
        {
            ui.Dim("Build is unavailable. Connect as the plot owner/collaborator, or use the authorized administrator session.");
            return;
        }

        if (ui.Button("SAVE / PLACE OBJECT"))
            SaveObject(actionConnection, plot.PlotId);

        if (ui.Button("DELETE OBJECT ID FROM THIS PLOT"))
            DeleteObject(actionConnection, plot.PlotId);
    }

    private static DbConnection? GetBuildConnection(string plotId, DbConnection adminConnection)
    {
        NetClient? net = NetClient.Current;
        if (net is not null && net.Ready && net.Conn is not null && HasPlayerBuildPermission(net.Conn, plotId, net.Identity))
            return net.Conn;

        if (RiftWorldAdminSession.CanAdmin)
            return adminConnection;

        return null;
    }

    private static bool HasPlayerBuildPermission(DbConnection connection, string plotId, string identity)
    {
        WorldPlotParcel? plot = connection.Db.WorldPlotParcel.Iter()
            .FirstOrDefault(p => string.Equals(p.PlotId, plotId, StringComparison.Ordinal));
        if (plot is null) return false;
        if (plot.Owned && string.Equals(plot.Owner.ToString(), identity, StringComparison.OrdinalIgnoreCase))
            return true;

        return connection.Db.WorldPlotCollaborator.Iter().Any(c =>
            string.Equals(c.PlotId, plotId, StringComparison.Ordinal) &&
            string.Equals(c.Collaborator.ToString(), identity, StringComparison.OrdinalIgnoreCase) && c.CanBuild);
    }

    private static void SaveObject(DbConnection connection, string plotId)
    {
        if (string.IsNullOrWhiteSpace(_objectId) || string.IsNullOrWhiteSpace(_prefabId))
        {
            SetError("Object ID and primitive/prefab ID are required.");
            return;
        }

        if (!TryFloat(_objectX, out float x) || !TryFloat(_objectY, out float y) || !TryFloat(_objectZ, out float z) ||
            !TryFloat(_rotationX, out float rx) || !TryFloat(_rotationY, out float ry) || !TryFloat(_rotationZ, out float rz) ||
            !TryFloat(_scaleX, out float sx) || !TryFloat(_scaleY, out float sy) || !TryFloat(_scaleZ, out float sz))
        {
            SetError("Position, rotation and scale values must be finite numbers. Use invariant decimal notation, for example 1.25.");
            return;
        }

        if (sx <= 0 || sy <= 0 || sz <= 0)
        {
            SetError("Scale values must be greater than zero.");
            return;
        }
        if (_jsonData.Length > 16384)
        {
            SetError("JSON Data exceeds the 16,384-character server limit.");
            return;
        }

        WorldPlotObject? existing = connection.Db.WorldPlotObject.Iter()
            .FirstOrDefault(o => string.Equals(o.ObjectId, _objectId.Trim(), StringComparison.Ordinal));
        ulong expectedRevision = existing is not null && string.Equals(existing.PlotId, plotId, StringComparison.Ordinal)
            ? existing.Revision : 0UL;

        try
        {
            DispatchCommand(new UpsertPlotObject(
                plotId, _objectId.Trim(), _prefabId.Trim(),
                new PlotTransform(x, y, z, rx, ry, rz, sx, sy, sz),
                string.IsNullOrWhiteSpace(_jsonData) ? "{}" : _jsonData,
                expectedRevision));
            _status = "UpsertWorldPlotObject request sent. Awaiting table replication.";
        }
        catch (Exception ex) { SetError("Object save failed to submit: " + ex.Message); }
    }

    private static void DeleteObject(DbConnection connection, string plotId)
    {
        if (string.IsNullOrWhiteSpace(_objectId))
        {
            SetError("Enter an object ID to delete.");
            return;
        }

        WorldPlotObject? existing = connection.Db.WorldPlotObject.Iter()
            .FirstOrDefault(o => string.Equals(o.ObjectId, _objectId.Trim(), StringComparison.Ordinal) &&
                                 string.Equals(o.PlotId, plotId, StringComparison.Ordinal));
        if (existing is null)
        {
            SetError("That object does not exist in the selected plot.");
            return;
        }

        try
        {
            DispatchCommand(new DeletePlotObject(plotId, existing.ObjectId, checked((long)existing.Revision)));
            _status = "DeleteWorldPlotObject request sent. Awaiting table replication.";
        }
        catch (Exception ex) { SetError("Object delete failed to submit: " + ex.Message); }
    }

    private static void DrawCreatePlot(PanelBuilder ui, DbConnection adminConnection)
    {
        ui.Separator();
        ui.Heading("ADMIN  /  CREATE PARCEL");
        ui.Text("Plot ID", ref _newPlotId);
        ui.Text("Plot Scene Name", ref _newSceneId);
        ui.Text("Minimum X", ref _minX);
        ui.Text("Minimum Y", ref _minY);
        ui.Text("Minimum Z", ref _minZ);
        ui.Text("Maximum X", ref _maxX);
        ui.Text("Maximum Y", ref _maxY);
        ui.Text("Maximum Z", ref _maxZ);
        ui.Text("Price (Gold)", ref _newPrice);
        ui.Text("Maximum Objects", ref _newMaxObjects);

        if (ui.Button("CREATE PLOT PARCEL"))
        {
            if (string.IsNullOrWhiteSpace(_newPlotId) || string.IsNullOrWhiteSpace(_newSceneId) ||
                !TryFloat(_minX, out float minX) || !TryFloat(_minY, out float minY) || !TryFloat(_minZ, out float minZ) ||
                !TryFloat(_maxX, out float maxX) || !TryFloat(_maxY, out float maxY) || !TryFloat(_maxZ, out float maxZ) ||
                !ulong.TryParse(_newPrice, NumberStyles.None, CultureInfo.InvariantCulture, out ulong price) ||
                !uint.TryParse(_newMaxObjects, NumberStyles.None, CultureInfo.InvariantCulture, out uint maxObjects))
            {
                SetError("Check plot identifiers, finite bounds, non-negative Gold price and maximum object count.");
                return;
            }
            if (minX >= maxX || minY >= maxY || minZ >= maxZ || maxObjects == 0)
            {
                SetError("Each minimum bound must be lower than its maximum; maximum objects must be greater than zero.");
                return;
            }

            try
            {
                DispatchCommand(new CreatePlotParcel(
                    _newPlotId.Trim(), _newSceneId.Trim(),
                    new PlotBounds(minX, minY, minZ, maxX, maxY, maxZ), price, maxObjects));
                _selectedPlotId = _newPlotId.Trim();
                _status = "CreateWorldPlot request sent.";
            }
            catch (Exception ex) { SetError("Plot creation failed to submit: " + ex.Message); }
        }
    }

    private static DbConnection? ResolveBuildConnectionForCommand(string plotId)
    {
        DbConnection? admin = RiftWorldAdminSession.Connection;
        return admin is null ? null : GetBuildConnection(plotId, admin);
    }

    private static void DispatchCommand(WorldPlotCommand command)
    {
        if (_commandBridge is null)
        {
            SetError("The C# 15 WorldPlotCommand bridge is not initialized yet.");
            return;
        }

        RiftWorldCommandResult result = RiftWorldCommandBus.Dispatch(new WorldPlotOperationCommand(command));
        if (!result.Accepted)
        {
            SetError(command.GetType().Name + " failed: " + result.Message);
            return;
        }
        _status = result.Message;
    }

    // ---------------------------------------------------------------------
    // Native SharpEngine scene synchronization
    // ---------------------------------------------------------------------

    private static void SyncNativePlotObjects(World world, DbConnection connection)
    {
        // RIFTWORLD_PLOT_GATE_SCENE_REGISTRATION_V1
        // Register every plot before chunk streaming so direct scene hotkeys cannot bypass the gate.
        List<WorldPlotParcel> plotRows = connection.Db.WorldPlotParcel.Iter().ToList();
        WorldStreamer.SetProtectedPlotScenes(plotRows.Select(p => p.SceneId));
        foreach (WorldPlotParcel plot in plotRows)
            ScenePortal.RegisterServerGatedScene(plot.PlotId, plot.SceneId);

        HashSet<string> loadedScenes = GetLoadedSceneNames(world);
        if (loadedScenes.Count == 0 && !string.IsNullOrWhiteSpace(_activeScene))
            loadedScenes.Add(_activeScene);
        if (loadedScenes.Count == 0)
            return;

        var plotsById = plotRows.ToDictionary(p => p.PlotId, p => p, StringComparer.Ordinal);
        var visibleEntityIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (WorldPlotObject row in connection.Db.WorldPlotObject.Iter())
        {
            if (!plotsById.TryGetValue(row.PlotId, out WorldPlotParcel? plot))
                continue;
            if (!loadedScenes.Contains(plot.SceneId))
                continue;

            string entityId = "worldplot-object-" + row.ObjectId;
            visibleEntityIds.Add(entityId);
            Vector3 localPosition = new(row.X, row.Y, row.Z);
            int chunkX = 0;
            int chunkY = 0;
            Vector3 sceneOffset = Vector3.Zero;
            if (WorldLayout.Of(plot.SceneId) is { } layout)
            {
                chunkX = layout.X;
                chunkY = layout.Y;
                // WorldStreamer places streamed scenes at their world-map cell offset.
                // Persisted plot coordinates remain local to their source scene.
                if (world.Streamer.Active)
                    sceneOffset = world.Streamer.CellCenter(layout.X, layout.Y);
            }
            Vector3 position = localPosition + sceneOffset;
            GameObject? go = world.Objects.FirstOrDefault(o =>
                !o.Destroyed && o.GetComponent<WorldStreamEntityLink>() is { } link &&
                string.Equals(link.EntityId, entityId, StringComparison.Ordinal));

            if (go is null)
            {
                go = CreatePrimitive(world, row.PrefabId, position);
                go.Name = "Plot Object - " + row.ObjectId;
                go.Folder = "WorldPlots/" + plot.SceneId + "/" + plot.PlotId;
                go.AddComponent(new WorldStreamEntityLink
                {
                    EntityId = entityId,
                    Scene = plot.SceneId,
                    Kind = "plot_object",
                    Archetype = row.PrefabId,
                    ChunkX = chunkX,
                    ChunkY = chunkY,
                    OwnerIdentity = row.Owner.ToString(),
                    IsLocalPlayer = false,
                    LoadedFromDatabase = true
                });
            }

            go.Transform.Position = position;
            go.Transform.EulerAngles = new Vector3(row.RotX, row.RotY, row.RotZ);
            go.Transform.Scale = new Vector3(row.ScaleX, row.ScaleY, row.ScaleZ);
            MarkAsRuntimeChunkObject(go, plot.SceneId);

            if (go.GetComponent<WorldStreamEntityLink>() is { } entityLink)
            {
                entityLink.Scene = plot.SceneId;
                entityLink.Kind = "plot_object";
                entityLink.Archetype = row.PrefabId;
                entityLink.OwnerIdentity = row.Owner.ToString();
                entityLink.LoadedFromDatabase = true;
                entityLink.ChunkX = chunkX;
                entityLink.ChunkY = chunkY;
            }

            RenderedRevisions[entityId] = row.Revision;
        }

        // Remove only plot-owned native objects whose rows disappeared from the
        // loaded-scene cache. Player avatars, monsters, editor objects and other
        // WorldStream entities are never touched.
        foreach (GameObject go in world.Objects.ToList())
        {
            if (go.Destroyed)
                continue;

            WorldStreamEntityLink? link = go.GetComponent<WorldStreamEntityLink>();
            if (link is null || !string.Equals(link.Kind, "plot_object", StringComparison.Ordinal))
                continue;
            if (!visibleEntityIds.Contains(link.EntityId))
            {
                world.Destroy(go);
                RenderedRevisions.Remove(link.EntityId);
            }
        }
    }

    private static void MarkAsRuntimeChunkObject(GameObject go, string scene)
    {
        // SceneSerializer intentionally excludes objects with GameObject.Chunk != null,
        // because streamed/runtime scene objects must not be written into the anchor
        // scene file. Chunk has an internal setter, so use reflection rather than
        // modifying the SharpEngine API surface or serializer implementation.
        try
        {
            typeof(GameObject)
                .GetProperty("Chunk", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)?
                .SetValue(go, scene);
        }
        catch (Exception ex)
        {
            RiftWorldAdminSession.LogMessage("[WORLD PLOTS] Could not mark runtime plot object as streamed: " + ex.Message);
        }
    }

    private static GameObject CreatePrimitive(World world, string prefabId, Vector3 position)
    {
        string primitive = string.IsNullOrWhiteSpace(prefabId) ? "Cube" : prefabId.Trim();
        try
        {
            return world.CreatePrimitive(primitive, new Color(105, 175, 235, 255), position);
        }
        catch (Exception ex)
        {
            RiftWorldAdminSession.LogMessage($"[WORLD PLOTS] Primitive '{primitive}' could not be created; using Cube. {ex.Message}");
            return world.CreatePrimitive("Cube", new Color(105, 175, 235, 255), position);
        }
    }

    private static HashSet<string> GetLoadedSceneNames(World world)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // The anchor scene is not included in WorldStreamer.LoadedScenes; that
        // collection contains completed streamed chunks only.
        if (!string.IsNullOrWhiteSpace(world.Streamer.AnchorScene))
            names.Add(world.Streamer.AnchorScene);
        if (!string.IsNullOrWhiteSpace(world.Streamer.CurrentChunk))
            names.Add(world.Streamer.CurrentChunk);
        foreach (string scene in world.Streamer.LoadedScenes)
            if (!string.IsNullOrWhiteSpace(scene)) names.Add(scene);

        if (!string.IsNullOrWhiteSpace(_activeScene))
            names.Add(_activeScene);
        return names;
    }

    private static bool TryFloat(string value, out float parsed) =>
        float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed) && float.IsFinite(parsed);

    private static string F(float value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    private static string ShortIdentity(string value) =>
        string.IsNullOrWhiteSpace(value) ? "--" : value.Length <= 14 ? value : value[..7] + "..." + value[^4..];

    private static void SetError(string message)
    {
        _status = message;
        RiftWorldAdminSession.LogMessage("[WORLD PLOTS] " + message);
    }
}

