#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using SpacetimeDB;
using SpacetimeDB.Types;

namespace Game3D.RiftWorldDynamicAdmin;

public sealed record RiftWorldAdminReducerOutcome(
    string ReducerName,
    string CorrelationId,
    string Status,
    string Message,
    DateTime AtUtc);

/// <summary>
/// Attaches reducer callbacks to the existing DbConnection's generated Reducers object.
/// It never ticks, subscribes tables, opens a socket or replaces an existing callback.
/// </summary>
public static class RiftWorldAdminReducerOutcomeMonitor
{
    private sealed record Pending(string CorrelationId, string EditorId, string Summary, DateTime QueuedAtUtc);
    private sealed record Attached(EventInfo Event, Delegate Handler);

    private static readonly object Sync = new();
    private static readonly Dictionary<string, ConcurrentQueue<Pending>> PendingByReducer = new(StringComparer.Ordinal);
    private static readonly List<Attached> AttachedHandlers = new();
    private static readonly string[] ReducerNames =
    {
        "AdminSetWorldRules", "AdminSetAbilityEnabled", "AdminSpawnExtraWave",
        "OwnerSetWorldPlotGateMember", "OwnerRemoveWorldPlotGateMember", "OwnerUpsertWorldPlotGateRule",
        "OwnerDeleteWorldPlotGateRule", "OwnerConfigureWorldPlotGateMonitor", "OwnerSaveWorldPlotGatePolicy",
        "ConfigureWorldPlotDungeon", "RequestWorldPlotGateAdmission",
        "RequestWorldPlotDungeonInstance", "AwardWorldPlotTownExperience", "DamageWorldPlotTownBuilding",
        "PlaceWorldPlotTownBid", "SeedWorldPlotNpcBuyers", "RunWorldPlotTownNpcAuction",
        "SettleExpiredWorldPlotTownAuction", "ProcessWorldPlotTownAuctionTick",
        "PublishRiftWorldAsyncEvent", "SetRiftWorldAdminStudioModuleEnabled", "UpsertRiftWorldAdminStudioModule"
    };

    private const int MaximumPendingPerReducer = 64;
    private static DbConnection? _connection;
    private static string _attachStatus = "Reducer confirmation callbacks not attached.";

    public static event Action<RiftWorldAdminReducerOutcome>? OutcomeReceived;
    public static string AttachStatus => _attachStatus;

    public static void Attach(DbConnection? connection)
    {
        lock (Sync)
        {
            if (ReferenceEquals(_connection, connection)) return;
            DetachCore();
            _connection = connection;
            if (connection is null)
            {
                _attachStatus = "Waiting for the shared connection.";
                return;
            }

            object reducers = connection.Reducers;
            int attached = 0;
            foreach (string reducerName in ReducerNames)
            {
                EventInfo? reducerEvent = reducers.GetType().GetEvent("On" + reducerName,
                    BindingFlags.Instance | BindingFlags.Public);
                if (reducerEvent?.EventHandlerType is null) continue;
                try
                {
                    Delegate handler = CreateHandler(reducerEvent.EventHandlerType, reducerName);
                    reducerEvent.AddEventHandler(reducers, handler);
                    AttachedHandlers.Add(new Attached(reducerEvent, handler));
                    attached++;
                }
                catch (Exception ex)
                {
                    Console.Error.WriteLine("[RIFTWORLD WORKSPACE] Could not attach reducer callback " + reducerName + ": " + ex.Message);
                }
            }
            _attachStatus = attached == 0
                ? "No matching generated reducer callback events were found. Live table snapshots remain active."
                : "Reducer result callbacks attached: " + attached + "/" + ReducerNames.Length + ".";
        }
    }

    public static string RecordQueued(string reducerName, string editorId, string summary)
    {
        string correlation = Guid.NewGuid().ToString("N");
        lock (Sync)
        {
            if (!PendingByReducer.TryGetValue(reducerName, out ConcurrentQueue<Pending>? queue))
            {
                queue = new ConcurrentQueue<Pending>();
                PendingByReducer.Add(reducerName, queue);
            }
            while (queue.Count >= MaximumPendingPerReducer && queue.TryDequeue(out _)) { }
            queue.Enqueue(new Pending(correlation, editorId, summary, DateTime.UtcNow));
        }
        return correlation;
    }

    public static void Reset()
    {
        lock (Sync)
        {
            PendingByReducer.Clear();
        }
    }

    private static Delegate CreateHandler(Type delegateType, string reducerName)
    {
        MethodInfo invoke = delegateType.GetMethod("Invoke")
            ?? throw new InvalidOperationException("Reducer callback delegate has no Invoke method.");
        ParameterInfo[] signature = invoke.GetParameters();
        if (signature.Length == 0)
            throw new InvalidOperationException("Reducer callback has no event context parameter.");
        ParameterExpression[] parameters = signature
            .Select((p, i) => Expression.Parameter(p.ParameterType, p.Name ?? "arg" + i))
            .ToArray();
        MethodInfo target = typeof(RiftWorldAdminReducerOutcomeMonitor).GetMethod(
            nameof(HandleReducerEvent), BindingFlags.Static | BindingFlags.NonPublic)!;
        MethodCallExpression body = Expression.Call(target,
            Expression.Constant(reducerName),
            Expression.Convert(parameters[0], typeof(object)));
        return Expression.Lambda(delegateType, body, parameters).Compile();
    }

    private static void HandleReducerEvent(string reducerName, object context)
    {
        object? reducerEvent = ReadMember(context, "Event");
        object? statusObject = ReadMember(reducerEvent, "Status");
        string statusText = statusObject?.ToString() ?? statusObject?.GetType().Name ?? "UnknownResult";
        string normalized = statusText.Contains("Committed", StringComparison.OrdinalIgnoreCase) ? "COMMITTED" :
            statusText.Contains("Failed", StringComparison.OrdinalIgnoreCase) ? "REJECTED" :
            statusText.Contains("Unknown", StringComparison.OrdinalIgnoreCase) ? "UNKNOWN" : "RESULT";
        string reason = ReadFailureReason(statusObject);
        string message = normalized switch
        {
            "COMMITTED" => reducerName + " committed on SpacetimeDB.",
            "REJECTED" => reducerName + " rejected by SpacetimeDB: " + reason,
            "UNKNOWN" => reducerName + " result is unknown; do not blindly retry.",
            _ => reducerName + " returned: " + statusText
        };

        Pending? pending = null;
        lock (Sync)
        {
            if (PendingByReducer.TryGetValue(reducerName, out ConcurrentQueue<Pending>? queue))
                queue.TryDequeue(out pending);
        }
        if (pending is not null && !string.IsNullOrWhiteSpace(pending.Summary) && normalized == "COMMITTED")
            message += " " + pending.Summary;

        var result = new RiftWorldAdminReducerOutcome(
            reducerName,
            pending?.CorrelationId ?? "external:" + Guid.NewGuid().ToString("N"),
            normalized,
            message,
            DateTime.UtcNow);
        try { OutcomeReceived?.Invoke(result); }
        catch (Exception ex) { Console.Error.WriteLine("[RIFTWORLD WORKSPACE] Outcome UI callback failed: " + ex.Message); }
    }

    private static string ReadFailureReason(object? status)
    {
        if (status is null) return "No failure detail supplied.";
        foreach (string name in new[] { "Reason", "Error", "Value", "Message" })
        {
            object? value = ReadMember(status, name);
            if (value is not null) return value.ToString() ?? "Reducer failed.";
        }
        string text = status.ToString() ?? string.Empty;
        int open = text.IndexOf('(');
        int close = text.LastIndexOf(')');
        return open >= 0 && close > open ? text.Substring(open + 1, close - open - 1) : text;
    }

    private static object? ReadMember(object? target, string name)
    {
        if (target is null) return null;
        Type type = target.GetType();
        try
        {
            PropertyInfo? property = type.GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase);
            if (property is not null && property.GetIndexParameters().Length == 0) return property.GetValue(target);
            FieldInfo? field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase);
            return field?.GetValue(target);
        }
        catch { return null; }
    }

    private static void DetachCore()
    {
        if (_connection is not null)
        {
            object reducers = _connection.Reducers;
            foreach (Attached attached in AttachedHandlers)
            {
                try { attached.Event.RemoveEventHandler(reducers, attached.Handler); } catch { }
            }
        }
        AttachedHandlers.Clear();
        _connection = null;
    }
}
