using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Raylib_cs;
using RiftWorld.Net;
using SpacetimeDB;
using SpacetimeDB.Types;
using Rl = Raylib_cs.Raylib;

namespace Game3D;

/// <summary>
/// Read-only multiplayer verification for the existing WorldPlot SpacetimeDB tables.
/// Each local client profile writes a small snapshot under %AppData%/RiftWorld/MultiplayerProbe.
/// No reducer, table, subscription, or database connection is created by this class.
/// </summary>
public static class WorldPlotMultiplayerProbe
{
    private sealed class PlotRow
    {
        public string PlotId { get; set; } = "";
        public string SceneId { get; set; } = "";
        public string Owner { get; set; } = "";
        public bool Owned { get; set; }
        public bool IsForSale { get; set; }
        public bool IsLocked { get; set; }
        public string Price { get; set; } = "";
        public string Revision { get; set; } = "";
        public string Bounds { get; set; } = "";
    }

    private sealed class ObjectRow
    {
        public string PlotId { get; set; } = "";
        public string ObjectId { get; set; } = "";
        public string PrefabId { get; set; } = "";
        public string Position { get; set; } = "";
        public string Rotation { get; set; } = "";
        public string Scale { get; set; } = "";
        public string JsonData { get; set; } = "";
        public string Revision { get; set; } = "";
    }

    private sealed class ClientSnapshot
    {
        public string Profile { get; set; } = "";
        public string Identity { get; set; } = "";
        public DateTimeOffset UpdatedUtc { get; set; }
        public int PlayerRows { get; set; }
        public int WorldStreamRemotePlayers { get; set; }
        public PlotRow[] Plots { get; set; } = Array.Empty<PlotRow>();
        public ObjectRow[] Objects { get; set; } = Array.Empty<ObjectRow>();
        public string Signature { get; set; } = "";
    }

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };
    private static readonly Color PanelColor = new(10, 14, 28, 242);
    private static readonly Color HeaderColor = new(34, 42, 68, 255);
    private static readonly Color Gold = new(230, 190, 95, 255);
    private static readonly Color Green = new(90, 210, 120, 255);
    private static readonly Color Red = new(235, 90, 90, 255);
    private static readonly Color White = new(232, 236, 245, 255);
    private static readonly Color Dim = new(150, 160, 180, 255);

    private static bool _visible;
    private static DateTime _nextCaptureUtc = DateTime.MinValue;
    private static ClientSnapshot? _current;
    private static string _captureError = "";

    // WORLD_PLOT_MULTIPLAYER_PROBE_LAYOUT_UI_V1
    // The diagnostics window uses the same F9 move/resize edit mode and C visibility toggle
    // as the physical WorldPlot debugger. F8 remains its dedicated open/close shortcut.
    private const float PanelBaseWidth = 690f;
    private const float PanelBaseHeight = 610f;
    private static bool _layoutLoaded;
    private static bool _layoutEdit;
    private static bool _draggingPanel;
    private static bool _resizingPanel;
    private static System.Numerics.Vector2 _dragOffset;
    private static System.Numerics.Vector2 _resizeStartMouse;
    private static float _resizeStartScale = 0.9f;
    private static float _panelX = 560f;
    private static float _panelY = 84f;
    private static float _panelScale = 0.9f;

    private static string LayoutPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "RiftWorld", "multiplayer-probe-ui-" + NetClient.Profile + ".txt");

    private static string ProbeDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "RiftWorld", "MultiplayerProbe");

    public static void Draw(NetClient net)
    {
        LoadLayoutOnce();

        if (Rl.IsKeyPressed(KeyboardKey.F8))
        {
            _visible = !_visible;
            SaveLayout();
        }

        // F9 is shared with the GameUi and physical debugger layout editors.
        if (Rl.IsKeyPressed(KeyboardKey.F9))
            _layoutEdit = !_layoutEdit;

        // C hides/shows this diagnostics window without changing F8's open/close behavior.
        if (Rl.IsKeyPressed(KeyboardKey.C))
        {
            _visible = !_visible;
            SaveLayout();
        }

        if (DateTime.UtcNow >= _nextCaptureUtc)
        {
            _nextCaptureUtc = DateTime.UtcNow.AddSeconds(1);
            Capture(net);
        }

        if (_visible)
        {
            if (_layoutEdit)
                HandlePanelLayoutInput();
            DrawPanel(net);
        }
    }

    private static void LoadLayoutOnce()
    {
        if (_layoutLoaded)
            return;
        _layoutLoaded = true;

        try
        {
            if (!File.Exists(LayoutPath))
            {
                ClampPanelToScreen();
                return;
            }

            string[] values = File.ReadAllText(LayoutPath).Split('|');
            if (values.Length >= 3 &&
                float.TryParse(values[0], NumberStyles.Float, CultureInfo.InvariantCulture, out float x) &&
                float.TryParse(values[1], NumberStyles.Float, CultureInfo.InvariantCulture, out float y) &&
                float.TryParse(values[2], NumberStyles.Float, CultureInfo.InvariantCulture, out float scale) &&
                float.IsFinite(x) && float.IsFinite(y) && float.IsFinite(scale))
            {
                _panelX = x;
                _panelY = y;
                _panelScale = Math.Clamp(scale, 0.55f, 1.35f);
            }

            if (values.Length >= 4 && bool.TryParse(values[3], out bool visible))
                _visible = visible;
        }
        catch (Exception ex)
        {
            _captureError = "Could not load diagnostics layout: " + ex.Message;
        }

        ClampPanelToScreen();
    }

    private static void SaveLayout()
    {
        try
        {
            string? directory = Path.GetDirectoryName(LayoutPath);
            if (!string.IsNullOrWhiteSpace(directory))
                Directory.CreateDirectory(directory);

            string data = string.Join("|",
                _panelX.ToString("0.###", CultureInfo.InvariantCulture),
                _panelY.ToString("0.###", CultureInfo.InvariantCulture),
                _panelScale.ToString("0.###", CultureInfo.InvariantCulture),
                _visible.ToString());
            File.WriteAllText(LayoutPath, data);
        }
        catch (Exception ex)
        {
            _captureError = "Could not save diagnostics layout: " + ex.Message;
        }
    }

    private static void HandlePanelLayoutInput()
    {
        System.Numerics.Vector2 mouse = Rl.GetMousePosition();
        float panelWidth = PanelBaseWidth * _panelScale;
        float panelHeight = PanelBaseHeight * _panelScale;
        var header = new Rectangle(_panelX, _panelY, panelWidth, 34f * _panelScale);
        float handleSize = 20f * _panelScale;
        var resizeHandle = new Rectangle(
            _panelX + panelWidth - handleSize,
            _panelY + panelHeight - handleSize,
            handleSize,
            handleSize);

        if (_resizingPanel)
        {
            if (Rl.IsMouseButtonDown(MouseButton.Left))
            {
                float delta = (mouse.X - _resizeStartMouse.X) / PanelBaseWidth;
                _panelScale = Math.Clamp(_resizeStartScale + delta, 0.55f, 1.35f);
                ClampPanelToScreen();
            }
            else
            {
                _resizingPanel = false;
                SaveLayout();
            }
            return;
        }

        if (_draggingPanel)
        {
            if (Rl.IsMouseButtonDown(MouseButton.Left))
            {
                _panelX = mouse.X - _dragOffset.X;
                _panelY = mouse.Y - _dragOffset.Y;
                ClampPanelToScreen();
            }
            else
            {
                _draggingPanel = false;
                SaveLayout();
            }
            return;
        }

        if (!Rl.IsMouseButtonPressed(MouseButton.Left))
            return;

        if (Rl.CheckCollisionPointRec(mouse, resizeHandle))
        {
            _resizingPanel = true;
            _resizeStartMouse = mouse;
            _resizeStartScale = _panelScale;
        }
        else if (Rl.CheckCollisionPointRec(mouse, header))
        {
            _draggingPanel = true;
            _dragOffset = mouse - new System.Numerics.Vector2(_panelX, _panelY);
        }
    }

    private static void ClampPanelToScreen()
    {
        float screenWidth = Rl.GetScreenWidth();
        float screenHeight = Rl.GetScreenHeight();
        float maxScale = Math.Min(1.35f, Math.Min(screenWidth / PanelBaseWidth, screenHeight / PanelBaseHeight));
        _panelScale = Math.Clamp(_panelScale, 0.55f, Math.Max(0.55f, maxScale));
        float width = PanelBaseWidth * _panelScale;
        float height = PanelBaseHeight * _panelScale;
        _panelX = Math.Clamp(_panelX, 0f, Math.Max(0f, screenWidth - width));
        _panelY = Math.Clamp(_panelY, 0f, Math.Max(0f, screenHeight - height));
    }

    private static void Capture(NetClient net)
    {
        if (!net.Ready || net.Conn is null)
        {
            _current = null;
            _captureError = "Waiting for the player's existing SpacetimeDB subscription.";
            return;
        }

        try
        {
            DbConnection connection = net.Conn;
            PlotRow[] plots = connection.Db.WorldPlotParcel.Iter()
                .OrderBy(p => p.PlotId, StringComparer.Ordinal)
                .Select(p => new PlotRow
                {
                    PlotId = p.PlotId,
                    SceneId = p.SceneId,
                    Owner = p.Owned ? p.Owner.ToString() : "",
                    Owned = p.Owned,
                    IsForSale = p.IsForSale,
                    IsLocked = p.IsLocked,
                    Price = p.Price.ToString(CultureInfo.InvariantCulture),
                    Revision = p.Revision.ToString(CultureInfo.InvariantCulture),
                    Bounds = string.Join(",", F(p.MinX), F(p.MinY), F(p.MinZ), F(p.MaxX), F(p.MaxY), F(p.MaxZ))
                })
                .ToArray();

            ObjectRow[] objects = connection.Db.WorldPlotObject.Iter()
                .OrderBy(o => o.PlotId, StringComparer.Ordinal)
                .ThenBy(o => o.ObjectId, StringComparer.Ordinal)
                .Select(o => new ObjectRow
                {
                    PlotId = o.PlotId,
                    ObjectId = o.ObjectId,
                    PrefabId = o.PrefabId,
                    Position = string.Join(",", F(o.X), F(o.Y), F(o.Z)),
                    Rotation = string.Join(",", F(o.RotX), F(o.RotY), F(o.RotZ)),
                    Scale = string.Join(",", F(o.ScaleX), F(o.ScaleY), F(o.ScaleZ)),
                    JsonData = o.JsonData,
                    Revision = o.Revision.ToString(CultureInfo.InvariantCulture)
                })
                .ToArray();

            string signatureSource = JsonSerializer.Serialize(new { Plots = plots, Objects = objects });
            string signature = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(signatureSource)));
            int playerRows = connection.Db.PlayerCharacter.Iter().Count();

            _current = new ClientSnapshot
            {
                Profile = NetClient.Profile,
                Identity = net.Identity,
                UpdatedUtc = DateTimeOffset.UtcNow,
                PlayerRows = playerRows,
                WorldStreamRemotePlayers = net.WorldStreamRemotePlayers,
                Plots = plots,
                Objects = objects,
                Signature = signature
            };

            Directory.CreateDirectory(ProbeDirectory);
            string path = SnapshotPath(NetClient.Profile);
            string temporary = path + "." + Environment.ProcessId.ToString(CultureInfo.InvariantCulture) + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(_current, JsonOptions), new UTF8Encoding(false));
            File.Move(temporary, path, true);
            _captureError = "";
        }
        catch (Exception ex)
        {
            _captureError = "Snapshot error: " + ex.Message;
        }
    }

    private static string SnapshotPath(string profile) =>
        Path.Combine(ProbeDirectory, "client-" + profile + ".json");

    private static string F(float value) => value.ToString("R", CultureInfo.InvariantCulture);

    private static List<ClientSnapshot> ReadOtherClients()
    {
        var results = new List<ClientSnapshot>();
        if (!Directory.Exists(ProbeDirectory))
            return results;

        foreach (string path in Directory.EnumerateFiles(ProbeDirectory, "client-*.json"))
        {
            try
            {
                ClientSnapshot? snapshot = JsonSerializer.Deserialize<ClientSnapshot>(File.ReadAllText(path));
                if (snapshot is null || string.Equals(snapshot.Profile, NetClient.Profile, StringComparison.OrdinalIgnoreCase))
                    continue;
                results.Add(snapshot);
            }
            catch
            {
                // Ignore a snapshot being replaced by another client process.
            }
        }

        return results.OrderBy(s => s.Profile, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static void DrawPanel(NetClient net)
    {
        float scale = _panelScale;
        float x = _panelX;
        float y = _panelY;
        float width = PanelBaseWidth * scale;
        float height = PanelBaseHeight * scale;
        int titleFont = Math.Clamp((int)MathF.Round(17f * scale), 10, 24);
        int bodyFont = Math.Clamp((int)MathF.Round(14f * scale), 9, 19);
        int pad = Math.Max(6, (int)MathF.Round(14f * scale));
        int headerHeight = (int)MathF.Round(34f * scale);
        int lineY = (int)MathF.Round(y + 46f * scale);
        int lineHeight = Math.Max(12, (int)MathF.Round(21f * scale));
        int footerY = (int)MathF.Round(y + height - 25f * scale);
        bool overflowShown = false;

        var panel = new Rectangle(x, y, width, height);
        Rl.DrawRectangleRec(panel, PanelColor);
        Rl.DrawRectangleLinesEx(panel, _layoutEdit ? 3f : Math.Max(1f, 2f * scale), _layoutEdit ? Green : Gold);
        Rl.DrawRectangleRec(new Rectangle(x + 2f * scale, y + 2f * scale,
            width - 4f * scale, headerHeight - 2f * scale), HeaderColor);

        string title = _layoutEdit ? "WORLD PLOTS  /  MULTIPLAYER SYNC TEST  /  UI EDIT" :
            "WORLD PLOTS  /  MULTIPLAYER SYNC TEST";
        Rl.DrawText(title, (int)(x + pad), (int)(y + 8f * scale), titleFont, Gold);
        Rl.DrawText(_layoutEdit ? "F9 DONE" : "F8 CLOSE  |  C HIDE",
            (int)(x + width - 126f * scale), (int)(y + 10f * scale),
            Math.Max(9, (int)MathF.Round(11f * scale)), Dim);

        void Line(string label, Color color)
        {
            int bottom = (int)(y + height - 34f * scale);
            if (lineY + lineHeight > bottom)
            {
                if (!overflowShown)
                {
                    Rl.DrawText("Additional diagnostics hidden; enlarge the panel with F9.",
                        (int)(x + pad), Math.Max((int)(y + headerHeight), bottom - bodyFont), bodyFont, Red);
                    overflowShown = true;
                }
                lineY += lineHeight;
                return;
            }

            Rl.DrawText(label, (int)(x + pad), lineY, bodyFont, color);
            lineY += lineHeight;
        }

        Line("PROFILE: " + NetClient.Profile, White);
        Line("IDENTITY: " + Short(net.Identity), White);
        Line("PLAYER CONNECTION: " + net.Status + "  |  SUBSCRIPTION READY: " + net.Ready, net.Ready ? Green : Red);

        if (_current is null)
        {
            Line(_captureError.Length == 0 ? "Waiting for the database snapshot..." : _captureError, Red);
        }
        else
        {
            int owned = _current.Plots.Count(p => p.Owned);
            Line($"PLAYER ROWS: {_current.PlayerRows}  |  WORLD-STREAM REMOTE PLAYERS: {net.WorldStreamRemotePlayers}", White);
            Line($"PLOTS: {_current.Plots.Length}  |  OWNED: {owned}  |  SAVED BUILD OBJECTS: {_current.Objects.Length}", White);
            Line("LOCAL PLOT/OBJECT SIGNATURE: " + _current.Signature[..Math.Min(16, _current.Signature.Length)], Dim);

            var others = ReadOtherClients();
            Line("OTHER LOCAL CLIENT PROFILES: " + others.Count, Gold);
            if (others.Count == 0)
            {
                Line("Waiting for another client profile snapshot.", Dim);
                Line("Start a second client with a different --client profile.", Dim);
            }
            else
            {
                foreach (ClientSnapshot other in others.Take(3))
                {
                    TimeSpan age = DateTimeOffset.UtcNow - other.UpdatedUtc;
                    bool fresh = age >= TimeSpan.Zero && age <= TimeSpan.FromSeconds(12);
                    bool same = string.Equals(_current.Signature, other.Signature, StringComparison.Ordinal);
                    string verdict = !fresh ? "STALE - CLIENT NOT UPDATING" : same ? "MATCH - PLOT CACHE IDENTICAL" : "MISMATCH - CHECK SUBSCRIPTIONS";
                    Color statusColor = !fresh || !same ? Red : Green;
                    Line($"{other.Profile}  |  {Short(other.Identity)}  |  {other.Plots.Length} plots / {other.Objects.Length} objects", White);
                    Line($"  {verdict}  |  age {Math.Max(0, (int)age.TotalSeconds)}s  |  players {other.PlayerRows} / stream {other.WorldStreamRemotePlayers}", statusColor);
                }
            }

            Line("PLOT OWNERSHIP SNAPSHOT", Gold);
            if (_current.Plots.Length == 0)
                Line("No plots exist yet. Create a test plot before checking ownership sync.", Dim);
            else
            {
                foreach (PlotRow plot in _current.Plots.Take(4))
                {
                    string owner = plot.Owned ? Short(plot.Owner) : "UNOWNED";
                    string sale = plot.IsLocked ? "LOCKED" : plot.IsForSale ? "FOR SALE" : "NOT FOR SALE";
                    Line($"{plot.PlotId}  |  {plot.SceneId}  |  {owner}  |  {sale}  |  rev {plot.Revision}", White);
                }
            }
        }

        if (_captureError.Length > 0)
            Line(_captureError, Red);
        Line("Snapshots are local to this Windows machine; no database data is published by this panel.", Dim);

        string footer = _layoutEdit
            ? "F9 DONE  |  DRAG HEADER TO MOVE  |  DRAG BOTTOM-RIGHT CORNER TO RESIZE"
            : "F8 OPEN/CLOSE  |  F9 EDIT / MOVE / RESIZE  |  C HIDE / SHOW";
        Rl.DrawText(footer, (int)(x + pad), footerY,
            Math.Max(9, (int)MathF.Round(11f * scale)), _layoutEdit ? Green : Dim);

        if (_layoutEdit)
        {
            float handle = 20f * scale;
            float hx = x + width - handle;
            float hy = y + height - handle;
            Rl.DrawRectangleRec(new Rectangle(hx, hy, handle, handle), HeaderColor);
            Rl.DrawRectangleLinesEx(new Rectangle(hx, hy, handle, handle), 1f, Gold);
            Rl.DrawLine((int)(hx + 4f * scale), (int)(hy + handle - 4f * scale),
                (int)(hx + handle - 4f * scale), (int)(hy + 4f * scale), White);
            Rl.DrawLine((int)(hx + 9f * scale), (int)(hy + handle - 4f * scale),
                (int)(hx + handle - 4f * scale), (int)(hy + 9f * scale), White);
        }
    }

    private static string Short(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "-";
        string normalized = value.Replace("0x", "", StringComparison.OrdinalIgnoreCase);
        return normalized.Length <= 12 ? normalized : normalized[..12];
    }
}
