using System.Text.Json;

namespace RiftWorld.WorldPlots;

public sealed record PlotModuleState(string Name, bool Enabled);

/// <summary>What an admin panel shows: every module with its on/off state, and the live limits.</summary>
public sealed record PlotAdminState(IReadOnlyList<PlotModuleState> Modules, int MaxJsonBytes);

/// <summary>Published on the event bus whenever an admin changes a setting.</summary>
public sealed record PlotSettingsChanged(string ActorId, string What, PlotAdminState State) : IPlotEvent;

/// <summary>
/// Settings that can change while the game runs: which modules are enabled and the payload limit.
/// Thread-safe. Modules read it on every command, so a change applies to the next command with no restart.
/// </summary>
public sealed class PlotSettings(WorldPlotOptions? initial = null)
{
    public const int MinJsonBytes = 256, MaxJsonBytesLimit = 1_000_000;

    private readonly object _lock = new();
    private readonly List<string> _known = new();
    private readonly HashSet<string> _disabled = new(StringComparer.OrdinalIgnoreCase);
    private int _maxJsonBytes = (initial ?? new WorldPlotOptions()).MaxJsonBytes;

    public int MaxJsonBytes { get { lock (_lock) return _maxJsonBytes; } }

    public bool IsEnabled(string module) { lock (_lock) return !_disabled.Contains(module); }

    public void Register(string module) { lock (_lock) { if (!_known.Contains(module, StringComparer.OrdinalIgnoreCase)) _known.Add(module); } }

    public bool IsKnown(string module) { lock (_lock) return _known.Contains(module, StringComparer.OrdinalIgnoreCase); }

    /// <summary>False when the module is unknown. Returns true when applied (even if it was already in that state).</summary>
    public bool SetEnabled(string module, bool enabled)
    {
        lock (_lock)
        {
            if (!_known.Contains(module, StringComparer.OrdinalIgnoreCase)) return false;
            if (enabled) _disabled.Remove(module); else _disabled.Add(module);
            return true;
        }
    }

    /// <summary>False when the value is outside the allowed range.</summary>
    public bool SetMaxJsonBytes(int value)
    {
        if (value is < MinJsonBytes or > MaxJsonBytesLimit) return false;
        lock (_lock) _maxJsonBytes = value;
        return true;
    }

    /// <summary>All modules on, default data limit.</summary>
    public void ResetToDefaults()
    {
        lock (_lock) { _disabled.Clear(); _maxJsonBytes = new WorldPlotOptions().MaxJsonBytes; }
    }

    public PlotAdminState Snapshot()
    {
        lock (_lock)
            return new PlotAdminState(_known.Select(n => new PlotModuleState(n, !_disabled.Contains(n))).ToList(), _maxJsonBytes);
    }

    private sealed record Stored(int MaxJsonBytes, string[] DisabledModules);

    public string ToJson()
    {
        lock (_lock)
            return JsonSerializer.Serialize(new Stored(_maxJsonBytes, _disabled.OrderBy(x => x).ToArray()), new JsonSerializerOptions { WriteIndented = true });
    }

    /// <summary>Applies stored settings. Unknown module names and out-of-range values are ignored. Returns false when the text is not valid settings JSON.</summary>
    public bool TryLoadJson(string json)
    {
        try
        {
            var stored = JsonSerializer.Deserialize<Stored>(json);
            if (stored is null) return false;
            SetMaxJsonBytes(stored.MaxJsonBytes);
            lock (_lock)
            {
                _disabled.Clear();
                foreach (var m in stored.DisabledModules ?? Array.Empty<string>())
                    if (_known.Contains(m, StringComparer.OrdinalIgnoreCase)) _disabled.Add(m);
            }
            return true;
        }
        catch (JsonException) { return false; }
    }
}
