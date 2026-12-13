#nullable enable
using System;
using SpacetimeDB;
using DbConnection = SpacetimeDB.Types.DbConnection;
using global::RiftWorld.Net;

namespace Game3D.RiftWorldDynamicAdmin;

/// <summary>Typed, read-only player snapshot shared by HUD and admin tooling.</summary>
public sealed record RiftWorldPlayerLiveState(
    string Identity,
    string Name,
    uint Level,
    uint Experience,
    ulong Gold,
    uint Health,
    uint MaxHealth,
    int InventoryItems,
    int LearnedAbilities,
    DateTime CapturedUtc);

/// <summary>
/// Reads the current player's authoritative row through the existing shared
/// NetClient/RiftWorldAdminSession subscription. No new connection is created.
/// Call Current from player HUD code that needs the same normalized state view.
/// </summary>
public static class RiftWorldPlayerLiveStateProvider
{
    public static RiftWorldPlayerLiveState? Current
    {
        get
        {
            NetClient? player = NetClient.Current;
            DbConnection? connection = player?.Conn ?? global::Game3D.RiftWorldAdminSession.Connection;
            bool subscribed = player?.Ready == true || global::Game3D.RiftWorldAdminSession.IsSubscribed;
            if (connection is null || !subscribed) return null;

            string identity = !string.IsNullOrWhiteSpace(player?.Identity)
                ? player!.Identity
                : global::Game3D.RiftWorldAdminSession.Identity;
            RiftWorldAdminLiveStateSnapshot snapshot = RiftWorldAdminLiveStateProjection.Capture(
                connection, identity, subscribed);
            RiftWorldAdminLiveRow? row = snapshot.CurrentPlayer;
            if (row is null) return null;

            return new RiftWorldPlayerLiveState(
                identity,
                row.Get("Name", "Player"),
                row.GetUInt32("Level", 1),
                row.GetUInt32("Experience"),
                row.GetUInt64("Gold"),
                row.GetUInt32("Health"),
                row.GetUInt32("MaxHealth"),
                snapshot.InventoryForCurrentPlayer,
                snapshot.LearnedAbilitiesForCurrentPlayer,
                snapshot.CapturedUtc);
        }
    }
}
