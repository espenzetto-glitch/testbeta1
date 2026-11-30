// Standalone 3D client connected to SpacetimeDB, with the in-game RiftWorld UI.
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

var net = new NetClient();
net.Connect();
var ui = new GameUi();
var worldStream = new WorldStreamMultiplayerBridge();

App3D.Run(title, width, height, world, DrawHud, editor: !player);
return 0;

void DrawHud(World w)
{
    net.Tick();   // pumps SpacetimeDB callbacks on the game thread
    worldStream.Tick(w, net, SceneManager.CurrentName);

    ui.Frame(net);

    if (SharpEngine.Graphics3D.Editor.AdminEditor.Visible) return; // the editor has its own panels

    var scenes = SceneManager.BuildScenes;
    int index = SceneManager.CurrentBuildIndex;
    string where = index >= 0 ? $"{SceneManager.CurrentName} ({index + 1}/{scenes.Count})" : SceneManager.CurrentName;

    Rl.DrawFPS(10, 10);
    Rl.DrawText($"Scene: {where}", 10, 34, 20, Color.White);
    Rl.DrawText($"objects: {w.Objects.Count}   triangles: {w.TrianglesDrawn:N0}", 10, 58, 20, Color.White);
    Rl.DrawText($"Server: {net.Status}", 10, 82, 20, Color.Yellow);
}

