#nullable enable
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

/// <summary>Read-only snapshot of one row in SpacetimeDB's DiskShape table.</summary>
public sealed record DiskShapeSnapshot(
    ulong Id,
    string Kind,
    uint? Radius,
    uint? Width,
    uint? Height,
    string RawData,
    object? NativeData);

/// <summary>
/// Two-way lifecycle bridge for root-level DiskShapeJson circle/rectangle files.
/// Local JSON is the source of truth for rows managed by this bridge:
/// create/update a JSON file -> idempotent database upsert; delete a JSON file ->
/// delete the linked row. Remote rows are mirrored to DiskShapeJson/Remote.
///
/// The bridge reuses RiftWorldAdminGameHost's existing DbConnection and its
/// SubscribeToAllTables subscription. It never creates or disposes a connection.
/// </summary>
public sealed class DiskShapeJsonBridge : IDisposable
{
    private const string SourcePrefix = "diskshape-json:";
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(6);
    private static readonly TimeSpan DeleteGracePeriod = TimeSpan.FromSeconds(12);

    private readonly object _host;
    private readonly object _connection;
    private readonly object _database;
    private readonly object _reducers;
    private readonly object _sourceLinkTable;
    private readonly string _jsonRoot;
    private readonly string _remoteRoot;
    private readonly Action<string> _log;
    private readonly Dictionary<string, DateTime> _retryAt = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _fileErrors = new(StringComparer.OrdinalIgnoreCase);
    private readonly DateTime _createdUtc = DateTime.UtcNow;

    private IReadOnlyList<DiskShapeSnapshot> _snapshot = Array.Empty<DiskShapeSnapshot>();
    private string _lastSnapshotFingerprint = string.Empty;
    private DateTime _nextPollUtc = DateTime.MinValue;
    private bool _readyLogged;
    private bool _disposed;

    public IReadOnlyList<DiskShapeSnapshot> Snapshot => _snapshot;
    public event Action<IReadOnlyList<DiskShapeSnapshot>>? SnapshotChanged;

    public DiskShapeJsonBridge(object existingGameHost, string jsonRoot, Action<string>? logger = null)
    {
        _host = existingGameHost ?? throw new ArgumentNullException(nameof(existingGameHost));
        if (string.IsNullOrWhiteSpace(jsonRoot))
            throw new ArgumentException("DiskShapeJson root folder is required.", nameof(jsonRoot));

        _jsonRoot = Path.GetFullPath(jsonRoot);
        _remoteRoot = Path.Combine(_jsonRoot, "Remote");
        _log = logger ?? Console.WriteLine;

        if (!Directory.Exists(_jsonRoot))
            throw new DirectoryNotFoundException("DiskShapeJson folder was not found: " + _jsonRoot);

        _connection = FindExistingConnection(_host);
        _database = GetRequiredMember(_connection, "Db");
        _reducers = GetRequiredMember(_connection, "Reducers");
        _sourceLinkTable = GetRequiredMember(_database, "DiskShapeSourceLink");

        _log("[DISKSHAPE] CRUD bridge attached to the existing Game3D SpacetimeDB connection.");
        _log("[DISKSHAPE] Existing DiskShape rows and append-only reducers are preserved.");
        _log("[DISKSHAPE] JSON root: " + _jsonRoot);
    }

    /// <summary>Call once per Game3D frame from the existing admin frame driver.</summary>
    public void Tick()
    {
        if (_disposed)
            return;

        DateTime now = DateTime.UtcNow;
        if (now < _nextPollUtc)
            return;
        _nextPollUtc = now + PollInterval;

        if (!HasConnectionStarted())
            return;

        if (!_readyLogged)
        {
            _readyLogged = true;
            _log("[DISKSHAPE] Existing database connection is available; synchronizing JSON files.");
        }

        try
        {
            HashSet<string> currentSourceKeys = ImportOrUpdateLocalFiles(now);
            if (now - _createdUtc >= DeleteGracePeriod)
                DeleteRemovedLocalFiles(currentSourceKeys, now);

            RefreshRemoteSnapshot();
        }
        catch (Exception ex)
        {
            _log("[DISKSHAPE ERROR] " + ex.GetBaseException().Message);
        }
    }

    private HashSet<string> ImportOrUpdateLocalFiles(DateTime now)
    {
        var activeKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string[] files = Directory.GetFiles(_jsonRoot, "*.json", SearchOption.TopDirectoryOnly)
            .Where(path => !Path.GetFileName(path).StartsWith(".", StringComparison.Ordinal))
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        foreach (string file in files)
        {
            string sourceKey = MakeSourceKey(file);
            // Keep a present-but-invalid JSON file from accidentally triggering a delete.
            activeKeys.Add(sourceKey);

            try
            {
                string json = File.ReadAllText(file, Encoding.UTF8);
                if (!TryParseShape(json, out string shapeType, out uint radius, out uint width, out uint height))
                    continue;

                string sourceHash = ComputeHash(json);
                object? existingLink = FindSourceLink(sourceKey);
                if (existingLink is not null &&
                    string.Equals(ReadStringMember(existingLink, "SourceHash"), sourceHash, StringComparison.Ordinal))
                {
                    _retryAt.Remove(sourceKey);
                    _fileErrors.Remove(file);
                    continue;
                }

                if (_retryAt.TryGetValue(sourceKey, out DateTime retryAt) && now < retryAt)
                    continue;

                InvokeReducer("UpsertDiskShapeFromJson", sourceKey, sourceHash, shapeType, radius, width, height);
                _retryAt[sourceKey] = now + RetryInterval;
                _log($"[DISKSHAPE UPSERT REQUESTED] {Path.GetFileName(file)} ({shapeType}). The stable source key prevents duplicate rows on retry.");
                _fileErrors.Remove(file);
            }
            catch (Exception ex)
            {
                string message = ex.GetBaseException().Message;
                if (!_fileErrors.TryGetValue(file, out string? previous) || !string.Equals(previous, message, StringComparison.Ordinal))
                {
                    _fileErrors[file] = message;
                    _log("[DISKSHAPE FILE ERROR] " + Path.GetFileName(file) + ": " + message);
                }
            }
        }

        return activeKeys;
    }

    private void DeleteRemovedLocalFiles(HashSet<string> activeKeys, DateTime now)
    {
        foreach (object link in IterateSourceLinks())
        {
            string? sourceKey = ReadStringMember(link, "SourceKey");
            if (string.IsNullOrWhiteSpace(sourceKey) ||
                !sourceKey.StartsWith(SourcePrefix, StringComparison.OrdinalIgnoreCase) ||
                activeKeys.Contains(sourceKey))
                continue;

            if (_retryAt.TryGetValue(sourceKey, out DateTime retryAt) && now < retryAt)
                continue;

            InvokeReducer("DeleteDiskShapeFromJson", sourceKey);
            _retryAt[sourceKey] = now + RetryInterval;
            _log("[DISKSHAPE DELETE REQUESTED] Local JSON file no longer exists: " + sourceKey);
        }
    }

    private void RefreshRemoteSnapshot()
    {
        object table = GetRequiredMember(_database, "DiskShape");
        object? result = InvokeNoArgumentMethod(table, "Iter");
        if (result is not IEnumerable rows)
            throw new InvalidOperationException("Db.DiskShape.Iter() did not return an enumerable row collection.");

        var current = new List<DiskShapeSnapshot>();
        foreach (object row in rows)
        {
            object? idValue = GetMemberValue(row, "Id");
            object? data = GetMemberValue(row, "Data");
            if (idValue is null)
                continue;
            current.Add(CreateSnapshot(Convert.ToUInt64(idValue, CultureInfo.InvariantCulture), data));
        }

        current.Sort((left, right) => left.Id.CompareTo(right.Id));
        ExportRemoteRows(current);
        string fingerprint = string.Join("\n", current.Select(item =>
            $"{item.Id}|{item.Kind}|{item.Radius}|{item.Width}|{item.Height}|{item.RawData}"));

        if (!string.Equals(fingerprint, _lastSnapshotFingerprint, StringComparison.Ordinal))
        {
            _lastSnapshotFingerprint = fingerprint;
            _snapshot = current.AsReadOnly();
            try { SnapshotChanged?.Invoke(_snapshot); }
            catch (Exception ex) { _log("[DISKSHAPE LISTENER ERROR] " + ex.GetBaseException().Message); }
            _log($"[DISKSHAPE CACHE] {_snapshot.Count} row(s) in the subscribed DiskShape table.");
        }
    }

    private object? FindSourceLink(string sourceKey)
    {
        object index = GetRequiredMember(_sourceLinkTable, "SourceKey");
        MethodInfo method = index.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .FirstOrDefault(candidate => candidate.Name == "Find" && candidate.GetParameters().Length == 1)
            ?? throw new MissingMethodException(index.GetType().FullName, "Find(string)");
        return method.Invoke(index, new object[] { sourceKey });
    }

    private IEnumerable<object> IterateSourceLinks()
    {
        object? value = InvokeNoArgumentMethod(_sourceLinkTable, "Iter");
        if (value is not IEnumerable rows)
            throw new InvalidOperationException("DiskShapeSourceLink.Iter() did not return rows.");
        foreach (object row in rows)
            yield return row;
    }

    private static bool TryParseShape(string json, out string type, out uint radius, out uint width, out uint height)
    {
        type = string.Empty;
        radius = width = height = 0;
        using JsonDocument document = JsonDocument.Parse(json);
        JsonElement root = document.RootElement;
        type = ReadString(root, "type")?.Trim().ToLowerInvariant() ?? string.Empty;

        if (type == "circle")
        {
            radius = ReadUInt32(root, "radius");
            if (radius == 0) throw new InvalidDataException("Circle radius must be greater than zero.");
            return true;
        }
        if (type == "rectangle" || type == "rect")
        {
            width = ReadUInt32(root, "width");
            height = ReadUInt32(root, "height");
            if (width == 0 || height == 0) throw new InvalidDataException("Rectangle width and height must be greater than zero.");
            type = "rectangle";
            return true;
        }
        return false;
    }

    private static DiskShapeSnapshot CreateSnapshot(ulong id, object? data)
    {
        if (data is null)
            return new DiskShapeSnapshot(id, "unknown", null, null, null, "null", null);

        object variant = ResolveShapeVariant(data) ?? data;
        string kind = GetKind(variant.GetType().Name);
        uint? radius = TryReadUInt32(variant, "Radius");
        uint? width = TryReadUInt32(variant, "Width");
        uint? height = TryReadUInt32(variant, "Height");
        string raw = SafeSerialize(data);

        if (kind == "unknown" && FindConcreteVariant(data) is { } nested)
        {
            kind = GetKind(nested.GetType().Name);
            radius = TryReadUInt32(nested, "Radius");
            width = TryReadUInt32(nested, "Width");
            height = TryReadUInt32(nested, "Height");
        }
        return new DiskShapeSnapshot(id, kind, radius, width, height, raw, data);
    }

    private static string GetKind(string typeName) =>
        typeName.Contains("Circle", StringComparison.OrdinalIgnoreCase) ? "circle" :
        typeName.Contains("Rect", StringComparison.OrdinalIgnoreCase) ? "rectangle" : "unknown";

    private static object? ResolveShapeVariant(object data)
    {
        MethodInfo? method = data.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .FirstOrDefault(candidate => candidate.Name == "ToUnion" && candidate.GetParameters().Length == 0);
        if (method is null) return null;
        try { return method.Invoke(data, null); }
        catch { return null; }
    }

    private static object? FindConcreteVariant(object root)
    {
        var queue = new Queue<(object Value, int Depth)>();
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        queue.Enqueue((root, 0));
        while (queue.Count > 0)
        {
            var (value, depth) = queue.Dequeue();
            if (!seen.Add(value)) continue;
            string name = value.GetType().Name;
            if (GetKind(name) != "unknown") return value;
            if (depth >= 4 || value is string || value.GetType().IsPrimitive || value.GetType().IsEnum) continue;

            foreach (PropertyInfo property in value.GetType().GetProperties(BindingFlags.Instance | BindingFlags.Public))
            {
                if (!property.CanRead || property.GetIndexParameters().Length != 0) continue;
                try
                {
                    object? nested = property.GetValue(value);
                    if (nested is not null && nested is not string) queue.Enqueue((nested, depth + 1));
                }
                catch { }
            }
            foreach (FieldInfo field in value.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                try
                {
                    object? nested = field.GetValue(value);
                    if (nested is not null && nested is not string) queue.Enqueue((nested, depth + 1));
                }
                catch { }
            }
        }
        return null;
    }

    private void ExportRemoteRows(IReadOnlyList<DiskShapeSnapshot> rows)
    {
        Directory.CreateDirectory(_remoteRoot);
        var expected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (DiskShapeSnapshot row in rows)
        {
            object payload = row.Kind switch
            {
                "circle" when row.Radius.HasValue => new { id = row.Id, source = "SpacetimeDB", type = "circle", radius = row.Radius.Value },
                "rectangle" when row.Width.HasValue && row.Height.HasValue => new { id = row.Id, source = "SpacetimeDB", type = "rectangle", width = row.Width.Value, height = row.Height.Value },
                _ => new { id = row.Id, source = "SpacetimeDB", type = "unknown", data = row.RawData }
            };
            string name = "diskshape_" + row.Id.ToString(CultureInfo.InvariantCulture) + ".json";
            expected.Add(name);
            WriteFileIfChanged(Path.Combine(_remoteRoot, name), JsonSerializer.Serialize(payload, new JsonSerializerOptions { WriteIndented = true }));
        }

        // Remote is a generated mirror, so remove stale mirror files when server rows are deleted.
        foreach (string path in Directory.GetFiles(_remoteRoot, "diskshape_*.json", SearchOption.TopDirectoryOnly))
        {
            if (!expected.Contains(Path.GetFileName(path)))
            {
                try { File.Delete(path); }
                catch (Exception ex) { _log("[DISKSHAPE MIRROR DELETE ERROR] " + ex.Message); }
            }
        }
    }

    private void InvokeReducer(string reducerName, params object[] values)
    {
        MethodInfo? method = _reducers.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .Where(candidate => string.Equals(candidate.Name, reducerName, StringComparison.Ordinal))
            .FirstOrDefault(candidate => candidate.GetParameters().Length == values.Length);
        if (method is null)
            throw new MissingMethodException(_reducers.GetType().FullName, reducerName + " (" + values.Length + " arguments). Regenerate Game3D module_bindings.");

        ParameterInfo[] parameters = method.GetParameters();
        object?[] converted = new object?[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            Type target = Nullable.GetUnderlyingType(parameters[i].ParameterType) ?? parameters[i].ParameterType;
            converted[i] = target.IsInstanceOfType(values[i]) ? values[i] : Convert.ChangeType(values[i], target, CultureInfo.InvariantCulture);
        }
        try { method.Invoke(_reducers, converted); }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            throw new InvalidOperationException("Reducer " + reducerName + " could not be sent: " + ex.InnerException.Message, ex.InnerException);
        }
    }

    private bool HasConnectionStarted()
    {
        string[] flags = { "SubscriptionReady", "_subscriptionReady", "IsSubscribed", "_isSubscribed", "IsConnected", "_isConnected", "Connected", "_connected", "IsActive", "_isActive" };
        bool? hostFlag = TryFindBooleanFlag(_host, flags);
        if (hostFlag.HasValue) return hostFlag.Value;
        bool? connectionFlag = TryFindBooleanFlag(_connection, flags);
        if (connectionFlag.HasValue) return connectionFlag.Value;
        return DateTime.UtcNow - _createdUtc >= TimeSpan.FromSeconds(4);
    }

    private static string MakeSourceKey(string file) => SourcePrefix + Path.GetFileName(file).ToLowerInvariant();

    private static string ComputeHash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private static object FindExistingConnection(object host)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        for (Type? type = host.GetType(); type is not null; type = type.BaseType)
        {
            foreach (FieldInfo field in type.GetFields(flags | BindingFlags.DeclaredOnly))
            {
                if (!field.FieldType.Name.Contains("DbConnection", StringComparison.OrdinalIgnoreCase) && !field.Name.Contains("connection", StringComparison.OrdinalIgnoreCase)) continue;
                object? value = null;
                try { value = field.GetValue(host); } catch { }
                if (value is not null && IsDbConnection(value)) return value;
            }
            foreach (PropertyInfo property in type.GetProperties(flags | BindingFlags.DeclaredOnly))
            {
                if (!property.CanRead || property.GetIndexParameters().Length != 0) continue;
                if (!property.PropertyType.Name.Contains("DbConnection", StringComparison.OrdinalIgnoreCase) && !property.Name.Contains("connection", StringComparison.OrdinalIgnoreCase)) continue;
                object? value = null;
                try { value = property.GetValue(host); } catch { }
                if (value is not null && IsDbConnection(value)) return value;
            }
        }
        throw new InvalidOperationException("Could not find RiftWorldAdminGameHost's existing SpacetimeDB DbConnection. No new connection was created.");
    }

    private static bool IsDbConnection(object value) =>
        value.GetType().Name.Contains("DbConnection", StringComparison.OrdinalIgnoreCase) ||
        (value.GetType().FullName?.Contains("SpacetimeDB", StringComparison.OrdinalIgnoreCase) == true && value.GetType().Name.Contains("Connection", StringComparison.OrdinalIgnoreCase));

    private static object? InvokeNoArgumentMethod(object target, string name)
    {
        MethodInfo method = target.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .FirstOrDefault(candidate => candidate.Name == name && candidate.GetParameters().Length == 0)
            ?? throw new MissingMethodException(target.GetType().FullName, name + "()");
        return method.Invoke(target, null);
    }

    private static object GetRequiredMember(object target, string name) =>
        GetMemberValue(target, name) ?? throw new MissingMemberException(target.GetType().FullName, name);

    private static object? GetMemberValue(object target, string name)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.IgnoreCase;
        for (Type? type = target.GetType(); type is not null; type = type.BaseType)
        {
            PropertyInfo? property = type.GetProperty(name, flags | BindingFlags.DeclaredOnly);
            if (property is not null && property.CanRead && property.GetIndexParameters().Length == 0)
            {
                try { return property.GetValue(target); } catch { }
            }
            FieldInfo? field = type.GetField(name, flags | BindingFlags.DeclaredOnly);
            if (field is not null)
            {
                try { return field.GetValue(target); } catch { }
            }
        }
        return null;
    }

    private static string? ReadStringMember(object target, string name)
    {
        object? value = GetMemberValue(target, name);
        return value?.ToString();
    }

    private static bool? TryFindBooleanFlag(object target, IReadOnlyList<string> names)
    {
        foreach (string name in names)
            if (GetMemberValue(target, name) is bool value) return value;
        return null;
    }

    private static string? ReadString(JsonElement root, string propertyName)
    {
        if (TryGetPropertyIgnoreCase(root, propertyName, out JsonElement value) && value.ValueKind == JsonValueKind.String)
            return value.GetString();
        return null;
    }

    private static uint ReadUInt32(JsonElement root, string propertyName)
    {
        if (TryGetPropertyIgnoreCase(root, propertyName, out JsonElement value) && value.ValueKind == JsonValueKind.Number && value.TryGetUInt32(out uint result))
            return result;
        throw new InvalidDataException("Shape JSON must contain a valid unsigned integer '" + propertyName + "'.");
    }

    private static bool TryGetPropertyIgnoreCase(JsonElement root, string name, out JsonElement value)
    {
        if (root.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty property in root.EnumerateObject())
            {
                if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }
        }
        value = default;
        return false;
    }

    private static uint? TryReadUInt32(object source, string name)
    {
        object? value = GetMemberValue(source, name);
        if (value is null) return null;
        try { return Convert.ToUInt32(value, CultureInfo.InvariantCulture); }
        catch { return null; }
    }

    private static string SafeSerialize(object value)
    {
        try { return JsonSerializer.Serialize(value, value.GetType()); }
        catch { return value.ToString() ?? value.GetType().Name; }
    }

    private static void WriteFileIfChanged(string destination, string contents)
    {
        if (File.Exists(destination))
        {
            try { if (string.Equals(File.ReadAllText(destination, Encoding.UTF8), contents, StringComparison.Ordinal)) return; }
            catch { }
        }
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        string temporary = destination + ".tmp-" + Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture);
        File.WriteAllText(temporary, contents, new UTF8Encoding(false));
        File.Move(temporary, destination, true);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        SnapshotChanged = null;
        // The existing Game3D host owns _connection. Never dispose or disconnect it here.
    }
}
