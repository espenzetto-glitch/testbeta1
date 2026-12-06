// RIFTWORLD_TOWN_AUCTION_CLIENT_V1
#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;
using System.Reflection;
using System.Runtime.ExceptionServices;
using RiftWorld.Net;
using RiftWorld.WorldPlots;
using Raylib_cs;
using SharpEngine.Graphics3D;
using SharpEngine.Graphics3D.Editor;
using SpacetimeDB.Types;

namespace Game3D;

/// <summary>
/// Town progression and auction UI. It reuses the existing plot tables,
/// WorldPlotCommand bridge, player connection and shared admin connection.
/// New server tables/reducers are discovered through reflection so this client
/// remains buildable before SpacetimeDB bindings have been regenerated.
/// </summary>
public static class RiftWorldTownAuctionClient
{
    private const string TownTable = "WorldPlotTown";
    private const string AuctionTable = "WorldPlotTownAuctionListing";
    private const string BidTable = "WorldPlotTownAuctionBid";
    private const string NpcTable = "WorldPlotNpcBuyer";

    private static string _selectedPlotId = "";
    private static string _selectedListingId = "";
    private static string _bidAmount = "100";
    private static string _damageAmount = "100";
    private static DateTime _nextHostTickUtc = DateTime.MinValue;
    private static bool _missingTickReducerLogged;
    private static string _status = "Waiting for the town-economy module and generated bindings.";
    private static bool _playerHudOpen;
    private static int _playerHudSelection;
    private static string _playerHudBidAmount = "100";
    private static bool _playerHudBidNeedsDefault = true;
    private static string _playerHudStatus = "Press F6 to open the Town Auction House.";
    private static DateTime _nextPlayerHudRefreshUtc = DateTime.MinValue;
    private static List<object> _playerHudListings = new();

    /// <summary>
    /// Invoked after the existing native plot synchronizer. Scaling is applied
    /// only to persisted WorldPlotObject entities, never players, NPCs or terrain
    /// from unrelated scenes.
    /// </summary>
    public static void ApplyVisualScale(World world, DbConnection connection)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(connection);

        Dictionary<string, float> scaleByPlot = ReadRows(connection, TownTable)
            .ToDictionary(
                row => ReadString(row, "PlotId"),
                row => Math.Clamp(ReadFloat(row, "FootprintScale", 1f), 1f, 2.25f),
                StringComparer.Ordinal);
        Dictionary<string, WorldPlotParcel> plotsById = connection.Db.WorldPlotParcel.Iter()
            .ToDictionary(plot => plot.PlotId, plot => plot, StringComparer.Ordinal);

        var objectByEntityId = new Dictionary<string, GameObject>(StringComparer.Ordinal);
        foreach (GameObject candidate in world.Objects)
        {
            if (candidate.Destroyed) continue;
            WorldStreamEntityLink? link = candidate.GetComponent<WorldStreamEntityLink>();
            if (link is not null && string.Equals(link.Kind, "plot_object", StringComparison.Ordinal))
                objectByEntityId[link.EntityId] = candidate;
        }

        foreach (WorldPlotObject row in connection.Db.WorldPlotObject.Iter())
        {
            string entityId = "worldplot-object-" + row.ObjectId;
            if (!objectByEntityId.TryGetValue(entityId, out GameObject? go))
                continue;

            float multiplier = scaleByPlot.TryGetValue(row.PlotId, out float savedMultiplier)
                ? savedMultiplier
                : 1f;

            // Scale the whole town footprint around its parcel centre, not just
            // individual meshes. Coordinates are recomputed from persisted local
            // transforms each tick, so this never accumulates drift. Apply the
            // exact same WorldStreamer cell offset as the native plot sync system.
            if (plotsById.TryGetValue(row.PlotId, out WorldPlotParcel plot))
            {
                Vector3 parcelCenter = new(
                    (plot.MinX + plot.MaxX) * 0.5f,
                    (plot.MinY + plot.MaxY) * 0.5f,
                    (plot.MinZ + plot.MaxZ) * 0.5f);
                Vector3 localPosition = new(row.X, row.Y, row.Z);
                Vector3 sceneOffset = Vector3.Zero;
                if (WorldLayout.Of(plot.SceneId) is { } layout && world.Streamer.Active)
                    sceneOffset = world.Streamer.CellCenter(layout.X, layout.Y);
                go.Transform.Position = parcelCenter + (localPosition - parcelCenter) * multiplier + sceneOffset;
            }

            go.Transform.Scale = new Vector3(
                row.ScaleX * multiplier,
                row.ScaleY * multiplier,
                row.ScaleZ * multiplier);
        }
    }

    /// <summary>
    /// The existing authorized admin host connection drives a low-frequency
    /// server tick. It is deliberately throttled; never sends a reducer per frame.
    /// </summary>
    public static void HostTick()
    {
        if (!RiftWorldAdminSession.CanAdmin)
            return;

        DateTime now = DateTime.UtcNow;
        if (now < _nextHostTickUtc)
            return;
        _nextHostTickUtc = now.AddSeconds(20);

        try
        {
            RiftWorldCommandResult result = RiftWorldCommandBus.Dispatch(
                new WorldPlotOperationCommand(new ProcessTownAuctionTick()));
            if (!result.Accepted && !_missingTickReducerLogged)
            {
                _missingTickReducerLogged = true;
                _status = "Town auction host tick unavailable: " + result.Message;
                RiftWorldAdminSession.LogMessage("[TOWN ECONOMY] " + _status);
            }
            else if (result.Accepted)
            {
                _missingTickReducerLogged = false;
                _status = "Town progression and NPC auction cycle requested.";
            }
        }
        catch (Exception ex)
        {
            if (!_missingTickReducerLogged)
            {
                _missingTickReducerLogged = true;
                _status = "Town auction host tick failed: " + ex.Message;
                RiftWorldAdminSession.LogMessage("[TOWN ECONOMY] " + _status);
            }
        }
    }

    /// <summary>
    /// In-game auction window for normal player builds. It reads the public auction
    /// table from the player's own subscription and sends bids over that same
    /// NetClient connection through the existing C# 15 command union.
    /// F6 opens/closes, Up/Down select, digits edit the bid, Backspace deletes,
    /// Enter submits and Escape closes.
    /// </summary>
    public static void DrawPlayerHud(NetClient player)
    {
        if (Raylib.IsKeyPressed(KeyboardKey.F6))
            _playerHudOpen = !_playerHudOpen;
        if (Raylib.IsKeyPressed(KeyboardKey.Escape) && _playerHudOpen)
            _playerHudOpen = false;

        if (!_playerHudOpen)
        {
            Raylib.DrawText("TOWN AUCTIONS: press F6", 12, 108, 18, new Color(225, 210, 160, 255));

            // RIFTWORLD_LIVE_GOLD_HUD_V1
            // Read the current subscribed player row instead of caching a displayed balance.
            ulong? goldBalance = player.Ready && player.Conn is not null
                ? player.Me()?.Gold
                : null;

            string goldText = goldBalance.HasValue
                ? goldBalance.Value.ToString("N0", CultureInfo.InvariantCulture)
                : "--";

            Raylib.DrawText("YOUR GOLD: " + goldText, 12, 132, 18, new Color(130, 235, 160, 255));
            return;
        }

        const int x = 16;
        const int y = 112;
        const int width = 610;
        const int height = 420;
        Raylib.DrawRectangle(x, y, width, height, new Color(12, 18, 30, 238));
        Raylib.DrawRectangleLines(x, y, width, height, new Color(105, 180, 235, 255));
        Raylib.DrawText("RIFTWORLD TOWN AUCTION HOUSE", x + 16, y + 14, 24, Color.White);
        Raylib.DrawText("UP/DOWN select   DIGITS bid   ENTER place   ESC close", x + 16, y + 46, 15, new Color(185, 198, 216, 255));

        if (!player.Ready || player.Conn is null)
        {
            Raylib.DrawText("Connect to SpacetimeDB to browse and bid.", x + 16, y + 88, 18, Color.Yellow);
            return;
        }

        DateTime now = DateTime.UtcNow;
        if (now >= _nextPlayerHudRefreshUtc)
        {
            _nextPlayerHudRefreshUtc = now.AddSeconds(1);
            _playerHudListings = ReadRows(player.Conn, AuctionTable)
                .Where(row => !ReadBool(row, "IsClosed") && !ReadBool(row, "WasSettled"))
                .OrderBy(row => ReadLong(row, "EndsUtcTicks"))
                .Take(6)
                .ToList();
            if (_playerHudSelection >= _playerHudListings.Count)
                _playerHudSelection = Math.Max(0, _playerHudListings.Count - 1);
        }

        ulong playerGold = player.Me()?.Gold ?? 0UL;
        Raylib.DrawText("YOUR GOLD: " + playerGold.ToString("N0", CultureInfo.InvariantCulture), x + 16, y + 76, 18, new Color(130, 235, 160, 255));

        if (_playerHudListings.Count == 0)
        {
            Raylib.DrawText("No active town auctions right now.", x + 16, y + 118, 20, Color.White);
            Raylib.DrawText(_playerHudStatus, x + 16, y + height - 34, 15, new Color(220, 205, 145, 255));
            return;
        }

        bool selectionChanged = false;
        if (Raylib.IsKeyPressed(KeyboardKey.Up))
        {
            _playerHudSelection = (_playerHudSelection - 1 + _playerHudListings.Count) % _playerHudListings.Count;
            selectionChanged = true;
        }
        if (Raylib.IsKeyPressed(KeyboardKey.Down))
        {
            _playerHudSelection = (_playerHudSelection + 1) % _playerHudListings.Count;
            selectionChanged = true;
        }

        object selectedListing = _playerHudListings[_playerHudSelection];
        ulong openingBid = ReadULong(selectedListing, "OpeningBid");
        ulong highestBid = ReadULong(selectedListing, "HighestBid");
        bool hasHighestBid = ReadBool(selectedListing, "HasHighestBid");
        ulong minimum = hasHighestBid ? highestBid + Math.Max(1UL, highestBid / 20UL) : openingBid;
        if (selectionChanged || _playerHudBidNeedsDefault || string.IsNullOrWhiteSpace(_playerHudBidAmount))
        {
            _playerHudBidAmount = minimum.ToString(CultureInfo.InvariantCulture);
            _playerHudBidNeedsDefault = false;
        }

        if (Raylib.IsKeyPressed(KeyboardKey.Backspace) && _playerHudBidAmount.Length > 0)
            _playerHudBidAmount = _playerHudBidAmount[..^1];
        int codepoint;
        while ((codepoint = Raylib.GetCharPressed()) > 0)
        {
            char digit = (char)codepoint;
            if (digit >= '0' && digit <= '9' && _playerHudBidAmount.Length < 18)
                _playerHudBidAmount += digit;
        }

        Raylib.DrawText("ACTIVE TOWN LISTINGS", x + 16, y + 112, 18, new Color(110, 190, 245, 255));
        int listTop = y + 140;
        int rowHeight = 37;
        int shown = Math.Min(6, _playerHudListings.Count);
        for (int i = 0; i < shown; i++)
        {
            object listing = _playerHudListings[i];
            int rowY = listTop + i * rowHeight;
            bool selected = i == _playerHudSelection;
            if (selected)
                Raylib.DrawRectangle(x + 10, rowY - 2, width - 20, rowHeight - 1, new Color(47, 72, 101, 230));

            string plot = ReadString(listing, "PlotId");
            ulong current = ReadULong(listing, "HighestBid");
            bool hasBid = ReadBool(listing, "HasHighestBid");
            ulong opening = ReadULong(listing, "OpeningBid");
            string amountText = hasBid ? current.ToString("N0", CultureInfo.InvariantCulture) : "No bids / " + opening.ToString("N0", CultureInfo.InvariantCulture);
            string bidder = ReadString(listing, "HighestBidderName");
            bool isNpcBid = ReadBool(listing, "HighestBidderIsNpc");
            string suffix = hasBid ? "  ·  " + (isNpcBid ? "NPC: " : "PLAYER: ") + bidder : "";
            Raylib.DrawText((i + 1).ToString(CultureInfo.InvariantCulture) + ". " + plot + "  ·  " + amountText + suffix,
                x + 18, rowY + 5, 16, selected ? Color.White : new Color(205, 215, 230, 255));
        }

        Raylib.DrawText("MINIMUM NEXT BID: " + minimum.ToString("N0", CultureInfo.InvariantCulture) + " GOLD", x + 16, y + 370, 17, Color.Gold);
        Raylib.DrawText("YOUR BID: " + _playerHudBidAmount + "   |   " + _playerHudStatus, x + 16, y + 394, 15, new Color(230, 218, 170, 255));

        if (Raylib.IsKeyPressed(KeyboardKey.Enter))
        {
            if (!ulong.TryParse(_playerHudBidAmount, NumberStyles.None, CultureInfo.InvariantCulture, out ulong amount) || amount == 0)
            {
                _playerHudStatus = "Enter a positive whole-number gold amount.";
            }
            else
            {
                string listingId = ReadString(selectedListing, "ListingId");
                RiftWorldCommandResult result = RiftWorldCommandBus.Dispatch(
                    new WorldPlotOperationCommand(new PlaceTownAuctionBid(listingId, amount)));
                _playerHudStatus = result.Accepted
                    ? "Bid sent. Waiting for server confirmation."
                    : "Bid blocked: " + result.Message;
                if (result.Accepted)
                {
                    _playerHudBidAmount = "";
                    _playerHudBidNeedsDefault = true; // Refill to the new minimum when refreshed.
                }
                _nextPlayerHudRefreshUtc = DateTime.MinValue;
            }
        }

    }

    public static void DrawPanel(PanelBuilder ui)
    {
        ui.Heading("TOWN PROGRESSION  /  AUCTION HOUSE");
        ui.Dim("LEVELLED 3D PLOTS  ·  DESTROYED TOWN HALLS  ·  PLAYER & NPC BIDDING");
        ui.Label("PLAYER  " + (NetClient.Current?.Status ?? "NOT CONNECTED"));
        ui.Label("ADMIN HOST  " + RiftWorldAdminSession.StatusText);
        ui.Dim(_status);

        DbConnection? admin = RiftWorldAdminSession.Connection;
        if (admin is null || !RiftWorldAdminSession.IsSubscribed)
        {
            ui.Dim("Waiting for the existing shared RiftWorld admin subscription. No new connection is created by this feature.");
            return;
        }

        DrawTownDirectory(ui, admin);
        ui.Separator();
        DrawAuctionDirectory(ui, admin);
        ui.Separator();
        DrawNpcBuyerDirectory(ui, admin);
        ui.Separator();
        DrawBidControls(ui);
        ui.Separator();
        DrawAdminControls(ui);
    }

    private static void DrawTownDirectory(PanelBuilder ui, DbConnection connection)
    {
        ui.Heading("TOWN DIRECTORY");
        List<object> towns = ReadRows(connection, TownTable)
            .OrderBy(row => ReadString(row, "PlotId"), StringComparer.OrdinalIgnoreCase)
            .ToList();
        ui.Label("REGISTERED TOWNS  " + towns.Count.ToString(CultureInfo.InvariantCulture));

        if (towns.Count == 0)
        {
            ui.Dim("No town records yet. Build a TownHall/TownCenter on a plot and the server tick will initialize its town record.");
            return;
        }

        foreach (object town in towns.Take(50))
        {
            string plotId = ReadString(town, "PlotId");
            uint level = ReadUInt(town, "Level");
            ulong xp = ReadULong(town, "Experience");
            ulong health = ReadULong(town, "Health");
            ulong maxHealth = ReadULong(town, "MaxHealth");
            float scale = ReadFloat(town, "FootprintScale", 1f);
            bool destroyed = ReadBool(town, "IsDestroyed");
            string ownerNpc = ReadString(town, "OwnerNpcId");
            ui.Label($"{plotId}  ·  LEVEL {level}  ·  XP {xp}  ·  TOWN SCALE {scale:0.00}x");
            ui.Dim($"HEALTH {health}/{maxHealth}  ·  {(destroyed ? "TOWN HALL DESTROYED" : "OPERATIONAL")}  ·  {(string.IsNullOrWhiteSpace(ownerNpc) ? "PLAYER / UNASSIGNED OWNER" : "NPC OWNER: " + ownerNpc)}");
            if (ui.Button("SELECT TOWN  /  " + plotId))
                _selectedPlotId = plotId;
        }

        if (towns.Count > 50)
            ui.Dim("Showing 50 of " + towns.Count + " towns.");
        if (!string.IsNullOrWhiteSpace(_selectedPlotId))
            ui.Label("SELECTED TOWN  " + _selectedPlotId);
    }

    private static void DrawAuctionDirectory(PanelBuilder ui, DbConnection connection)
    {
        ui.Heading("WORLD TOWN AUCTION LIST");
        List<object> listings = ReadRows(connection, AuctionTable)
            .Where(row => !ReadBool(row, "IsClosed"))
            .OrderBy(row => ReadLong(row, "EndsUtcTicks"))
            .ToList();
        ui.Label("OPEN LISTINGS  " + listings.Count.ToString(CultureInfo.InvariantCulture));

        if (listings.Count == 0)
        {
            ui.Dim("No active town auctions. Destroying a registered TownHall/TownCenter creates a listing automatically.");
            return;
        }

        foreach (object listing in listings.Take(40))
        {
            string id = ReadString(listing, "ListingId");
            string plotId = ReadString(listing, "PlotId");
            ulong opening = ReadULong(listing, "OpeningBid");
            ulong highest = ReadULong(listing, "HighestBid");
            bool hasBid = ReadBool(listing, "HasHighestBid");
            string bidder = ReadString(listing, "HighestBidderName");
            bool npcBid = ReadBool(listing, "HighestBidderIsNpc");
            long endsTicks = ReadLong(listing, "EndsUtcTicks");
            string ends = FormatUtcTicks(endsTicks);

            ui.Label($"{plotId}  ·  OPENING {opening:N0} GOLD  ·  CURRENT {(hasBid ? highest.ToString("N0", CultureInfo.InvariantCulture) : "NO BIDS")} GOLD");
            ui.Dim($"LISTING {id}  ·  {(hasBid ? (npcBid ? "NPC HIGH BIDDER " : "PLAYER HIGH BIDDER ") + bidder : "AWAITING FIRST BID")}  ·  ENDS {ends}");
            if (ui.Button("SELECT AUCTION  /  " + plotId))
            {
                _selectedListingId = id;
                _selectedPlotId = plotId;
                _bidAmount = Math.Max(opening, hasBid ? highest + Math.Max(1UL, highest / 20UL) : opening)
                    .ToString(CultureInfo.InvariantCulture);
            }
        }

        if (listings.Count > 40)
            ui.Dim("Showing 40 of " + listings.Count + " open listings.");
    }

    private static void DrawNpcBuyerDirectory(PanelBuilder ui, DbConnection connection)
    {
        ui.Heading("NPC TOWN BUYERS  /  TREASURIES");
        List<object> buyers = ReadRows(connection, NpcTable)
            .OrderBy(row => ReadString(row, "DisplayName"), StringComparer.OrdinalIgnoreCase)
            .ToList();
        ui.Label("REGISTERED NPC BUYERS  " + buyers.Count.ToString(CultureInfo.InvariantCulture));
        if (buyers.Count == 0)
        {
            ui.Dim("No NPC buyers have been seeded yet. An authorized administrator can seed the default merchant, noble and investor buyers below.");
            return;
        }

        foreach (object buyer in buyers.Take(30))
        {
            string name = ReadString(buyer, "DisplayName");
            ulong gold = ReadULong(buyer, "Gold");
            ulong maxBid = ReadULong(buyer, "MaxBid");
            bool active = ReadBool(buyer, "IsActive");
            ui.Label($"{name}  ·  TREASURY {gold:N0} GOLD  ·  MAX BID {maxBid:N0}");
            ui.Dim(active ? "ACTIVE NPC BUYER" : "INACTIVE NPC BUYER");
        }
    }

    private static void DrawBidControls(PanelBuilder ui)
    {
        ui.Heading("PLACE A PLAYER BID");
        ui.Label("SELECTED LISTING  " + (string.IsNullOrWhiteSpace(_selectedListingId) ? "NONE" : _selectedListingId));
        ui.Text("Bid amount (gold)", ref _bidAmount);
        NetClient? player = NetClient.Current;
        PlayerCharacter? me = player?.Me();
        ui.Label("YOUR GOLD  " + (me?.Gold.ToString("N0", CultureInfo.InvariantCulture) ?? "NOT AVAILABLE"));
        ui.Dim("The server enforces the minimum increment, blocks self-bids, debits your existing PlayerCharacter.Gold and refunds outbid players transactionally.");

        if (ui.Button("PLACE BID ON SELECTED TOWN"))
        {
            if (string.IsNullOrWhiteSpace(_selectedListingId))
            {
                _status = "Select an open auction listing first.";
            }
            else if (player is null || !player.Ready || player.Conn is null)
            {
                _status = "The player connection is not ready. Player bids must use the player's own connection.";
            }
            else if (!ulong.TryParse(_bidAmount, NumberStyles.None, CultureInfo.InvariantCulture, out ulong amount) || amount == 0)
            {
                _status = "Enter a positive whole-number bid.";
            }
            else
            {
                RiftWorldCommandResult result = RiftWorldCommandBus.Dispatch(
                    new WorldPlotOperationCommand(new PlaceTownAuctionBid(_selectedListingId, amount)));
                _status = result.Accepted ? "Bid request submitted. Waiting for SpacetimeDB confirmation." : result.Message;
            }
        }
    }

    private static void DrawAdminControls(PanelBuilder ui)
    {
        ui.Heading("WORLD ADMIN  /  TOWN ECONOMY");
        if (!RiftWorldAdminSession.CanAdmin)
        {
            ui.Dim("Administrator controls are unavailable. Player bidding remains on the separate player connection.");
            return;
        }

        ui.Dim("The host tick runs every 20 seconds while this authorized Game3D admin host is active. It awards construction XP, detects removed Town Halls, lets NPC buyers bid and settles expired auctions.");
        if (ui.Button("SEED DEFAULT NPC BUYERS"))
            SendAdminCommand(new SeedTownNpcBuyers());
        if (ui.Button("RUN TOWN / NPC AUCTION CYCLE NOW"))
            SendAdminCommand(new ProcessTownAuctionTick());

        ui.Separator();
        ui.Label("SELECTED PLOT FOR ADMIN TESTING  " + (string.IsNullOrWhiteSpace(_selectedPlotId) ? "NONE" : _selectedPlotId));
        ui.Text("Damage amount", ref _damageAmount);
        if (ui.Button("APPLY TEST DAMAGE TO TOWN HALL"))
        {
            if (string.IsNullOrWhiteSpace(_selectedPlotId))
                _status = "Select a town first.";
            else if (!uint.TryParse(_damageAmount, NumberStyles.None, CultureInfo.InvariantCulture, out uint damage) || damage == 0)
                _status = "Damage must be a positive whole number.";
            else
                SendAdminCommand(new DamageTownBuilding(_selectedPlotId, damage, "admin_test"));
        }
    }

    private static void SendAdminCommand(WorldPlotCommand command)
    {
        RiftWorldCommandResult result = RiftWorldCommandBus.Dispatch(new WorldPlotOperationCommand(command));
        _status = result.Accepted ? "Request submitted through RiftWorldCommand / WorldPlotCommand." : result.Message;
    }

    private static IEnumerable<object> ReadRows(DbConnection connection, string tableName)
    {
        try
        {
            object? db = GetMemberValue(connection, "Db");
            object? table = db is null ? null : GetMemberValue(db, tableName);
            if (table is null)
                return Array.Empty<object>();
            MethodInfo? iter = table.GetType().GetMethod("Iter", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null);
            if (iter?.Invoke(table, null) is not IEnumerable rows)
                return Array.Empty<object>();
            return rows.Cast<object>().ToArray();
        }
        catch
        {
            return Array.Empty<object>();
        }
    }

    private static object? Read(object row, string propertyName) => GetMemberValue(row, propertyName);

    private static object? GetMemberValue(object target, string memberName)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase;
        PropertyInfo? property = target.GetType().GetProperty(memberName, flags);
        if (property is not null) return property.GetValue(target);
        FieldInfo? field = target.GetType().GetField(memberName, flags);
        return field?.GetValue(target);
    }

    private static string ReadString(object row, string name) => Convert.ToString(Read(row, name), CultureInfo.InvariantCulture) ?? "";
    private static bool ReadBool(object row, string name) => TryConvert(Read(row, name), false);
    private static uint ReadUInt(object row, string name) => TryConvert(Read(row, name), 0u);
    private static ulong ReadULong(object row, string name) => TryConvert(Read(row, name), 0UL);
    private static long ReadLong(object row, string name) => TryConvert(Read(row, name), 0L);
    private static float ReadFloat(object row, string name, float fallback) => TryConvert(Read(row, name), fallback);

    private static T TryConvert<T>(object? value, T fallback)
    {
        if (value is null) return fallback;
        try { return (T)Convert.ChangeType(value, typeof(T), CultureInfo.InvariantCulture); }
        catch { return fallback; }
    }

    private static string FormatUtcTicks(long ticks)
    {
        if (ticks <= 0) return "UNKNOWN";
        try { return new DateTime(ticks, DateTimeKind.Utc).ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture); }
        catch { return "INVALID TIME"; }
    }
}

/// <summary>Invokes newly generated SpacetimeDB reducers without hand-editing generated bindings.</summary>
internal static class TownAuctionReducerInvoker
{
    public static void Invoke(DbConnection connection, string reducerName, params object[] arguments)
    {
        ArgumentNullException.ThrowIfNull(connection);
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase;
        PropertyInfo? reducersProperty = connection.GetType().GetProperty("Reducers", flags);
        FieldInfo? reducersField = connection.GetType().GetField("Reducers", flags);
        object reducers = reducersProperty?.GetValue(connection) ?? reducersField?.GetValue(connection)
            ?? throw new InvalidOperationException("The SpacetimeDB reducer handle is unavailable.");

        MethodInfo? method = reducers.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .Where(candidate => string.Equals(candidate.Name, reducerName, StringComparison.Ordinal))
            .FirstOrDefault(candidate =>
            {
                ParameterInfo[] parameters = candidate.GetParameters();
                if (parameters.Length != arguments.Length) return false;
                for (int i = 0; i < parameters.Length; i++)
                {
                    if (arguments[i] is null) continue;
                    if (!parameters[i].ParameterType.IsInstanceOfType(arguments[i]) &&
                        parameters[i].ParameterType != arguments[i].GetType()) return false;
                }
                return true;
            });

        if (method is null)
            throw new InvalidOperationException(
                $"Reducer '{reducerName}' is not in the generated SpacetimeDB bindings. Add the town-economy partial Module source, build/publish the existing module, then regenerate WorldStreamCSharpBindings.");

        try
        {
            method.Invoke(reducers, arguments);
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            throw;
        }
    }
}
