#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using SpacetimeDB;
using SpacetimeDB.Types;

namespace Game3D.RiftWorldDynamicAdmin;

/// <summary>A read-only projection of one row in the existing subscribed SpacetimeDB cache.</summary>
public sealed record RiftWorldAdminLiveRow(IReadOnlyDictionary<string, string> Values)
{
    public string Get(string name, string fallback = "")
        => Values.TryGetValue(name, out string? value) && !string.IsNullOrWhiteSpace(value) ? value : fallback;

    public bool GetBool(string name, bool fallback = false)
        => bool.TryParse(Get(name), out bool value) ? value : fallback;

    public ulong GetUInt64(string name, ulong fallback = 0)
        => ulong.TryParse(Get(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong value) ? value : fallback;

    public uint GetUInt32(string name, uint fallback = 0)
        => uint.TryParse(Get(name), NumberStyles.Integer, CultureInfo.InvariantCulture, out uint value) ? value : fallback;
}

/// <summary>
/// A frame-friendly snapshot over the same NetClient-owned subscription cache.
/// Rows are snapshots for rendering only; they are never used as authorization authority.
/// </summary>
public sealed record RiftWorldAdminLiveStateSnapshot(
    string Identity,
    bool Connected,
    bool IsAdmin,
    DateTime CapturedUtc,
    IReadOnlyList<RiftWorldAdminLiveRow> Players,
    IReadOnlyList<RiftWorldAdminLiveRow> Inventory,
    IReadOnlyList<RiftWorldAdminLiveRow> PlayerAbilities,
    IReadOnlyList<RiftWorldAdminLiveRow> Abilities,
    IReadOnlyList<RiftWorldAdminLiveRow> Plots,
    IReadOnlyList<RiftWorldAdminLiveRow> GateMonitors,
    IReadOnlyList<RiftWorldAdminLiveRow> GateRules,
    IReadOnlyList<RiftWorldAdminLiveRow> GatePolicies,
    IReadOnlyList<RiftWorldAdminLiveRow> GateMembers,
    IReadOnlyList<RiftWorldAdminLiveRow> GateInvitations,
    IReadOnlyList<RiftWorldAdminLiveRow> GateAdmissionResults,
    IReadOnlyList<RiftWorldAdminLiveRow> DungeonConfigs,
    IReadOnlyList<RiftWorldAdminLiveRow> DungeonRequests,
    IReadOnlyList<RiftWorldAdminLiveRow> Towns,
    IReadOnlyList<RiftWorldAdminLiveRow> AuctionListings,
    IReadOnlyList<RiftWorldAdminLiveRow> AuctionBids,
    IReadOnlyList<RiftWorldAdminLiveRow> NpcBuyers,
    IReadOnlyList<RiftWorldAdminLiveRow> WorldPlayers,
    IReadOnlyList<RiftWorldAdminLiveRow> WorldEntities,
    IReadOnlyList<RiftWorldAdminLiveRow> WorldCommands,
    IReadOnlyList<RiftWorldAdminLiveRow> MmoEvents,
    IReadOnlyList<RiftWorldAdminLiveRow> PlotAudits,
    IReadOnlyList<RiftWorldAdminLiveRow> GateAudits,
    IReadOnlyList<RiftWorldAdminLiveRow> ModuleManifest)
{
    public RiftWorldAdminLiveRow? CurrentPlayer => Find(Players, "Identity", Identity);
    public RiftWorldAdminLiveRow? FindPlot(string plotId) => Find(Plots, "PlotId", plotId);
    public RiftWorldAdminLiveRow? FindTown(string plotId) => Find(Towns, "PlotId", plotId);
    public RiftWorldAdminLiveRow? FindDungeonConfig(string plotId) => Find(DungeonConfigs, "PlotId", plotId);
    public RiftWorldAdminLiveRow? FindDungeonRequest(string requestId)
        => Find(DungeonRequests, "RequestId", requestId);
    public RiftWorldAdminLiveRow? FindLatestDungeonRequest(string plotId)
        => DungeonRequests.Where(r => EqualsValue(r.Get("PlotId"), plotId))
            .OrderByDescending(r => r.Get("UpdatedAt"), StringComparer.Ordinal)
            .FirstOrDefault();
    public RiftWorldAdminLiveRow? FindLatestAuction(string plotId)
        => AuctionListings.Where(r => EqualsValue(r.Get("PlotId"), plotId))
            .OrderByDescending(r => ParseTicks(r.Get("CreatedUtcTicks")))
            .FirstOrDefault(r => !r.GetBool("IsClosed") && !r.GetBool("WasSettled"))
            ?? AuctionListings.Where(r => EqualsValue(r.Get("PlotId"), plotId))
                .OrderByDescending(r => ParseTicks(r.Get("CreatedUtcTicks"))).FirstOrDefault();
    public IReadOnlyList<RiftWorldAdminLiveRow> GateRulesFor(string plotId)
        => GateRules.Where(r => EqualsValue(r.Get("PlotId"), plotId)).ToArray();
    public IReadOnlyList<RiftWorldAdminLiveRow> GateMembersFor(string plotId)
        => GateMembers.Where(r => EqualsValue(r.Get("PlotId"), plotId)).ToArray();
    public IReadOnlyList<RiftWorldAdminLiveRow> GateInvitationsFor(string plotId)
        => GateInvitations.Where(r => EqualsValue(r.Get("PlotId"), plotId)).ToArray();
    public RiftWorldAdminLiveRow? FindGatePolicy(string plotId) => Find(GatePolicies, "PlotId", plotId);
    public RiftWorldAdminLiveRow? FindGateMonitor(string plotId) => Find(GateMonitors, "PlotId", plotId);
    public RiftWorldAdminLiveRow? FindGateAdmission(string requestId) => Find(GateAdmissionResults, "RequestId", requestId);

    public int InventoryForCurrentPlayer => Inventory.Count(r => EqualsValue(r.Get("Owner"), Identity));
    public int LearnedAbilitiesForCurrentPlayer => PlayerAbilities.Count(r => EqualsValue(r.Get("Owner"), Identity));

    private static RiftWorldAdminLiveRow? Find(IEnumerable<RiftWorldAdminLiveRow> rows, string key, string value)
        => rows.FirstOrDefault(r => EqualsValue(r.Get(key), value));

    private static long ParseTicks(string value)
        => long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long ticks)
            ? ticks : 0L;

    private static bool EqualsValue(string left, string right)
        => string.Equals(NormalizeIdentity(left), NormalizeIdentity(right), StringComparison.OrdinalIgnoreCase);

    internal static string NormalizeIdentity(string value)
        => (value ?? string.Empty).Replace("0x", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();
}

/// <summary>
/// Reads tables from the existing NetClient-owned DbConnection. It does not create
/// a connection or subscription. A 200 ms cache keeps reflection out of every GUI draw.
/// </summary>
public static class RiftWorldAdminLiveStateProjection
{
    private static readonly object Sync = new();
    private static DbConnection? _cachedConnection;
    private static string _cachedIdentity = string.Empty;
    private static bool _cachedSubscriptionReady;
    private static int _refreshIntervalMilliseconds = 300;
    private static DateTime _cachedAtUtc = DateTime.MinValue;
    private static RiftWorldAdminLiveStateSnapshot? _cached;

    public static RiftWorldAdminLiveStateSnapshot Capture(DbConnection? connection, string? identity, bool subscriptionReady)
    {
        string normalizedIdentity = identity ?? string.Empty;
        lock (Sync)
        {
            DateTime now = DateTime.UtcNow;
            if (_cached is not null && ReferenceEquals(_cachedConnection, connection) &&
                string.Equals(_cachedIdentity, normalizedIdentity, StringComparison.OrdinalIgnoreCase) &&
                _cachedSubscriptionReady == subscriptionReady &&
                (now - _cachedAtUtc).TotalMilliseconds < _refreshIntervalMilliseconds)
                return _cached;

            object? db = connection?.Db;
            bool connected = connection is not null && subscriptionReady;
            var snapshot = new RiftWorldAdminLiveStateSnapshot(
                normalizedIdentity,
                connected,
                global::Game3D.RiftWorldAdminSession.CanAdmin,
                now,
                ReadRows(db, "PlayerCharacter", 500),
                ReadRows(db, "InventoryItem", 1000),
                ReadRows(db, "PlayerAbility", 1000),
                ReadRows(db, "AbilityDefinition", 500),
                ReadRows(db, "WorldPlotParcel", 1000),
                ReadRows(db, "WorldPlotGateMonitor", 1000),
                ReadRows(db, "WorldPlotGateRule", 2000),
                ReadRows(db, "WorldPlotGatePolicy", 1000),
                ReadRows(db, "WorldPlotGateMember", 2000),
                ReadRows(db, "WorldPlotGateInvitation", 2000),
                ReadRows(db, "WorldPlotGateAdmissionResult", 1000),
                ReadRows(db, "WorldPlotDungeonConfig", 1000),
                ReadRows(db, "WorldPlotDungeonInstanceRequest", 1000),
                ReadRows(db, "WorldPlotTown", 1000),
                ReadRows(db, "WorldPlotTownAuctionListing", 2000),
                ReadRows(db, "WorldPlotTownAuctionBid", 4000),
                ReadRows(db, "WorldPlotNpcBuyer", 1000),
                ReadRows(db, "WorldPlayer", 2000),
                ReadRows(db, "WorldEntity", 4000),
                ReadRows(db, "WorldCommandLog", 500),
                ReadRows(db, "MmoEventLog", 500),
                ReadRows(db, "WorldPlotAudit", 500),
                ReadRows(db, "WorldPlotGateAudit", 500),
                ReadRows(db, "RiftWorldAdminStudioModule", 250));

            _cachedConnection = connection;
            _cachedIdentity = normalizedIdentity;
            _cachedSubscriptionReady = subscriptionReady;
            _cachedAtUtc = now;
            _cached = snapshot;
            return snapshot;
        }
    }

    public static void SetRefreshInterval(int milliseconds)
    {
        lock (Sync)
        {
            _refreshIntervalMilliseconds = Math.Clamp(milliseconds, 200, 10000);
        }
    }

    public static void Invalidate()
    {
        lock (Sync)
        {
            _cachedConnection = null;
            _cachedIdentity = string.Empty;
            _cachedSubscriptionReady = false;
            _cachedAtUtc = DateTime.MinValue;
            _cached = null;
        }
    }

    private static IReadOnlyList<RiftWorldAdminLiveRow> ReadRows(object? db, string accessor, int maximum)
    {
        try
        {
            object? table = FindTable(db, accessor);
            if (table is null) return Array.Empty<RiftWorldAdminLiveRow>();
            MethodInfo? iter = table.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public)
                .FirstOrDefault(m => m.Name == "Iter" && m.GetParameters().Length == 0);
            if (iter?.Invoke(table, null) is not IEnumerable rows) return Array.Empty<RiftWorldAdminLiveRow>();

            var result = new List<RiftWorldAdminLiveRow>();
            foreach (object? row in rows)
            {
                if (row is null) continue;
                result.Add(ToRow(row));
                if (result.Count >= maximum) break;
            }
            return result;
        }
        catch
        {
            // A missing/private/unavailable table is represented as an empty projection.
            return Array.Empty<RiftWorldAdminLiveRow>();
        }
    }

    private static object? FindTable(object? root, string accessor)
    {
        if (root is null) return null;
        Type type = root.GetType();
        PropertyInfo? direct = type.GetProperty(accessor, BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase);
        if (direct is not null && direct.GetIndexParameters().Length == 0)
        {
            try { return direct.GetValue(root); } catch { }
        }

        // Namespaced SpacetimeDB modules (for example WorldStream) expose tables one level down.
        foreach (PropertyInfo parent in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            if (parent.GetIndexParameters().Length != 0 || parent.PropertyType == typeof(string)) continue;
            object? parentValue;
            try { parentValue = parent.GetValue(root); } catch { continue; }
            if (parentValue is null) continue;
            PropertyInfo? nested = parentValue.GetType().GetProperty(accessor,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase);
            if (nested is null || nested.GetIndexParameters().Length != 0) continue;
            try
            {
                object? value = nested.GetValue(parentValue);
                if (value is not null) return value;
            }
            catch { }
        }
        return null;
    }

    private static RiftWorldAdminLiveRow ToRow(object row)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        Type type = row.GetType();
        foreach (PropertyInfo property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public))
        {
            if (property.GetIndexParameters().Length != 0 || property.GetMethod is null) continue;
            try { values[property.Name] = ScalarText(property.GetValue(row)); } catch { }
        }
        foreach (FieldInfo field in type.GetFields(BindingFlags.Instance | BindingFlags.Public))
        {
            try { values[field.Name] = ScalarText(field.GetValue(row)); } catch { }
        }
        return new RiftWorldAdminLiveRow(values);
    }

    private static string ScalarText(object? value)
    {
        if (value is null) return string.Empty;
        if (value is string text) return text;
        Type type = value.GetType();
        if (type.IsPrimitive || type.IsEnum || value is decimal || value is DateTime || value is Guid)
            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        return value.ToString() ?? string.Empty;
    }
}
