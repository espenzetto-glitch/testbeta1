using SpacetimeDB;
using SpacetimeDB.Types;

namespace RiftWorld.Net;

public sealed class NetClient
{
    public static NetClient? Current { get; private set; }

    public string WorldStreamPlayerEntityId
    {
        get
        {
            string stableIdentity = Identity.Replace("0x", "").Replace("0X", "").ToLowerInvariant();
            return stableIdentity.Length == 0 ? "" : "player-" + stableIdentity;
        }
    }

    public string WorldStreamStatus { get; private set; } = "WAITING FOR CONNECTION";
    public string WorldStreamLastSync { get; private set; } = "Never";
    public int WorldStreamRemotePlayers { get; private set; }

    public NetClient()
    {
        Current = this;
    }
    private const string ServerUri = "https://maincloud.spacetimedb.com";
    private const string Db = "my-spacetime-app-xch90";
    private int _gen;

    public DbConnection? Conn { get; private set; }
    public string Identity { get; private set; } = "";
    public bool Ready { get; private set; }
    public string Status { get; private set; } = "Not connected";

    public static string Profile { get; } = Environment.GetEnvironmentVariable("RIFTWORLD_PROFILE") ?? "default";
    public static string PlayerName => Profile == "default" ? Environment.UserName : Environment.UserName + "-" + Profile;

    private static string TokenPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RiftWorld", "game-client-" + Profile + ".token");

    public void Connect()
    {
        if (Conn != null) Logout();
        int gen = ++_gen;
        Status = "Connecting...";
        var b = DbConnection.Builder().WithUri(ServerUri).WithDatabaseName(Db).WithAutomaticReconnect();
        try { if (File.Exists(TokenPath)) b = b.WithToken(File.ReadAllText(TokenPath).Trim()); } catch { }

        Conn = b.OnConnect((c, id, tok) =>
            {
                if (gen != _gen) return;
                Identity = id.ToString();
                Status = "Connected, subscribing...";
                try { Directory.CreateDirectory(Path.GetDirectoryName(TokenPath)!); File.WriteAllText(TokenPath, tok); } catch { }
                c.SubscriptionBuilder()
                 .OnApplied(_ => { if (gen == _gen) { Ready = true; Status = "Online"; } })
                 .OnError((_, e) => { if (gen == _gen) Status = "Sub error: " + e.Message; })
                 .SubscribeToAllTables();
            })
            .OnConnectError((e, _) => { if (gen == _gen) Status = "Connect error: " + e.Message; })
            .OnDisconnect((_, e, _) => { if (gen == _gen) { Ready = false; Status = "Disconnected " + e?.Message; } })
            .Build();
    }

    /// <summary>Closes the connection. The character stays in the database and is found again on the next login.</summary>
    public void Logout()
    {
        _gen++;
        var c = Conn;
        Conn = null; Ready = false; Identity = ""; Status = "Logged out";
        try { c?.Disconnect(); } catch { }
    }


    /// <summary>Upserts only the caller-owned multiplayer player entity.</summary>
    public bool SaveMyWorldStreamPlayer(
        string entityId, string scene, int chunkX, int chunkY,
        float x, float y, float z, float yaw, string stateJson)
    {
        if (Conn == null || !Ready)
        {
            WorldStreamStatus = "WAITING FOR CONNECTION";
            return false;
        }

        if (!string.Equals(entityId, WorldStreamPlayerEntityId, StringComparison.Ordinal))
        {
            WorldStreamStatus = "IDENTITY MISMATCH - WRITE BLOCKED";
            return false;
        }

        try
        {
            try
            {
                Conn.Reducers.@WorldStream.UpsertMyEntity(
                entityId, scene, chunkX, chunkY, "player", "Cylinder",
                x, y, z, yaw, string.IsNullOrWhiteSpace(stateJson) ? "{}" : stateJson);
            }
            catch
            {
                // Compatibility path for servers that still expose the root reducer.
                Conn.Reducers.RiftWorldStreamUpsertMyEntity(
                entityId, scene, chunkX, chunkY, "player", "Cylinder",
                x, y, z, yaw, string.IsNullOrWhiteSpace(stateJson) ? "{}" : stateJson);
            }

            WorldStreamStatus = "PLAYER SAVE REQUESTED";
            WorldStreamLastSync = DateTime.Now.ToString("HH:mm:ss");
            return true;
        }
        catch (Exception ex)
        {
            WorldStreamStatus = "SAVE ERROR: " + ex.Message;
            return false;
        }
    }

    public void SetWorldStreamOverview(string status, int remotePlayers)
    {
        WorldStreamStatus = status;
        WorldStreamRemotePlayers = remotePlayers;
    }
    public void Tick() => Conn?.FrameTick();

    public PlayerCharacter? Me()
    {
        if (Conn == null) return null;
        foreach (var p in Conn.Db.PlayerCharacter.Iter())
            if (p.Identity.ToString() == Identity) return p;
        return null;
    }

    public void Enter(string name) => Conn?.Reducers.EnterWorld(name, "Mage");
    public void MoveTo(int x, int y) => Conn?.Reducers.MoveWorldPlayer(x, y);
    public void Attack(ulong monsterId) => Conn?.Reducers.AttackMonster(monsterId);
    public void Cast(string code, ulong monsterId) => Conn?.Reducers.CastAbility(code, monsterId);
    public void CastPlayer(string code, SpacetimeDB.Identity targetIdentity) => Conn?.Reducers.CastPlayerAbility(code, targetIdentity);
}
