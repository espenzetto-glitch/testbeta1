<<<<<<< Updated upstream
// Standalone 3D client connected to SpacetimeDB, with the in-game RiftWorld UI.
=======
﻿// Standalone 3D client (no server needed).
//   dotnet run --project samples\Game3D
// Run from the editor: Build Settings... > Build And Run produces a stand-alone player of this game.
>>>>>>> Stashed changes
using Game3D;
using Raylib_cs;
using RiftWorld.Net;
using SharpEngine.Graphics3D;
using Rl = Raylib_cs.Raylib;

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
    SampleScenes.EnsureExist();
    var first = SceneManager.AvailableScenes().Contains("MainScene") ? "MainScene" : SceneManager.AvailableScenes().FirstOrDefault();
    if (first is null) SceneManager.CreateEmpty(world, "NewScene");
    else SceneManager.Open(world, first);
}

var cfg = SceneManager.Config;
string title = player ? cfg.ProductName : "SharpEngine 3D (OpenGL) - editor";
int width = player ? cfg.WindowWidth : 1280;
int height = player ? cfg.WindowHeight : 720;

<<<<<<< Updated upstream
var net = new NetClient();
net.Connect();
var ui = new GameUi();
var worldStream = new WorldStreamMultiplayerBridge();

App3D.Run(title, width, height, world, DrawHud, editor: !player);
=======
var riftWorldAdminHost = new RiftWorldAdminGameHost();
riftWorldAdminHost.Connect();
var diskShapeJsonBridge = new DiskShapeJsonBridge(
    riftWorldAdminHost,
    @"E:\Ny mappe (65)\Ny mappe\DiskShapeJson",
    message => Console.WriteLine(message));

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
    App3D.Run(title, width, height, world, DrawHud, editor: !player);
}
finally
{
    riftWorldAdminHost.Dispose();
}
>>>>>>> Stashed changes
return 0;

void DrawHud(World w)
{
<<<<<<< Updated upstream
    net.Tick();   // pumps SpacetimeDB callbacks on the game thread
    worldStream.Tick(w, net, SceneManager.CurrentName);

    ui.Frame(net);

=======
    RiftWorldAdminHud.Draw(w);
>>>>>>> Stashed changes
    if (SharpEngine.Graphics3D.Editor.AdminEditor.Visible) return; // the editor has its own panels

    var scenes = SceneManager.BuildScenes;
    int index = SceneManager.CurrentBuildIndex;
    string where = index >= 0 ? $"{SceneManager.CurrentName} ({index + 1}/{scenes.Count})" : SceneManager.CurrentName;

    Rl.DrawFPS(10, 10);
    Rl.DrawText($"Scene: {where}", 10, 34, 20, Color.White);
    Rl.DrawText($"objects: {w.Objects.Count}   triangles: {w.TrianglesDrawn:N0}", 10, 58, 20, Color.White);
    Rl.DrawText($"Server: {net.Status}", 10, 82, 20, Color.Yellow);
}

<<<<<<< Updated upstream
=======


>>>>>>> Stashed changes
