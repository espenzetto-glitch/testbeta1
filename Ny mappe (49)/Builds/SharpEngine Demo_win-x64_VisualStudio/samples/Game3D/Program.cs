// Standalone 3D client with RiftWorld, SpacetimeDB and in-game administration integrations.
//   dotnet run --project samples\Game3D
// Run from the editor: Build Settings... > Build And Run produces a stand-alone player of this game.
using Game3D;
using Raylib_cs;
using RiftWorld.Net;
using SharpEngine.Graphics3D;
using Rl = Raylib_cs.Raylib;
RiftWorldAdminSession.UseSharedConnectionMode();

 // GAME3D CLIENT PROFILE ARGUMENTS
string clientProfile = "default";

for (int i = 0; i < args.Length; i++)
{
    string arg = args[i];

    if (arg.Equals("--client", StringComparison.OrdinalIgnoreCase) ||
        arg.Equals("--client-profile", StringComparison.OrdinalIgnoreCase))
    {
        if (i + 1 >= args.Length)
        {
            Console.Error.WriteLine("Missing client profile. Example: --client 1");
            return 2;
        }

        clientProfile = args[++i].Trim();
    }
    else if (arg.StartsWith("--client=", StringComparison.OrdinalIgnoreCase))
    {
        clientProfile = arg.Substring("--client=".Length).Trim();
    }
    else if (arg.StartsWith("--client-profile=", StringComparison.OrdinalIgnoreCase))
    {
        clientProfile = arg.Substring("--client-profile=".Length).Trim();
    }
}

if (clientProfile.Length == 0 ||
    clientProfile.Length > 32 ||
    clientProfile.Any(c => !(char.IsLetterOrDigit(c) || c == '-' || c == '_')))
{
    Console.Error.WriteLine("Invalid client profile. Use letters, numbers, - or _, up to 32 characters.");
    return 2;
}

Environment.SetEnvironmentVariable("RIFTWORLD_PROFILE", clientProfile);
Console.WriteLine("[GAME3D CLIENT] Profile: " + clientProfile);
var world = new World();
bool player = GameProject.IsPlayer || args.Any(a => string.Equals(a, "--player", StringComparison.OrdinalIgnoreCase));

if (player)
{
    if (!SceneManager.LoadFirst(world))
    {
        Console.Error.WriteLine("This build contains no scenes.");
        return 1;
    }
}
else
{
    global::Game3D.SampleScenes.EnsureExist();
    var first = SceneManager.AvailableScenes().Contains("MainScene") ? "MainScene" : SceneManager.AvailableScenes().FirstOrDefault();
    if (first is null) SceneManager.CreateEmpty(world, "NewScene");
    else SceneManager.Open(world, first);
}

var cfg = SceneManager.Config;
string title = player ? cfg.ProductName : "SharpEngine 3D (OpenGL) - editor";
// MULTI-CLIENT WINDOW TITLE
if (!string.Equals(clientProfile, "default", StringComparison.OrdinalIgnoreCase))
    title += " [Client " + clientProfile + "]";

int width = player ? cfg.WindowWidth : 1280;
int height = player ? cfg.WindowHeight : 720;

var net = new NetClient();
net.Connect();
world.Render3D += (renderWorld, camera) => global::Game3D.WorldPlotPhysicalDebuggerOverlay.Draw3D(renderWorld, net, camera);
var ui = new GameUi();
var worldStream = new WorldStreamMultiplayerBridge();

var riftWorldAdminHost = new RiftWorldAdminGameHost();
riftWorldAdminHost.Connect();
var diskShapeJsonBridge = new DiskShapeJsonBridge(
    riftWorldAdminHost,
    @"E:\Ny mappe (65)\Ny mappe\DiskShapeJson",
    message => Console.WriteLine(message));
RiftWorldUnifiedWorkspace.AttachDiskShape(diskShapeJsonBridge);

// This hidden scene object drives DbConnection.FrameTick once per engine frame, even in edit mode.
var riftWorldAdminTickObject = world.GetSceneObject();
if (!riftWorldAdminTickObject.Components.OfType<RiftWorldAdminFrameDriver>().Any())
    riftWorldAdminTickObject.AddComponent(new RiftWorldAdminFrameDriver(() => { riftWorldAdminHost.Tick(); diskShapeJsonBridge.Tick(); }));

// Compile Scripts/*.cs and expose the admin controls on a selectable hierarchy object.
var riftWorldAdminScriptType = SharpEngine.Graphics3D.Scripting.ScriptManager.Types
    .FirstOrDefault(t => t.Name == "RiftWorldAdminComponent");
if (riftWorldAdminScriptType is not null)
{
    var riftWorldAdminObject = world.Instantiate("RiftWorld Admin");
    riftWorldAdminObject.AddComponent(riftWorldAdminScriptType);
    Console.WriteLine("[RIFTWORLD ADMIN] Admin component attached. Select 'RiftWorld Admin' in the Hierarchy to edit its Inspector properties.");
}
else
{
    Console.Error.WriteLine("[RIFTWORLD ADMIN] RiftWorldAdminComponent was not found in compiled Scripts. Check ScriptManager diagnostics and Game3D/Scripts.");
}

try
{
    SharpEngine.Graphics3D.Editor.EditorExtensions.RegisterAssembly(typeof(RiftWorldUnifiedWorkspaceEditorScript).Assembly);
    App3D.Run(title, width, height, world, DrawHud, editor: !player);
}
finally
{
    riftWorldAdminHost.Dispose();
}
return 0;

void DrawHud(World w)
{
    net.Tick();   // pumps SpacetimeDB callbacks on the game thread
    worldStream.Tick(w, net, SceneManager.CurrentName);
    if (player && net.Ready && net.Conn is not null)
        WorldPlotsGame3DIntegration.TickPlayerWorld(w, net.Conn, SceneManager.CurrentName); // RIFTWORLD_TOWN_ECONOMY_PLAYER_WORLD_TICK_V1

    ui.Frame(net);
    global::Game3D.WorldPlotMultiplayerProbe.Draw(net);
    global::Game3D.WorldPlotPhysicalDebuggerOverlay.DrawOverlay();

    RiftWorldAdminHud.Draw(w);
    if (SharpEngine.Graphics3D.Editor.AdminEditor.Visible) return; // the editor has its own panels

    var scenes = SceneManager.BuildScenes;
    int index = SceneManager.CurrentBuildIndex;
    string where = index >= 0 ? $"{SceneManager.CurrentName} ({index + 1}/{scenes.Count})" : SceneManager.CurrentName;

    Rl.DrawFPS(10, 10);
    Rl.DrawText($"Scene: {where}", 10, 34, 20, Color.White);
    Rl.DrawText($"objects: {w.Objects.Count}   triangles: {w.TrianglesDrawn:N0}", 10, 58, 20, Color.White);
    Rl.DrawText($"Server: {net.Status}", 10, 82, 20, Color.Yellow);
    RiftWorldTownAuctionClient.DrawPlayerHud(net); // RIFTWORLD_TOWN_AUCTION_PLAYER_HUD_V1
}


