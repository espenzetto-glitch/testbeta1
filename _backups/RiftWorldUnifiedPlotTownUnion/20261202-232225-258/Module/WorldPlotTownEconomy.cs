// RIFTWORLD_TOWN_ECONOMY_SERVER_V2
#nullable enable
using System;
using System.Linq;
using SpacetimeDB;

// ADDITIVE SERVER EXTENSION FOR THE EXISTING RIFTWORLD SPACETIMEDB MODULE.
// This file intentionally reuses the existing Module.WorldPlotParcel,
// Module.WorldPlotObject, Module.PlayerCharacter and Module.WorldPlotAdmin tables.
// It does not create a second plot system or a second player wallet.

// C# 15 server-side command union. SpacetimeDB exposes the scalar reducer
// methods below as its wire endpoints; each endpoint maps into this union so
// server business logic is dispatched through a typed command model as well.
public sealed record TownAwardExperienceServerCommand(string PlotId, uint Amount);
public sealed record TownDamageBuildingServerCommand(string PlotId, uint Damage, string Source);
public sealed record TownPlaceAuctionBidServerCommand(string ListingId, ulong Amount);
public sealed record TownSeedNpcBuyersServerCommand();
public sealed record TownRunNpcAuctionServerCommand(string ListingId);
public sealed record TownSettleAuctionServerCommand(string ListingId);
public sealed record TownProcessAuctionTickServerCommand();

public union WorldPlotTownEconomyServerCommand(
    TownAwardExperienceServerCommand,
    TownDamageBuildingServerCommand,
    TownPlaceAuctionBidServerCommand,
    TownSeedNpcBuyersServerCommand,
    TownRunNpcAuctionServerCommand,
    TownSettleAuctionServerCommand,
    TownProcessAuctionTickServerCommand);

public static partial class Module
{
    [SpacetimeDB.Table(Accessor = "WorldPlotTown", Public = true)]
    public partial struct WorldPlotTown
    {
        [SpacetimeDB.PrimaryKey] public string PlotId;
        public uint Level;
        public ulong Experience;
        public ulong Health;
        public ulong MaxHealth;
        public float FootprintScale;
        public bool IsDestroyed;
        public bool HasSeenTownHall;
        public string TownHallObjectId;
        public string OwnerNpcId;
        public string CurrentAuctionListingId;
        public uint CountedBuildObjects;
        public long LastUpdatedUtcTicks;
    }

    [SpacetimeDB.Table(Accessor = "WorldPlotTownAuctionListing", Public = true)]
    public partial struct WorldPlotTownAuctionListing
    {
        [SpacetimeDB.PrimaryKey] public string ListingId;
        public string PlotId;
        public string SceneId;
        public Identity Seller;
        public bool SellerIsNpc;
        public string SellerNpcId;
        public ulong OpeningBid;
        public ulong HighestBid;
        public bool HasHighestBid;
        public Identity HighestBidder;
        public bool HighestBidderIsNpc;
        public string HighestNpcId;
        public string HighestBidderName;
        public long CreatedUtcTicks;
        public long EndsUtcTicks;
        public bool IsClosed;
        public bool WasSettled;
        public string SettlementNote;
    }

    [SpacetimeDB.Table(Accessor = "WorldPlotTownAuctionBid", Public = true)]
    public partial struct WorldPlotTownAuctionBid
    {
        [SpacetimeDB.PrimaryKey, SpacetimeDB.AutoInc] public ulong Id;
        public string ListingId;
        public string PlotId;
        public string BidderIdentity;
        public string BidderName;
        public bool IsNpc;
        public ulong Amount;
        public long CreatedUtcTicks;
    }

    [SpacetimeDB.Table(Accessor = "WorldPlotNpcBuyer", Public = true)]
    public partial struct WorldPlotNpcBuyer
    {
        [SpacetimeDB.PrimaryKey] public string NpcId;
        public string DisplayName;
        public ulong Gold;
        public ulong MaxBid;
        public bool IsActive;
        public long LastBidUtcTicks;
    }

    private static void DispatchWorldPlotTownEconomyCommand(ReducerContext ctx, WorldPlotTownEconomyServerCommand command)
    {
        switch (command)
        {
            case TownAwardExperienceServerCommand c:
                TownEconomyAwardExperienceCore(ctx, c.PlotId, c.Amount);
                break;
            case TownDamageBuildingServerCommand c:
                TownEconomyDamageBuildingCore(ctx, c.PlotId, c.Damage, c.Source);
                break;
            case TownPlaceAuctionBidServerCommand c:
                TownEconomyPlaceBidCore(ctx, c.ListingId, c.Amount);
                break;
            case TownSeedNpcBuyersServerCommand:
                TownEconomySeedNpcBuyersCore(ctx);
                break;
            case TownRunNpcAuctionServerCommand c:
                TownEconomyRunNpcAuctionCore(ctx, c.ListingId);
                break;
            case TownSettleAuctionServerCommand c:
                TownEconomySettleAuctionCore(ctx, c.ListingId);
                break;
            case TownProcessAuctionTickServerCommand:
                TownEconomyProcessAuctionTickCore(ctx);
                break;
            default:
                throw new Exception("Unsupported town economy server command.");
        }
    }

    private static bool IsTownEconomyAdmin(ReducerContext ctx) =>
        ctx.Db.WorldPlotAdmin.Iter().Any(row => row.Identity == ctx.Sender);

    private static long TownEconomyNowTicks(ReducerContext ctx)
    {
        // SpacetimeDB reducer time is deterministic and shared by every client.
        // Timestamp is microseconds since Unix epoch; DateTime ticks are 100 ns.
        // Use the fixed epoch offset directly rather than querying a system clock.
        long microseconds = Convert.ToInt64(ctx.Timestamp.MicrosecondsSinceUnixEpoch);
        const long unixEpochUtcTicks = 621355968000000000L;
        return checked(unixEpochUtcTicks + microseconds * 10L);
    }

    private static WorldPlotParcel TownEconomyFindPlot(ReducerContext ctx, string plotId)
    {
        var row = ctx.Db.WorldPlotParcel.Iter().FirstOrDefault(candidate => candidate.PlotId == plotId);
        if (string.IsNullOrWhiteSpace(row.PlotId))
            throw new Exception("World plot was not found: " + plotId);
        return row;
    }

    private static WorldPlotTown? TownEconomyFindTown(ReducerContext ctx, string plotId)
    {
        foreach (var row in ctx.Db.WorldPlotTown.Iter())
            if (row.PlotId == plotId) return row;
        return null;
    }

    private static WorldPlotTownAuctionListing? TownEconomyFindListing(ReducerContext ctx, string listingId)
    {
        foreach (var row in ctx.Db.WorldPlotTownAuctionListing.Iter())
            if (row.ListingId == listingId) return row;
        return null;
    }

    private static void TownEconomySaveTown(ReducerContext ctx, WorldPlotTown row)
    {
        var old = TownEconomyFindTown(ctx, row.PlotId);
        if (old is not null) ctx.Db.WorldPlotTown.Delete(old.Value);
        ctx.Db.WorldPlotTown.Insert(row);
    }

    private static void TownEconomySavePlot(ReducerContext ctx, WorldPlotParcel row)
    {
        ctx.Db.WorldPlotParcel.Delete(row);
        ctx.Db.WorldPlotParcel.Insert(row);
    }

    private static void TownEconomySaveListing(ReducerContext ctx, WorldPlotTownAuctionListing row)
    {
        var old = TownEconomyFindListing(ctx, row.ListingId);
        if (old is not null) ctx.Db.WorldPlotTownAuctionListing.Delete(old.Value);
        ctx.Db.WorldPlotTownAuctionListing.Insert(row);
    }

    private static WorldPlotTown TownEconomyEnsureTown(ReducerContext ctx, string plotId)
    {
        var existing = TownEconomyFindTown(ctx, plotId);
        if (existing is not null) return existing.Value;

        var town = new WorldPlotTown
        {
            PlotId = plotId,
            Level = 1,
            Experience = 0,
            Health = 1000,
            MaxHealth = 1000,
            FootprintScale = 1.0f,
            IsDestroyed = false,
            HasSeenTownHall = false,
            TownHallObjectId = "",
            OwnerNpcId = "",
            CurrentAuctionListingId = "",
            CountedBuildObjects = 0,
            LastUpdatedUtcTicks = TownEconomyNowTicks(ctx)
        };
        ctx.Db.WorldPlotTown.Insert(town);
        return town;
    }

    private static ulong TownEconomyNextLevelExperience(uint currentLevel) =>
        (ulong)Math.Max(1u, currentLevel) * (ulong)Math.Max(1u, currentLevel) * 100UL;

    private static void TownEconomyRecalculateLevel(ref WorldPlotTown town)
    {
        uint oldLevel = town.Level < 1 ? 1 : town.Level;
        while (town.Level < 10 && town.Experience >= TownEconomyNextLevelExperience(town.Level))
            town.Level++;

        if (town.Level != oldLevel)
        {
            ulong oldMax = town.MaxHealth;
            ulong newMax = 1000UL + ((ulong)town.Level - 1UL) * 400UL;
            if (newMax > oldMax && !town.IsDestroyed)
                town.Health = Math.Min(newMax, town.Health + (newMax - oldMax));
            town.MaxHealth = newMax;
            town.FootprintScale = Math.Min(2.25f, 1.0f + ((float)town.Level - 1f) * 0.15f);
        }
    }

    private static bool TownEconomyIsTownHall(WorldPlotObject row)
    {
        string prefab = (row.PrefabId ?? "").Trim();
        string normalized = new string(prefab
            .Where(char.IsLetterOrDigit)
            .Select(char.ToLowerInvariant)
            .ToArray());

        string json = row.JsonData ?? "";
        string compactJson = new string(json.Where(ch => !char.IsWhiteSpace(ch)).ToArray());

        return normalized is "townhall" or "towncenter" or "towncore" ||
               compactJson.IndexOf("\"townhall\":true", StringComparison.OrdinalIgnoreCase) >= 0 ||
               compactJson.IndexOf("\"towncenter\":true", StringComparison.OrdinalIgnoreCase) >= 0 ||
               compactJson.IndexOf("\"towncore\":true", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    /// <summary>
    /// Reconciles a town against authoritative plot objects. Construction count
    /// awards XP once per newly added object; deletion of a registered Town Hall
    /// marks the settlement destroyed and creates its auction listing.
    /// Call this from the existing object-upsert/delete reducers for immediate
    /// updates. The admin host tick also calls it as a recovery/reconciliation pass.
    /// </summary>
    public static void RefreshWorldPlotTownState(ReducerContext ctx, string plotId)
    {
        var plot = TownEconomyFindPlot(ctx, plotId);
        var town = TownEconomyEnsureTown(ctx, plotId);
        var objects = ctx.Db.WorldPlotObject.Iter().Where(row => row.PlotId == plotId).ToList();
        uint count = checked((uint)objects.Count);

        if (count > town.CountedBuildObjects)
        {
            // Store a lifetime high-water mark to prevent XP farming by repeatedly
            // placing and deleting the same building objects.
            ulong added = (ulong)(count - town.CountedBuildObjects);
            town.Experience = checked(town.Experience + added * 25UL);
            town.CountedBuildObjects = count;
        }
        TownEconomyRecalculateLevel(ref town);

        var townHall = objects.FirstOrDefault(TownEconomyIsTownHall);
        if (!string.IsNullOrWhiteSpace(townHall.ObjectId))
        {
            if (!town.HasSeenTownHall || town.TownHallObjectId != townHall.ObjectId || town.IsDestroyed)
            {
                if (town.IsDestroyed)
                    TownEconomyCancelOpenAuctionForRebuild(ctx, plot, ref town);

                town.HasSeenTownHall = true;
                town.TownHallObjectId = townHall.ObjectId;
                town.IsDestroyed = false;
                town.Health = town.MaxHealth;
            }
        }
        else if (town.HasSeenTownHall && !town.IsDestroyed)
        {
            town.Health = 0;
            town.IsDestroyed = true;
            TownEconomyCreateAuctionIfMissing(ctx, plot, ref town);
        }

        town.LastUpdatedUtcTicks = TownEconomyNowTicks(ctx);
        TownEconomySaveTown(ctx, town);
    }

    private static void TownEconomyCreateAuctionIfMissing(
        ReducerContext ctx, WorldPlotParcel plot, ref WorldPlotTown town)
    {
        bool npcOwned = !string.IsNullOrWhiteSpace(town.OwnerNpcId);
        if (!plot.Owned && !npcOwned) return;

        if (plot.Owned && ctx.Db.PlayerCharacter.Identity.Find(plot.Owner) is null)
            throw new Exception("The plot owner wallet is unavailable; town auction creation was cancelled.");
        if (!plot.Owned && npcOwned &&
            ctx.Db.WorldPlotNpcBuyer.NpcId.Find(town.OwnerNpcId) is null)
            throw new Exception("The NPC owner treasury is unavailable; town auction creation was cancelled.");

        bool hasOpen = ctx.Db.WorldPlotTownAuctionListing.Iter().Any(row =>
            row.PlotId == plot.PlotId && !row.IsClosed && !row.WasSettled);
        if (hasOpen) return;

        long now = TownEconomyNowTicks(ctx);
        string listingId = plot.PlotId + "-town-" + now.ToString(System.Globalization.CultureInfo.InvariantCulture);
        ulong opening = plot.Price > 0 ? plot.Price : 100UL;
        var listing = new WorldPlotTownAuctionListing
        {
            ListingId = listingId,
            PlotId = plot.PlotId,
            SceneId = plot.SceneId,
            Seller = npcOwned ? default : plot.Owner,
            SellerIsNpc = npcOwned && !plot.Owned,
            SellerNpcId = npcOwned && !plot.Owned ? town.OwnerNpcId : "",
            OpeningBid = opening,
            HighestBid = 0,
            HasHighestBid = false,
            HighestBidder = default,
            HighestBidderIsNpc = false,
            HighestNpcId = "",
            HighestBidderName = "",
            CreatedUtcTicks = now,
            EndsUtcTicks = checked(now + 30L * 60L * 10_000_000L),
            IsClosed = false,
            WasSettled = false,
            SettlementNote = "Town Hall destroyed; auction opened."
        };
        ctx.Db.WorldPlotTownAuctionListing.Insert(listing);

        plot.IsLocked = true;
        plot.IsForSale = false;
        plot.Revision++;
        TownEconomySavePlot(ctx, plot);
        town.CurrentAuctionListingId = listingId;
    }

    private static void TownEconomyCancelOpenAuctionForRebuild(
        ReducerContext ctx, WorldPlotParcel plot, ref WorldPlotTown town)
    {
        WorldPlotTownAuctionListing? listingValue = null;

        if (!string.IsNullOrWhiteSpace(town.CurrentAuctionListingId))
            listingValue = TownEconomyFindListing(ctx, town.CurrentAuctionListingId);

        if (listingValue is null)
        {
            foreach (var candidate in ctx.Db.WorldPlotTownAuctionListing.Iter())
            {
                if (candidate.PlotId == plot.PlotId && !candidate.IsClosed && !candidate.WasSettled)
                {
                    listingValue = candidate;
                    break;
                }
            }
        }

        if (listingValue is null)
            return;

        var listing = listingValue.Value;
        if (listing.IsClosed || listing.WasSettled)
            return;

        // Rebuilding before the auction closes cancels the sale and returns
        // any escrowed high bid in the same transaction.
        TownEconomyRefundHighestBid(ctx, listing);
        listing.IsClosed = true;
        listing.WasSettled = true;
        listing.SettlementNote = "Town Hall rebuilt before auction settlement; highest bid refunded.";
        TownEconomySaveListing(ctx, listing);

        plot.IsLocked = !string.IsNullOrWhiteSpace(town.OwnerNpcId);
        plot.IsForSale = false;
        plot.Revision++;
        TownEconomySavePlot(ctx, plot);
        town.CurrentAuctionListingId = "";
    }

    private static void TownEconomyRemoveTownHallObject(ReducerContext ctx, string plotId, string townHallObjectId)
    {
        if (string.IsNullOrWhiteSpace(townHallObjectId)) return;
        var hall = ctx.Db.WorldPlotObject.Iter().FirstOrDefault(row =>
            row.PlotId == plotId && row.ObjectId == townHallObjectId && TownEconomyIsTownHall(row));
        if (!string.IsNullOrWhiteSpace(hall.ObjectId))
            ctx.Db.WorldPlotObject.Delete(hall);
    }

    private static void TownEconomyRefundHighestBid(ReducerContext ctx, WorldPlotTownAuctionListing listing)
    {
        if (!listing.HasHighestBid || listing.HighestBid == 0) return;

        if (listing.HighestBidderIsNpc)
        {
            var npc = ctx.Db.WorldPlotNpcBuyer.NpcId.Find(listing.HighestNpcId)
                ?? throw new Exception("Previous NPC bidder no longer exists; auction refund aborted.");
            npc.Gold = checked(npc.Gold + listing.HighestBid);
            npc.LastBidUtcTicks = TownEconomyNowTicks(ctx);
            ctx.Db.WorldPlotNpcBuyer.NpcId.Update(npc);
            return;
        }

        var player = ctx.Db.PlayerCharacter.Identity.Find(listing.HighestBidder)
            ?? throw new Exception("Previous player bidder no longer has a character wallet; auction refund aborted.");
        player.Gold = checked(player.Gold + listing.HighestBid);
        ctx.Db.PlayerCharacter.Identity.Update(player);
    }

    private static void TownEconomyWriteBid(
        ReducerContext ctx, WorldPlotTownAuctionListing listing,
        string bidderIdentity, string bidderName, bool isNpc, ulong amount)
    {
        ctx.Db.WorldPlotTownAuctionBid.Insert(new WorldPlotTownAuctionBid
        {
            Id = 0,
            ListingId = listing.ListingId,
            PlotId = listing.PlotId,
            BidderIdentity = bidderIdentity,
            BidderName = bidderName,
            IsNpc = isNpc,
            Amount = amount,
            CreatedUtcTicks = TownEconomyNowTicks(ctx)
        });
    }

    private static ulong TownEconomyMinimumBid(WorldPlotTownAuctionListing listing)
    {
        if (!listing.HasHighestBid) return listing.OpeningBid;
        return checked(listing.HighestBid + Math.Max(1UL, listing.HighestBid / 20UL));
    }

    [SpacetimeDB.Reducer]
    public static void AwardWorldPlotTownExperience(ReducerContext ctx, string plotId, uint amount) =>
        DispatchWorldPlotTownEconomyCommand(ctx, new TownAwardExperienceServerCommand(plotId, amount));

    private static void TownEconomyAwardExperienceCore(ReducerContext ctx, string plotId, uint amount)
    {
        if (!IsTownEconomyAdmin(ctx)) throw new Exception("Administrator permission required.");
        if (amount == 0 || amount > 5000) throw new Exception("Town XP award must be between 1 and 5000.");
        TownEconomyFindPlot(ctx, plotId);
        var town = TownEconomyEnsureTown(ctx, plotId);
        town.Experience = checked(town.Experience + amount);
        TownEconomyRecalculateLevel(ref town);
        town.LastUpdatedUtcTicks = TownEconomyNowTicks(ctx);
        TownEconomySaveTown(ctx, town);
    }

    [SpacetimeDB.Reducer]
    public static void DamageWorldPlotTownBuilding(ReducerContext ctx, string plotId, uint damage, string source) =>
        DispatchWorldPlotTownEconomyCommand(ctx, new TownDamageBuildingServerCommand(plotId, damage, source));

    private static void TownEconomyDamageBuildingCore(ReducerContext ctx, string plotId, uint damage, string source)
    {
        if (!IsTownEconomyAdmin(ctx)) throw new Exception("Administrator permission required.");
        if (damage == 0 || damage > 1000000) throw new Exception("Damage amount is invalid.");
        if (string.IsNullOrWhiteSpace(source)) source = "unspecified";
        var plot = TownEconomyFindPlot(ctx, plotId);
        var town = TownEconomyEnsureTown(ctx, plotId);
        if (town.IsDestroyed) throw new Exception("The town is already destroyed and listed for auction.");
        if (!town.HasSeenTownHall) throw new Exception("This plot has no registered TownHall/TownCenter/TownCore to damage.");
        town.Health = damage >= town.Health ? 0 : town.Health - damage;
        if (town.Health == 0)
        {
            town.IsDestroyed = true;
            TownEconomyRemoveTownHallObject(ctx, plotId, town.TownHallObjectId);
            TownEconomyCreateAuctionIfMissing(ctx, plot, ref town);
        }
        town.LastUpdatedUtcTicks = TownEconomyNowTicks(ctx);
        TownEconomySaveTown(ctx, town);
    }

    /// <summary>Call this from an existing validated boss/rift damage reducer.</summary>
    public static void ApplyWorldPlotTownDamageFromWorldEvent(ReducerContext ctx, string plotId, uint damage, string source)
    {
        if (damage == 0) return;
        var plot = TownEconomyFindPlot(ctx, plotId);
        var town = TownEconomyEnsureTown(ctx, plotId);
        if (town.IsDestroyed || !town.HasSeenTownHall) return;
        town.Health = damage >= town.Health ? 0 : town.Health - damage;
        if (town.Health == 0)
        {
            town.IsDestroyed = true;
            TownEconomyRemoveTownHallObject(ctx, plotId, town.TownHallObjectId);
            TownEconomyCreateAuctionIfMissing(ctx, plot, ref town);
        }
        town.LastUpdatedUtcTicks = TownEconomyNowTicks(ctx);
        TownEconomySaveTown(ctx, town);
    }

    [SpacetimeDB.Reducer]
    public static void PlaceWorldPlotTownBid(ReducerContext ctx, string listingId, ulong amount) =>
        DispatchWorldPlotTownEconomyCommand(ctx, new TownPlaceAuctionBidServerCommand(listingId, amount));

    private static void TownEconomyPlaceBidCore(ReducerContext ctx, string listingId, ulong amount)
    {
        var listingValue = TownEconomyFindListing(ctx, listingId);
        if (listingValue is null) throw new Exception("Town auction listing not found.");
        var listing = listingValue.Value;
        if (listing.IsClosed || listing.WasSettled || TownEconomyNowTicks(ctx) >= listing.EndsUtcTicks)
            throw new Exception("This town auction is closed.");
        if (amount < TownEconomyMinimumBid(listing)) throw new Exception("Bid is below the current minimum bid.");
        if (ctx.Db.PlayerCharacter.Identity.Find(ctx.Sender) is null)
            throw new Exception("A player character wallet is required to bid.");

        var plot = TownEconomyFindPlot(ctx, listing.PlotId);
        if (plot.Owned && plot.Owner == ctx.Sender)
            throw new Exception("You cannot bid on your own town listing.");

        // Refund the prior escrow before reading the new bidder's wallet. A player
        // may raise their own bid; re-read after refund to avoid writing a stale row
        // and accidentally losing the just-refunded amount.
        TownEconomyRefundHighestBid(ctx, listing);
        var player = ctx.Db.PlayerCharacter.Identity.Find(ctx.Sender)
            ?? throw new Exception("Player character wallet disappeared during bid processing.");
        if (player.Gold < amount) throw new Exception("Not enough gold for this bid.");
        player.Gold -= amount;
        ctx.Db.PlayerCharacter.Identity.Update(player);

        listing.HighestBid = amount;
        listing.HasHighestBid = true;
        listing.HighestBidder = ctx.Sender;
        listing.HighestBidderIsNpc = false;
        listing.HighestNpcId = "";
        listing.HighestBidderName = player.Name;
        listing.SettlementNote = "Escrow held for leading player bid.";
        TownEconomySaveListing(ctx, listing);
        TownEconomyWriteBid(ctx, listing, ctx.Sender.ToString(), listing.HighestBidderName, false, amount);
    }

    [SpacetimeDB.Reducer]
    public static void SeedWorldPlotNpcBuyers(ReducerContext ctx) =>
        DispatchWorldPlotTownEconomyCommand(ctx, new TownSeedNpcBuyersServerCommand());

    private static void TownEconomySeedNpcBuyersCore(ReducerContext ctx)
    {
        if (!IsTownEconomyAdmin(ctx)) throw new Exception("Administrator permission required.");
        TownEconomySeedNpc(ctx, "merchant_guild", "Merchant Guild", 25000UL, 18000UL);
        TownEconomySeedNpc(ctx, "duke_aldric", "Duke Aldric", 60000UL, 45000UL);
        TownEconomySeedNpc(ctx, "builders_union", "Builders Union", 40000UL, 30000UL);
        TownEconomySeedNpc(ctx, "frontier_investor", "Frontier Investor", 100000UL, 80000UL);
    }

    private static void TownEconomySeedNpc(ReducerContext ctx, string id, string name, ulong gold, ulong maxBid)
    {
        if (ctx.Db.WorldPlotNpcBuyer.NpcId.Find(id) is not null) return;
        ctx.Db.WorldPlotNpcBuyer.Insert(new WorldPlotNpcBuyer
        {
            NpcId = id,
            DisplayName = name,
            Gold = gold,
            MaxBid = maxBid,
            IsActive = true,
            LastBidUtcTicks = 0
        });
    }

    [SpacetimeDB.Reducer]
    public static void RunWorldPlotTownNpcAuction(ReducerContext ctx, string listingId) =>
        DispatchWorldPlotTownEconomyCommand(ctx, new TownRunNpcAuctionServerCommand(listingId));

    private static void TownEconomyRunNpcAuctionCore(ReducerContext ctx, string listingId)
    {
        if (!IsTownEconomyAdmin(ctx)) throw new Exception("Administrator permission required.");
        var listing = TownEconomyFindListing(ctx, listingId) ?? throw new Exception("Auction listing not found.");
        TownEconomyTryNpcBid(ctx, listing);
    }

    private static void TownEconomyTryNpcBid(ReducerContext ctx, WorldPlotTownAuctionListing listing)
    {
        if (listing.IsClosed || listing.WasSettled || TownEconomyNowTicks(ctx) >= listing.EndsUtcTicks) return;
        ulong minimum = TownEconomyMinimumBid(listing);
        var candidate = ctx.Db.WorldPlotNpcBuyer.Iter()
            .Where(row => row.IsActive && row.Gold >= minimum && row.MaxBid >= minimum &&
                          (!listing.SellerIsNpc || row.NpcId != listing.SellerNpcId) &&
                          (!listing.HasHighestBid || !listing.HighestBidderIsNpc || row.NpcId != listing.HighestNpcId))
            .OrderBy(row => row.LastBidUtcTicks)
            .FirstOrDefault();
        if (string.IsNullOrWhiteSpace(candidate.NpcId)) return;

        TownEconomyRefundHighestBid(ctx, listing);
        candidate.Gold -= minimum;
        candidate.LastBidUtcTicks = TownEconomyNowTicks(ctx);
        ctx.Db.WorldPlotNpcBuyer.NpcId.Update(candidate);

        listing.HighestBid = minimum;
        listing.HasHighestBid = true;
        listing.HighestBidder = default;
        listing.HighestBidderIsNpc = true;
        listing.HighestNpcId = candidate.NpcId;
        listing.HighestBidderName = candidate.DisplayName;
        listing.SettlementNote = "Escrow held for leading NPC bid.";
        TownEconomySaveListing(ctx, listing);
        TownEconomyWriteBid(ctx, listing, "npc:" + candidate.NpcId, candidate.DisplayName, true, minimum);
    }

    [SpacetimeDB.Reducer]
    public static void SettleExpiredWorldPlotTownAuction(ReducerContext ctx, string listingId) =>
        DispatchWorldPlotTownEconomyCommand(ctx, new TownSettleAuctionServerCommand(listingId));

    private static void TownEconomySettleAuctionCore(ReducerContext ctx, string listingId)
    {
        if (!IsTownEconomyAdmin(ctx)) throw new Exception("Administrator permission required.");
        var listing = TownEconomyFindListing(ctx, listingId) ?? throw new Exception("Auction listing not found.");
        TownEconomySettle(ctx, listing);
    }

    private static void TownEconomySettle(ReducerContext ctx, WorldPlotTownAuctionListing listing)
    {
        if (listing.IsClosed || listing.WasSettled) return;
        if (TownEconomyNowTicks(ctx) < listing.EndsUtcTicks) throw new Exception("Auction has not reached its end time.");

        var plot = TownEconomyFindPlot(ctx, listing.PlotId);
        var townValue = TownEconomyFindTown(ctx, listing.PlotId);
        if (townValue is null) throw new Exception("Town state is missing; settlement aborted.");
        var town = townValue.Value;

        if (!listing.HasHighestBid || listing.HighestBid == 0)
        {
            listing.IsClosed = true;
            listing.WasSettled = true;
            listing.SettlementNote = "Auction expired without bids; the current owner keeps the ruined town and may rebuild it.";
            // Player-owned ruins become buildable again. NPC-owned plots remain
            // locked because there is no player identity that can authorize edits.
            plot.IsLocked = listing.SellerIsNpc;
            plot.IsForSale = false;
            plot.Revision++;
            TownEconomySavePlot(ctx, plot);
        }
        else
        {
            if (listing.SellerIsNpc)
            {
                var sellerNpc = ctx.Db.WorldPlotNpcBuyer.NpcId.Find(listing.SellerNpcId)
                    ?? throw new Exception("NPC seller treasury is unavailable; settlement rolled back.");
                sellerNpc.Gold = checked(sellerNpc.Gold + listing.HighestBid);
                ctx.Db.WorldPlotNpcBuyer.NpcId.Update(sellerNpc);
            }
            else
            {
                var seller = ctx.Db.PlayerCharacter.Identity.Find(listing.Seller)
                    ?? throw new Exception("Seller wallet is unavailable; settlement rolled back.");
                seller.Gold = checked(seller.Gold + listing.HighestBid);
                ctx.Db.PlayerCharacter.Identity.Update(seller);
            }

            plot.IsForSale = false;
            plot.Revision++;

            // Ownership changes clear the previous owner's collaborator grants.
            var oldCollaborators = ctx.Db.WorldPlotCollaborator.Iter()
                .Where(row => row.PlotId == plot.PlotId)
                .ToList();
            foreach (var collaborator in oldCollaborators)
                ctx.Db.WorldPlotCollaborator.Delete(collaborator);

            if (listing.HighestBidderIsNpc)
            {
                town.OwnerNpcId = listing.HighestNpcId;
                plot.Owner = default;
                plot.Owned = false;
                plot.IsLocked = true;
                listing.SettlementNote = "NPC buyer acquired the town; NPC ownership is recorded in WorldPlotTown.OwnerNpcId and the parcel is locked.";
            }
            else
            {
                var buyer = ctx.Db.PlayerCharacter.Identity.Find(listing.HighestBidder)
                    ?? throw new Exception("Winning player no longer has a character wallet; settlement rolled back.");
                plot.Owner = buyer.Identity;
                plot.Owned = true;
                plot.IsLocked = false;
                town.OwnerNpcId = "";
                listing.SettlementNote = "Player buyer acquired the town; Town Hall remains a ruin until rebuilt.";
            }

            TownEconomySavePlot(ctx, plot);
        }

        listing.IsClosed = true;
        listing.WasSettled = true;
        TownEconomySaveListing(ctx, listing);
        town.CurrentAuctionListingId = "";
        town.LastUpdatedUtcTicks = TownEconomyNowTicks(ctx);
        TownEconomySaveTown(ctx, town);
    }

    /// <summary>
    /// Called by the existing admin Game3D host every 20 seconds. It reconciles
    /// construction/levels, detects deleted Town Halls, runs NPC bids and settles
    /// auctions whose end timestamp has passed.
    /// </summary>
    [SpacetimeDB.Reducer]
    public static void ProcessWorldPlotTownAuctionTick(ReducerContext ctx) =>
        DispatchWorldPlotTownEconomyCommand(ctx, new TownProcessAuctionTickServerCommand());

    private static void TownEconomyProcessAuctionTickCore(ReducerContext ctx)
    {
        if (!IsTownEconomyAdmin(ctx)) throw new Exception("Administrator permission required.");

        // Idempotent: preserve existing NPC treasuries and seed only missing buyers.
        TownEconomySeedNpcBuyersCore(ctx);

        var plotIds = ctx.Db.WorldPlotParcel.Iter().Select(row => row.PlotId).ToList();
        foreach (string plotId in plotIds)
            RefreshWorldPlotTownState(ctx, plotId);

        var listings = ctx.Db.WorldPlotTownAuctionListing.Iter()
            .Where(row => !row.IsClosed && !row.WasSettled)
            .ToList();
        foreach (var listing in listings)
        {
            if (TownEconomyNowTicks(ctx) >= listing.EndsUtcTicks)
                TownEconomySettle(ctx, listing);
            else
                TownEconomyTryNpcBid(ctx, listing);
        }
    }
}
