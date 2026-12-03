#nullable enable
using System;
using System.Linq;
using Raylib_cs;
using RiftWorld.Net;
using SharpEngine.Graphics3D;
using SharpEngine.Graphics3D.Editor;

namespace Game3D;

/// <summary>
/// Tabs hosted by one SharpEngine floating workspace. Existing admin, plot,
/// WorldStream and DiskShape integrations are reused; this class does not create
/// a database connection, subscription, reducer, or second plot system.
/// </summary>
public enum RiftWorldWorkspaceTab
{
    Overview,
    Player,
    Administration,
    WorldPlots,
    WorldStream,
    DiskShape,
    PlotDebugger,
    Activity,
    TownAuction // RIFTWORLD_TOWN_AUCTION_TAB_ENUM_V1
}

/// <summary>
/// The single RiftWorld control center. It hosts the existing admin-manager draw
/// callback and existing World Plots / WorldStream views inside one editor panel.
/// </summary>
public static class RiftWorldUnifiedWorkspace
{
    private const string WorkspaceTitle = "RIFTWORLD / UNIFIED CONTROL CENTER";

    private static FloatingPanel? _panel;
    private static Action<PanelBuilder>? _adminManagerDraw;
    private static global::DiskShapeJsonBridge? _diskShapeBridge;
    private static RiftWorldWorkspaceTab _activeTab = RiftWorldWorkspaceTab.Overview;

    /// <summary>Attach the DiskShape bridge that Program.cs already creates and ticks.</summary>
    public static void AttachDiskShape(global::DiskShapeJsonBridge bridge)
    {
        _diskShapeBridge = bridge ?? throw new ArgumentNullException(nameof(bridge));
    }

    /// <summary>Called by the EditorScript after the existing RiftWorld admin script registers.</summary>
    public static void Register(EditorApi editor)
    {
        if (editor is null) throw new ArgumentNullException(nameof(editor));

        CaptureAndCollapseLegacyPanels();

        _panel = editor.AddFloatingPanel(WorkspaceTitle, DrawWorkspace, width: 850f, height: 740f);
        _panel.Visible = true;
        _panel.Collapsed = false;

        editor.AddToolbarButton("RiftWorld Hub", _ => Open(RiftWorldWorkspaceTab.Overview));
        editor.AddCommand("RiftWorld / Unified Control Center", _ => Open(RiftWorldWorkspaceTab.Overview));
        editor.AddCommand("RiftWorld / Player Connection", _ => Open(RiftWorldWorkspaceTab.Player));
        editor.AddCommand("RiftWorld / Administration", _ => Open(RiftWorldWorkspaceTab.Administration));
        editor.AddCommand("RiftWorld / World Plots", _ => Open(RiftWorldWorkspaceTab.WorldPlots));
        editor.AddCommand("RiftWorld / WorldStream", _ => Open(RiftWorldWorkspaceTab.WorldStream));
        editor.AddCommand("RiftWorld / DiskShape", _ => Open(RiftWorldWorkspaceTab.DiskShape));
        editor.AddCommand("RiftWorld / Plot Physical Debugger", _ => Open(RiftWorldWorkspaceTab.PlotDebugger));
        editor.AddCommand("RiftWorld / Town Auction House", _ => Open(RiftWorldWorkspaceTab.TownAuction)); // RIFTWORLD_TOWN_AUCTION_COMMAND_V1
        editor.AddShortcut(KeyboardKey.F8, _ => Open(RiftWorldWorkspaceTab.Overview), name: "Open RiftWorld Unified Workspace");

        editor.Say("RiftWorld Unified Control Center registered. All modules are available from one panel (F8).");
    }

    public static void Open(RiftWorldWorkspaceTab tab = RiftWorldWorkspaceTab.Overview)
    {
        _activeTab = tab;
        if (_panel is null) return;
        _panel.Visible = true;
        _panel.Collapsed = false;
    }

    public static void OpenWorldPlots() => Open(RiftWorldWorkspaceTab.WorldPlots);

    private static void CaptureAndCollapseLegacyPanels()
    {
        // Preserve the existing manager's full set of controls by retaining its draw callback.
        foreach (PanelItem item in EditorExtensions.Items.OfType<PanelItem>())
        {
            if (item.Title.Contains("RIFTWORLD ONLINE", StringComparison.OrdinalIgnoreCase))
            {
                _adminManagerDraw ??= item.Draw;
                item.Collapsed = true;
            }
            else if (item.Title.Contains("RIFTWORLD PLOTS", StringComparison.OrdinalIgnoreCase))
            {
                item.Collapsed = true;
            }
        }

        // The old World Plots floating window is replaced by the World Plots tab below.
        foreach (FloatingPanel item in EditorExtensions.Items.OfType<FloatingPanel>())
        {
            if (item.Title.Contains("WORLD PLOTS", StringComparison.OrdinalIgnoreCase))
            {
                item.Visible = false;
                item.SaveLayout();
            }
        }

        // Keep the original component inspector registered as a fallback, but collapsed.
        foreach (ObjectInspector item in EditorExtensions.Items.OfType<ObjectInspector>())
        {
            if (item.Title.Contains("RiftWorldAdminComponent", StringComparison.OrdinalIgnoreCase))
                item.Collapsed = true;
        }
    }

    private static void DrawWorkspace(PanelBuilder ui)
    {
        DrawConnectionStrip(ui);
        ui.Separator();

        int selected = ui.Buttons("OVERVIEW", "PLAYER", "ADMIN", "WORLD PLOTS");
        if (selected >= 0) _activeTab = (RiftWorldWorkspaceTab)selected;

        selected = ui.Buttons("WORLDSTREAM", "DISKSHAPE", "PLOT DEBUGGER", "ACTIVITY");
        if (selected >= 0) _activeTab = (RiftWorldWorkspaceTab)(selected + 4);
        selected = ui.Buttons("TOWN AUCTION HOUSE");
        if (selected >= 0) _activeTab = RiftWorldWorkspaceTab.TownAuction;
        selected = ui.Buttons("TOWN AUCTION HOUSE");
        if (selected >= 0) _activeTab = RiftWorldWorkspaceTab.TownAuction;

        ui.Separator();
        switch (_activeTab)
        {
            case RiftWorldWorkspaceTab.Overview:
                DrawOverview(ui);
                break;
            case RiftWorldWorkspaceTab.Player:
                DrawPlayer(ui);
                break;
            case RiftWorldWorkspaceTab.Administration:
                DrawAdministration(ui);
                break;
            case RiftWorldWorkspaceTab.WorldPlots:
                WorldPlotsGame3DIntegration.DrawPanel(ui);
                break;
            case RiftWorldWorkspaceTab.WorldStream:
                DrawWorldStream(ui);
                break;
            case RiftWorldWorkspaceTab.DiskShape:
                DrawDiskShape(ui);
                break;
            case RiftWorldWorkspaceTab.PlotDebugger:
                WorldPlotsGame3DIntegration.DrawDebuggerPanel(ui);
                break;
            case RiftWorldWorkspaceTab.Activity:
                DrawActivity(ui);
                break;
            case RiftWorldWorkspaceTab.TownAuction:
                RiftWorldTownAuctionClient.DrawPanel(ui);
                break;
            case RiftWorldWorkspaceTab.TownAuction:
                RiftWorldTownAuctionClient.DrawPanel(ui);
                break;
            default:
                ui.Dim("Select a RiftWorld workspace tab.");
                break;
        }
    }

    private static void DrawConnectionStrip(PanelBuilder ui)
    {
        NetClient? player = NetClient.Current;
        string playerState = player is null ? "NOT STARTED" : player.Status;
        ui.Heading("RIFTWORLD  /  ONE CONTROL CENTER");
        ui.Label("SCENE  " + SceneManager.CurrentName);
        ui.Label("PLAYER CONNECTION  " + playerState);
        ui.Label("ADMIN CONNECTION  " + RiftWorldAdminSession.StatusText);
        ui.Label("WORLDSTREAM  " + (player?.WorldStreamStatus ?? "WAITING FOR PLAYER CONNECTION"));

        if (!string.IsNullOrWhiteSpace(RiftWorldAdminSession.LastError))
            ui.Dim("ADMIN ERROR  " + RiftWorldAdminSession.LastError);
    }

    private static void DrawOverview(PanelBuilder ui)
    {
        NetClient? player = NetClient.Current;
        ui.Heading("CONNECTION HUB");
        ui.Label("PLAYER  " + (player?.Ready == true ? "ONLINE / SUBSCRIBED" : player?.Status ?? "NOT STARTED"));
        ui.Label("PLAYER IDENTITY  " + ShortIdentity(player?.Identity ?? ""));
        ui.Label("ADMIN  " + RiftWorldAdminSession.StatusText);
        ui.Label("ADMIN IDENTITY  " + ShortIdentity(RiftWorldAdminSession.Identity));
        ui.Label("ADMIN AUTHORIZATION  " + (RiftWorldAdminSession.CanAdmin ? "AUTHORIZED" : "READ-ONLY / WAITING"));

        ui.Separator();
        ui.Heading("LIVE WORLD SERVICES");
        ui.Label("SCENE  " + SceneManager.CurrentName);
        ui.Label("WORLDSTREAM STATUS  " + (player?.WorldStreamStatus ?? "NOT AVAILABLE"));
        ui.Label("REMOTE PLAYERS  " + (player?.WorldStreamRemotePlayers.ToString() ?? "0"));
        ui.Label("WORLDSTREAM LAST SYNC  " + (player?.WorldStreamLastSync ?? "Never"));
        ui.Label("DISKSHAPE ROWS  " + (_diskShapeBridge?.Snapshot.Count.ToString() ?? "BRIDGE NOT ATTACHED"));

        if (RiftWorldAdminSession.IsSubscribed)
        {
            ui.Separator();
            ui.Heading("DATABASE COUNTERS");
            ui.Label("PLAYERS  " + RiftWorldAdminSession.Players.Count);
            ui.Label("MONSTERS  " + RiftWorldAdminSession.Monsters.Count);
            ui.Label("RIFTS  " + RiftWorldAdminSession.Rifts.Count);
            ui.Label("ABILITIES  " + RiftWorldAdminSession.Abilities.Count);
            ui.Label("INVENTORY ROWS  " + RiftWorldAdminSession.Inventory.Count);
            ui.Label("WORLD EVENTS  " + RiftWorldAdminSession.MmoEvents.Count);
        }
        else
        {
            ui.Dim("Database counters appear after the shared admin connection has subscribed.");
        }

        ui.Separator();
        int action = ui.Buttons("OPEN PLAYER", "OPEN ADMIN", "OPEN WORLD PLOTS");
        if (action == 0) Open(RiftWorldWorkspaceTab.Player);
        if (action == 1) Open(RiftWorldWorkspaceTab.Administration);
        if (action == 2) Open(RiftWorldWorkspaceTab.WorldPlots);
    }

    private static void DrawPlayer(PanelBuilder ui)
    {
        NetClient? player = NetClient.Current;
        ui.Heading("PLAYER SESSION  /  INDEPENDENT IDENTITY");
        if (player is null)
        {
            ui.Dim("The existing NetClient has not been constructed yet.");
            return;
        }

        ui.Label("STATUS  " + player.Status);
        ui.Label("READY  " + (player.Ready ? "YES" : "NO"));
        ui.Label("PROFILE  " + NetClient.Profile);
        ui.Label("PLAYER NAME  " + NetClient.PlayerName);
        ui.Label("IDENTITY  " + ShortIdentity(player.Identity));
        ui.Label("WORLD ENTITY ID  " + player.WorldStreamPlayerEntityId);
        ui.Separator();
        ui.Heading("PLAYER WORLD PRESENCE");
        ui.Label("WORLDSTREAM  " + player.WorldStreamStatus);
        ui.Label("REMOTE PLAYERS  " + player.WorldStreamRemotePlayers);
        ui.Label("LAST SYNC  " + player.WorldStreamLastSync);
        ui.Dim("Player login and gameplay keep their own NetClient connection and token. They are not merged with the administrator identity.");
    }

    private static void DrawAdministration(PanelBuilder ui)
    {
        ui.Heading("EXISTING RIFTWORLD ADMIN MANAGER");
        ui.Dim("This is the original manager and its existing controls, rendered inside the unified workspace.");
        if (_adminManagerDraw is null)
        {
            ui.Dim("The original RiftWorld admin panel was not found. Reload Editor Scripts after confirming the editor assembly is registered.");
            return;
        }

        _adminManagerDraw(ui);
    }

    private static void DrawWorldStream(PanelBuilder ui)
    {
        NetClient? player = NetClient.Current;
        ui.Heading("WORLDSTREAM  /  MULTIPLAYER PRESENCE");
        ui.Label("PLAYER CONNECTION  " + (player?.Status ?? "NOT STARTED"));
        ui.Label("WORLDSTREAM STATUS  " + (player?.WorldStreamStatus ?? "NOT AVAILABLE"));
        ui.Label("REMOTE PLAYERS  " + (player?.WorldStreamRemotePlayers.ToString() ?? "0"));
        ui.Label("LAST SYNC  " + (player?.WorldStreamLastSync ?? "Never"));
        ui.Separator();

        if (!EditorExtensions.DrawAdminManagerPage("WORLDSTREAM", ui))
            ui.Dim("The existing WorldStream admin page is not registered. The player presence status above remains available.");
    }

    private static void DrawDiskShape(PanelBuilder ui)
    {
        ui.Heading("DISKSHAPE  /  JSON ↔ SPACETIMEDB");
        if (_diskShapeBridge is null)
        {
            ui.Dim("DiskShapeJsonBridge has not been attached by Program.cs.");
            return;
        }

        var snapshot = _diskShapeBridge.Snapshot;
        ui.Label("DATABASE ROWS IN BRIDGE SNAPSHOT  " + snapshot.Count);
        ui.Dim("The existing DiskShapeJsonBridge continues its one-second synchronization using the shared Game3D admin connection.");
        ui.Dim("Local JSON creates/updates are upserted; linked JSON deletions are handled by the bridge's existing grace period.");

        ui.Separator();
        ui.Heading("SUBSCRIBED DISKSHAPE ROWS");
        if (snapshot.Count == 0)
        {
            ui.Dim("No DiskShape rows are currently in the bridge snapshot, or the first synchronization has not completed.");
            return;
        }

        foreach (global::DiskShapeSnapshot shape in snapshot.Take(20))
        {
            string dimensions = shape.Kind switch
            {
                "circle" => "radius=" + (shape.Radius?.ToString() ?? "?"),
                "rectangle" => "width=" + (shape.Width?.ToString() ?? "?") + " height=" + (shape.Height?.ToString() ?? "?"),
                _ => "data=" + shape.RawData
            };
            ui.Label("#" + shape.Id + "  " + shape.Kind + "  " + dimensions);
        }

        if (snapshot.Count > 20)
            ui.Dim("Showing 20 of " + snapshot.Count + " rows.");
    }

    private static void DrawActivity(PanelBuilder ui)
    {
        ui.Heading("LIVE RIFTWORLD ACTIVITY");
        foreach (string line in RiftWorldAdminSession.RecentLogs(16))
            ui.Dim(line);

        ui.Separator();
        if (ui.Button("PRINT FULL DATABASE DASHBOARD"))
            RiftWorldAdminSession.PrintDashboard();
        if (ui.Button("RETRY SHARED ADMIN CONNECTION"))
            RiftWorldAdminSession.RetryConnection();
    }

    private static string ShortIdentity(string identity)
    {
        if (string.IsNullOrWhiteSpace(identity)) return "NOT ASSIGNED";
        string value = identity.Trim();
        return value.Length <= 18 ? value : value[..10] + "..." + value[^6..];
    }
}

/// <summary>Registers the unified workspace through SharpEngine's existing EditorScript lifecycle.</summary>
public sealed class RiftWorldUnifiedWorkspaceEditorScript : EditorScript
{
    public override void OnRegister(EditorApi editor) => RiftWorldUnifiedWorkspace.Register(editor);
}
