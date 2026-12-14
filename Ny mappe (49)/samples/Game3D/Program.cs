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
var connectionHub = new RiftWorldConnectionHub(net, message => Console.WriteLine(message));
connectionHub.Connect();
world.Render3D += (renderWorld, camera) => global::Game3D.WorldPlotPhysicalDebuggerOverlay.Draw3D(renderWorld, net, camera);
// RIFTWORLD_PLOT_OWNER_PHYSICAL_DEBUG_RENDER_HOOK_V1
world.Render3D += (renderWorld, camera) => global::Game3D.WorldPlotGatePhysicalDebugger.Draw3D(renderWorld);
var ui = new GameUi();
var worldStream = new WorldStreamMultiplayerBridge();
// RIFTWORLD_GAME3D_FULL_PLAYER_AI_BOTS_PROGRAM_V1
var riftWorldAiBotRuntime = new RiftWorldAiBotRuntime();
// RIFTWORLD_3D_MOVEMENT_SYNC_HOOK_V1
float riftWorldMovementOffsetX = 0f;
float riftWorldMovementOffsetY = 0f;
float riftWorldLastSentX = 0f;
float riftWorldLastSentY = 0f;
long riftWorldLastMovementSend = 0;
bool riftWorldMovementAnchorReady = false;

// One connection hub drives player, admin, plots, gate admission and DiskShape.
// The hub attaches services when NetClient authenticates and owns the sole frame pump.
var riftWorldAdminTickObject = world.GetSceneObject();
var existingRiftWorldAdminDriver = riftWorldAdminTickObject.Components.OfType<RiftWorldAdminFrameDriver>().FirstOrDefault();
if (existingRiftWorldAdminDriver is null)
    riftWorldAdminTickObject.AddComponent(new RiftWorldAdminFrameDriver(connectionHub.Tick));
else
    existingRiftWorldAdminDriver.SetTick(connectionHub.Tick);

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
    connectionHub.Dispose();
}
return 0;

void DrawHud(World w)
{
    // RiftWorldConnectionHub pumps the sole SpacetimeDB connection in edit and play mode.
    worldStream.Tick(w, net, SceneManager.CurrentName);
    if (player && net.Ready && net.Conn is not null)
        WorldPlotsGame3DIntegration.TickPlayerWorld(w, net.Conn, SceneManager.CurrentName); // RIFTWORLD_TOWN_ECONOMY_PLAYER_WORLD_TICK_V1

    ui.Frame(net);
    riftWorldAiBotRuntime.Tick(w, net, SceneManager.CurrentName); // RIFTWORLD_GAME3D_FULL_PLAYER_AI_BOTS_PROGRAM_V1
    SyncRiftWorld3DMovement();
    global::Game3D.WorldPlotMultiplayerProbe.Draw(net);
    global::Game3D.WorldPlotPhysicalDebuggerOverlay.DrawOverlay();

    RiftWorldAdminHud.Draw(w);
    // RIFTWORLD_PLOT_OWNER_WORKSPACE_UI_HOOK_V1
    global::Game3D.RiftWorldPlotOwnerWorkspace.Draw(net, w);
    if (global::Game3D.RiftWorldPlotOwnerWorkspace.IsOpen) return;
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
// RIFTWORLD_3D_MOVEMENT_SYNC_HOOK_V1
void SyncRiftWorld3DMovement()
{
    var controllerType = SharpEngine.Graphics3D.Scripting.ScriptManager.Types
        .FirstOrDefault(t => t.Name == "PlayerController");
    var inputProperty = controllerType?.GetProperty("RiftWorldInputEnabled",
        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
    var positionProperty = controllerType?.GetProperty("RiftWorldNetworkPosition",
        System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);

    if (!player || !net.Ready || net.Conn is null || controllerType is null || inputProperty is null || positionProperty is null)
    {
        inputProperty?.SetValue(null, false);
        riftWorldMovementAnchorReady = false;
        return;
    }

    var me = net.Me();
    if (me is null)
    {
        inputProperty.SetValue(null, false);
        riftWorldMovementAnchorReady = false;
        return;
    }

    inputProperty.SetValue(null, !ui.BlocksWorldMovement);
    if (ui.BlocksWorldMovement)
        return;

    if (positionProperty.GetValue(null) is not System.Numerics.Vector3 localPosition)
        return;

    // Anchor the 3D character to the authenticated server coordinates once per session.
    // SharpEngine forward at yaw zero is -Z, therefore server Y maps to -local Z.
    if (!riftWorldMovementAnchorReady)
    {
        riftWorldMovementOffsetX = Convert.ToSingle(me.X, System.Globalization.CultureInfo.InvariantCulture) - localPosition.X;
        riftWorldMovementOffsetY = Convert.ToSingle(me.Y, System.Globalization.CultureInfo.InvariantCulture) + localPosition.Z;
        riftWorldLastSentX = Convert.ToSingle(me.X, System.Globalization.CultureInfo.InvariantCulture);
        riftWorldLastSentY = Convert.ToSingle(me.Y, System.Globalization.CultureInfo.InvariantCulture);
        riftWorldMovementAnchorReady = true;
        return;
    }

    float serverX = localPosition.X + riftWorldMovementOffsetX;
    float serverY = -localPosition.Z + riftWorldMovementOffsetY;
    float dx = serverX - riftWorldLastSentX;
    float dy = serverY - riftWorldLastSentY;
    if ((dx * dx) + (dy * dy) < 0.20f * 0.20f)
        return;

    long now = Environment.TickCount64;
    if (now - riftWorldLastMovementSend < 120)
        return;

    // Invoke the existing MoveTo API using its declared numeric parameter types.
    // This avoids introducing another connection or a second movement reducer.
    var moveTo = net.GetType().GetMethods(
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)
        .FirstOrDefault(m => m.Name == "MoveTo" && m.GetParameters().Length == 2);
    if (moveTo is null)
        return;

    try
    {
        var parameters = moveTo.GetParameters();
        var targetX = Convert.ChangeType(serverX,
            Nullable.GetUnderlyingType(parameters[0].ParameterType) ?? parameters[0].ParameterType,
            System.Globalization.CultureInfo.InvariantCulture);
        var targetY = Convert.ChangeType(serverY,
            Nullable.GetUnderlyingType(parameters[1].ParameterType) ?? parameters[1].ParameterType,
            System.Globalization.CultureInfo.InvariantCulture);
        moveTo.Invoke(net, new[] { targetX, targetY });
        riftWorldLastSentX = serverX;
        riftWorldLastSentY = serverY;
        riftWorldLastMovementSend = now;
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine("[RIFTWORLD 3D MOVEMENT SYNC] MoveTo failed: " + ex.GetBaseException().Message);
    }
}



