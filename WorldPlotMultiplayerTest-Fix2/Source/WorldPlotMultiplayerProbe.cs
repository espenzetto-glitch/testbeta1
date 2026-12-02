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

    private static string ProbeDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "RiftWorld", "MultiplayerProbe");

    public static void Draw(NetClient net)
    {
        if (Rl.IsKeyPressed(KeyboardKey.F8))
            _visible = !_visible;

        if (DateTime.UtcNow >= _nextCaptureUtc)
        {
            _nextCaptureUtc = DateTime.UtcNow.AddSeconds(1);
            Capture(net);
        }

        if (_visible)
            DrawPanel(net);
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
        const int x = 18, y = 112, width = 690, height = 470;
        var panel = new Rectangle(x, y, width, height);
        Rl.DrawRectangleRec(panel, PanelColor);
        Rl.DrawRectangleLinesEx(panel, 2, Gold);
        Rl.DrawRectangleRec(new Rectangle(x + 2, y + 2, width - 4, 32), HeaderColor);
        Rl.DrawText("WORLD PLOTS  /  MULTIPLAYER SYNC TEST", x + 12, y + 9, 17, Gold);
        Rl.DrawText("F8  CLOSE", x + width - 94, y + 10, 12, Dim);

        int lineY = y + 46;
        void Line(string label, Color color)
        {
            Rl.DrawText(label, x + 14, lineY, 14, color);
            lineY += 21;
        }

        Line("PROFILE: " + NetClient.Profile, White);
        Line("IDENTITY: " + Short(net.Identity), White);
        Line("PLAYER CONNECTION: " + net.Status + "  |  SUBSCRIPTION READY: " + net.Ready, net.Ready ? Green : Red);

        if (_current is null)
        {
            Line(_captureError.Length == 0 ? "Waiting for the database snapshot..." : _captureError, Red);
            return;
        }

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

        if (_captureError.Length > 0)
            Line(_captureError, Red);
        Line("Snapshots are local to this Windows machine; they do not add or publish database data.", Dim);
    }

    private static string Short(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return "-";
        string normalized = value.Replace("0x", "", StringComparison.OrdinalIgnoreCase);
        return normalized.Length <= 12 ? normalized : normalized[..12];
    }
}
