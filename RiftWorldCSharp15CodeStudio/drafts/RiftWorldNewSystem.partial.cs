// RiftWorld C# 15 draft
// Feature: Dynamic Chaos Events
// Draft only — does not modify Maincloud or live gameplay.

namespace RiftWorld.Drafts;

public abstract record RiftWorldEvent(
    string Title,
    string Announcement,
    int DurationSeconds)
{
    public abstract int GoldBonusPercent { get; }
}

// A meteor shower drops valuable rift shards.
public sealed record RiftMeteorShower(int ShardCount, int Bonus)
    : RiftWorldEvent(
        "Rift Meteor Shower",
        "Meteors are falling! Collect the glowing shards!",
        600)
{
    public override int GoldBonusPercent => Bonus;
}

// Goblins have temporarily opened a chaotic market.
public sealed record GoblinMarket(int DiscountPercent, int Bonus)
    : RiftWorldEvent(
        "The Goblin Market",
        "The goblins are trading! Everything is negotiable!",
        900)
{
    public override int GoldBonusPercent => Bonus;
}

// The ancient gate has awakened.
public sealed record WardenTrial(int Difficulty, int Bonus)
    : RiftWorldEvent(
        "The Warden's Trial",
        "The ancient gate has awakened. Brave adventurers wanted!",
        1200)
{
    public override int GoldBonusPercent => Bonus;
}

public static class RiftWorldChaosEvents
{
    public static RiftWorldEvent Generate(
        int seed,
        int worldLevel)
    {
        var random = new Random(seed);
        var level = Math.Clamp(worldLevel, 1, 100);

        return random.Next(3) switch
        {
            0 => new RiftMeteorShower(
                random.Next(5, 21),
                10 + level / 5),

            1 => new GoblinMarket(
                random.Next(10, 41),
                5 + level / 10),

            _ => new WardenTrial(
                Math.Clamp(level + random.Next(1, 11), 1, 100),
                20 + level / 3)
        };
    }

    public static int CalculateGoldReward(
        int baseGold,
        RiftWorldEvent activeEvent)
    {
        ArgumentNullException.ThrowIfNull(activeEvent);

        if (baseGold < 0)
            throw new ArgumentOutOfRangeException(nameof(baseGold));

        var reward = (long)baseGold *
            (100 + activeEvent.GoldBonusPercent) / 100;

        return (int)Math.Min(reward, int.MaxValue);
    }
}