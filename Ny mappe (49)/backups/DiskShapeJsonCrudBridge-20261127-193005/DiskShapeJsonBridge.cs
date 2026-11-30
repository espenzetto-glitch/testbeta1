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

/// <summary>
/// Snapshot of a row in the existing SpacetimeDB DiskShape table.
/// NativeData preserves the generated client value for consumers that need the
/// original generated ShapeData / union object.
/// </summary>
public sealed record DiskShapeSnapshot(
    ulong Id,
    string Kind,
    uint? Radius,
    uint? Width,
    uint? Height,
    string RawData,
    object? NativeData);

/// <summary>
/// Bridges the user's existing root-level DiskShapeJson circle_*.json and
/// rectangle_*.json files to the existing SpacetimeDB connection owned by
/// RiftWorldAdminGameHost.
///
/// Important design choices:
/// - Does not create, connect, disconnect, or dispose a DbConnection.
/// - Does not create another SpacetimeDB subscription. It uses the host's
///   existing SubscribeToAllTables subscription and Db.DiskShape client cache.
/// - Invokes the already-generated AddCircle and AddRectangle reducers.
/// - Does not modify the original JSON files. Imported-file hashes are tracked
///   in .diskshape-spacetime-imports.json, and database rows are mirrored into
///   a separate Remote subfolder.
/// - Calls Tick() on the existing Game3D frame thread.
/// </summary>
public sealed class DiskShapeJsonBridge : IDisposable
{
    private readonly object _host;
    private readonly object _connection;
    private readonly object _reducers;
    private readonly string _jsonRoot;
    private readonly string _remoteRoot;
    private readonly string _stateFile;
    private readonly Action<string> _log;
    private readonly HashSet<string> _importedHashes;
    private readonly DateTime _createdUtc = DateTime.UtcNow;
    private readonly JsonSerializerOptions _jsonOptions = new() { WriteIndented = true };

    private IReadOnlyList<DiskShapeSnapshot> _snapshot = Array.Empty<DiskShapeSnapshot>();
    private string _lastSnapshotFingerprint = string.Empty;
    private DateTime _nextPollUtc = DateTime.MinValue;
    private bool _readyLogged;
    private bool _disposed;
    private bool _readErrorLogged;

    public IReadOnlyList<DiskShapeSnapshot> Snapshot => _snapshot;
    public event Action<IReadOnlyList<DiskShapeSnapshot>>? SnapshotChanged;

    public DiskShapeJsonBridge(object existingGameHost, string jsonRoot, Action<string>? logger = null)
    {
        _host = existingGameHost ?? throw new ArgumentNullException(nameof(existingGameHost));
        if (string.IsNullOrWhiteSpace(jsonRoot))
            throw new ArgumentException("DiskShapeJson root folder is required.", nameof(jsonRoot));

        _jsonRoot = Path.GetFullPath(jsonRoot);
        _remoteRoot = Path.Combine(_jsonRoot, "Remote");
        _stateFile = Path.Combine(_jsonRoot, ".diskshape-spacetime-imports.json");
        _log = logger ?? Console.WriteLine;

        if (!Directory.Exists(_jsonRoot))
            throw new DirectoryNotFoundException("DiskShapeJson folder was not found: " + _jsonRoot);

        _connection = FindExistingConnection(_host);
        _reducers = GetRequiredMember(_connection, "Reducers");
        _importedHashes = LoadImportState(_stateFile);

        _log("[DISKSHAPE] Bridge attached to the existing Game3D SpacetimeDB connection. No second connection or subscription was created.");
        _log("[DISKSHAPE] Source folder: " + _jsonRoot);
    }

    /// <summary>Call once per engine frame from the existing RiftWorldAdminFrameDriver callback.</summary>
    public void Tick()
    {
        if (_disposed)
            return;

        DateTime now = DateTime.UtcNow;
        if (now < _nextPollUtc)
            return;
        _nextPollUtc = now.AddSeconds(1);

        if (!HasConnectionStarted())
            return;

        if (!_readyLogged)
        {
            _readyLogged = true;
            _log("[DISKSHAPE] Connection is available; checking local JSON and subscribed DiskShape rows.");
        }

        try
        {
            ImportChangedLocalFiles();
            RefreshRemoteSnapshot();
            _readErrorLogged = false;
        }
        catch (Exception ex)
        {
            if (!_readErrorLogged)
            {
                _readErrorLogged = true;
                _log("[DISKSHAPE ERROR] " + ex.GetBaseException().Message);
            }
        }
    }

    private bool HasConnectionStarted()
    {
        // Prefer a real status flag exposed by the existing host/connection.
        // If this SDK/host version exposes no such flag, use a short startup grace
        // period; Connect() has already been called before this bridge is created.
        string[] names =
        {
            "SubscriptionReady", "_subscriptionReady", "IsSubscribed", "_isSubscribed",
            "IsConnected", "_isConnected", "Connected", "_connected", "IsActive", "_isActive"
        };

        bool? hostFlag = TryFindBooleanFlag(_host, names);
        if (hostFlag.HasValue)
            return hostFlag.Value;

        bool? connectionFlag = TryFindBooleanFlag(_connection, names);
        if (connectionFlag.HasValue)
            return connectionFlag.Value;

        return DateTime.UtcNow - _createdUtc >= TimeSpan.FromSeconds(4);
    }

    private void ImportChangedLocalFiles()
    {
        // Only the root-level circle/rectangle JSON files represent DiskShape rows.
        // Events, Inventory, Monsters, Players and Rifts are separate datasets and
        // are deliberately not imported into this table.
        string[] files = Directory.GetFiles(_jsonRoot, "*.json", SearchOption.TopDirectoryOnly)
            .Where(path => !Path.GetFileName(path).StartsWith(".", StringComparison.Ordinal))
            .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        foreach (string file in files)
        {
            string json = File.ReadAllText(file, Encoding.UTF8);
            string hash = ComputeHash(Path.GetFileName(file) + "\n" + json);
            if (_importedHashes.Contains(hash))
                continue;

            using JsonDocument document = JsonDocument.Parse(json);
            JsonElement root = document.RootElement;
            string type = ReadString(root, "type")?.Trim().ToLowerInvariant() ?? string.Empty;

            if (type == "circle")
            {
                uint radius = ReadUInt32(root, "radius");
                InvokeReducer("AddCircle", radius);
                _log($"[DISKSHAPE IMPORT QUEUED] {Path.GetFileName(file)} -> AddCircle(radius={radius}).");
            }
            else if (type == "rectangle" || type == "rect")
            {
                uint width = ReadUInt32(root, "width");
                uint height = ReadUInt32(root, "height");
                InvokeReducer("AddRectangle", width, height);
                _log($"[DISKSHAPE IMPORT QUEUED] {Path.GetFileName(file)} -> AddRectangle({width}, {height}).");
            }
            else
            {
                // Leave non-shape JSON untouched and do not mark it as imported.
                continue;
            }

            // These existing reducers append rows (AutoInc IDs); they do not update
            // or delete an existing row. A changed source file therefore creates a
            // new database row on the next import.
            _importedHashes.Add(hash);
            SaveImportState(_stateFile, _importedHashes);
        }
    }

    private void RefreshRemoteSnapshot()
    {
        object database = GetRequiredMember(_connection, "Db");
        object table = GetRequiredMember(database, "DiskShape");
        MethodInfo iter = table.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .FirstOrDefault(method => method.Name == "Iter" && method.GetParameters().Length == 0)
            ?? throw new MissingMethodException(table.GetType().FullName, "Iter()");

        object? result = iter.Invoke(table, null);
        if (result is not IEnumerable rows)
            throw new InvalidOperationException("Db.DiskShape.Iter() did not return an enumerable row collection.");

        var current = new List<DiskShapeSnapshot>();
        foreach (object row in rows)
        {
            object? idValue = GetMemberValue(row, "Id");
            object? data = GetMemberValue(row, "Data");
            if (idValue is null)
                continue;

            ulong id = Convert.ToUInt64(idValue, CultureInfo.InvariantCulture);
            current.Add(CreateSnapshot(id, data));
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

            _log($"[DISKSHAPE CACHE] {_snapshot.Count} row(s) available from the subscribed SpacetimeDB DiskShape table.");
        }
    }

    private static DiskShapeSnapshot CreateSnapshot(ulong id, object? data)
    {
        if (data is null)
            return new DiskShapeSnapshot(id, "unknown", null, null, null, "null", null);

        object variant = ResolveShapeVariant(data) ?? data;
        string name = variant.GetType().Name;
        string kind = name.Contains("Circle", StringComparison.OrdinalIgnoreCase) ? "circle"
            : name.Contains("Rect", StringComparison.OrdinalIgnoreCase) ? "rectangle"
            : "unknown";

        uint? radius = TryReadUInt32(variant, "Radius");
        uint? width = TryReadUInt32(variant, "Width");
        uint? height = TryReadUInt32(variant, "Height");
        string raw = SafeSerialize(data);

        if (kind == "unknown")
        {
            // Some generated union wrappers expose the concrete variant as a nested
            // property rather than a ToUnion() method. Search that object graph.
            object? nested = FindConcreteVariant(data);
            if (nested is not null)
            {
                name = nested.GetType().Name;
                kind = name.Contains("Circle", StringComparison.OrdinalIgnoreCase) ? "circle"
                    : name.Contains("Rect", StringComparison.OrdinalIgnoreCase) ? "rectangle"
                    : "unknown";
                radius = TryReadUInt32(nested, "Radius");
                width = TryReadUInt32(nested, "Width");
                height = TryReadUInt32(nested, "Height");
            }
        }

        return new DiskShapeSnapshot(id, kind, radius, width, height, raw, data);
    }

    private static object? ResolveShapeVariant(object data)
    {
        MethodInfo? method = data.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .FirstOrDefault(candidate => candidate.Name == "ToUnion" && candidate.GetParameters().Length == 0);
        if (method is null)
            return null;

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
            (object value, int depth) = queue.Dequeue();
            if (!seen.Add(value))
                continue;

            string typeName = value.GetType().Name;
            if (typeName.Contains("CircleShape", StringComparison.OrdinalIgnoreCase) ||
                typeName.Contains("RectShape", StringComparison.OrdinalIgnoreCase) ||
                typeName.Equals("CircleShape", StringComparison.OrdinalIgnoreCase) ||
                typeName.Equals("RectShape", StringComparison.OrdinalIgnoreCase))
                return value;

            if (depth >= 4 || value is string || value.GetType().IsPrimitive || value.GetType().IsEnum)
                continue;

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public;
            foreach (PropertyInfo property in value.GetType().GetProperties(flags))
            {
                if (!property.CanRead || property.GetIndexParameters().Length != 0)
                    continue;
                object? nested;
                try { nested = property.GetValue(value); }
                catch { continue; }
                if (nested is not null && nested is not string)
                    queue.Enqueue((nested, depth + 1));
            }

            foreach (FieldInfo field in value.GetType().GetFields(flags))
            {
                object? nested;
                try { nested = field.GetValue(value); }
                catch { continue; }
                if (nested is not null && nested is not string)
                    queue.Enqueue((nested, depth + 1));
            }
        }

        return null;
    }

    private void ExportRemoteRows(IReadOnlyList<DiskShapeSnapshot> rows)
    {
        Directory.CreateDirectory(_remoteRoot);
        foreach (DiskShapeSnapshot row in rows)
        {
            object payload = row.Kind switch
            {
                "circle" when row.Radius.HasValue => new
                {
                    id = row.Id,
                    source = "SpacetimeDB",
                    type = "circle",
                    radius = row.Radius.Value
                },
                "rectangle" when row.Width.HasValue && row.Height.HasValue => new
                {
                    id = row.Id,
                    source = "SpacetimeDB",
                    type = "rectangle",
                    width = row.Width.Value,
                    height = row.Height.Value
                },
                _ => new
                {
                    id = row.Id,
                    source = "SpacetimeDB",
                    type = "unknown",
                    data = row.RawData
                }
            };

            string destination = Path.Combine(_remoteRoot, "diskshape_" + row.Id.ToString(CultureInfo.InvariantCulture) + ".json");
            WriteFileIfChanged(destination, JsonSerializer.Serialize(payload, _jsonOptions));
        }
    }

    private void InvokeReducer(string reducerName, params object[] values)
    {
        MethodInfo? method = _reducers.GetType().GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .Where(candidate => string.Equals(candidate.Name, reducerName, StringComparison.Ordinal))
            .FirstOrDefault(candidate => candidate.GetParameters().Length == values.Length);

        if (method is null)
            throw new MissingMethodException(_reducers.GetType().FullName, reducerName + "(" + values.Length + " arguments)");

        ParameterInfo[] parameters = method.GetParameters();
        object?[] converted = new object?[values.Length];
        for (int i = 0; i < values.Length; i++)
        {
            Type targetType = Nullable.GetUnderlyingType(parameters[i].ParameterType) ?? parameters[i].ParameterType;
            converted[i] = targetType.IsInstanceOfType(values[i])
                ? values[i]
                : Convert.ChangeType(values[i], targetType, CultureInfo.InvariantCulture);
        }

        try
        {
            object? invocation = method.Invoke(_reducers, converted);
            if (invocation is System.Threading.Tasks.Task task)
            {
                // Current generated reducers are normally fire-and-forget. Preserve
                // diagnostics if this SDK version returns a Task instead.
                task.ContinueWith(completed =>
                {
                    if (completed.IsFaulted && completed.Exception is not null)
                        _log("[DISKSHAPE REDUCER ERROR] " + completed.Exception.GetBaseException().Message);
                }, System.Threading.Tasks.TaskScheduler.Default);
            }
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            throw new InvalidOperationException("Reducer " + reducerName + " failed to send: " + ex.InnerException.Message, ex.InnerException);
        }
    }

    private static object FindExistingConnection(object host)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        for (Type? type = host.GetType(); type is not null; type = type.BaseType)
        {
            foreach (FieldInfo field in type.GetFields(flags | BindingFlags.DeclaredOnly))
            {
                if (!field.FieldType.Name.Contains("DbConnection", StringComparison.OrdinalIgnoreCase) &&
                    !field.Name.Contains("connection", StringComparison.OrdinalIgnoreCase))
                    continue;
                object? value;
                try { value = field.GetValue(host); }
                catch { continue; }
                if (value is not null && IsDbConnection(value))
                    return value;
            }

            foreach (PropertyInfo property in type.GetProperties(flags | BindingFlags.DeclaredOnly))
            {
                if (!property.CanRead || property.GetIndexParameters().Length != 0)
                    continue;
                if (!property.PropertyType.Name.Contains("DbConnection", StringComparison.OrdinalIgnoreCase) &&
                    !property.Name.Contains("connection", StringComparison.OrdinalIgnoreCase))
                    continue;
                object? value;
                try { value = property.GetValue(host); }
                catch { continue; }
                if (value is not null && IsDbConnection(value))
                    return value;
            }
        }

        throw new InvalidOperationException(
            "Could not locate the existing SpacetimeDB DbConnection on RiftWorldAdminGameHost. " +
            "Expected its connection field/property to have a DbConnection type or a name containing 'connection'. " +
            "No new connection was created.");
    }

    private static bool IsDbConnection(object value) =>
        value.GetType().Name.Contains("DbConnection", StringComparison.OrdinalIgnoreCase) ||
        (value.GetType().FullName?.Contains("SpacetimeDB", StringComparison.OrdinalIgnoreCase) == true &&
         value.GetType().Name.Contains("Connection", StringComparison.OrdinalIgnoreCase));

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
                try { return property.GetValue(target); }
                catch { }
            }

            FieldInfo? field = type.GetField(name, flags | BindingFlags.DeclaredOnly);
            if (field is not null)
            {
                try { return field.GetValue(target); }
                catch { }
            }
        }
        return null;
    }

    private static bool? TryFindBooleanFlag(object target, IReadOnlyList<string> names)
    {
        foreach (string name in names)
        {
            object? value = GetMemberValue(target, name);
            if (value is bool flag)
                return flag;
        }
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

    private static uint? TryReadUInt32(object source, string propertyName)
    {
        object? value = GetMemberValue(source, propertyName);
        if (value is null)
            return null;
        try { return Convert.ToUInt32(value, CultureInfo.InvariantCulture); }
        catch { return null; }
    }

    private static string SafeSerialize(object value)
    {
        try { return JsonSerializer.Serialize(value, value.GetType()); }
        catch { return value.ToString() ?? value.GetType().Name; }
    }

    private static string ComputeHash(string value)
    {
        byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes(value));
        return Convert.ToHexString(bytes);
    }

    private static HashSet<string> LoadImportState(string path)
    {
        try
        {
            if (!File.Exists(path))
                return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string[]? values = JsonSerializer.Deserialize<string[]>(File.ReadAllText(path, Encoding.UTF8));
            return new HashSet<string>(values ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        }
        catch
        {
            // Preserve the original JSON files. A corrupt import-state file is
            // renamed rather than silently overwritten, then import can resume.
            try
            {
                string damaged = path + ".damaged-" + DateTime.UtcNow.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                File.Move(path, damaged, true);
            }
            catch { }
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    private void SaveImportState(string path, HashSet<string> hashes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string json = JsonSerializer.Serialize(hashes.OrderBy(item => item, StringComparer.Ordinal).ToArray(), _jsonOptions);
        WriteFileIfChanged(path, json);
    }

    private static void WriteFileIfChanged(string destination, string contents)
    {
        if (File.Exists(destination))
        {
            try
            {
                if (string.Equals(File.ReadAllText(destination, Encoding.UTF8), contents, StringComparison.Ordinal))
                    return;
            }
            catch { }
        }

        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        string temporary = destination + ".tmp-" + Guid.NewGuid().ToString("N", CultureInfo.InvariantCulture);
        File.WriteAllText(temporary, contents, new UTF8Encoding(false));
        File.Move(temporary, destination, true);
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        SnapshotChanged = null;
        // Deliberately do not dispose _connection: RiftWorldAdminGameHost/Program.cs owns it.
    }
}
