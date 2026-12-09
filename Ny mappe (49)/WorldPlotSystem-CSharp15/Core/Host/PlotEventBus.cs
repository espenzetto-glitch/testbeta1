namespace RiftWorld.WorldPlots;

/// <summary>Marker for everything the submodules tell each other.</summary>
public interface IPlotEvent { }

/// <summary>A command finished, with its outcome. The monitor module listens to this.</summary>
public sealed record PlotCommandCompleted(PlotActor Actor, WorldPlotCommand Command, WorldPlotResult Result) : IPlotEvent;

/// <summary>An object was saved on the server. The streaming module spawns or updates it in the running world.</summary>
public sealed record PlotObjectSaved(PlotObjectData Item) : IPlotEvent;

public sealed record PlotObjectRemoved(string PlotId, string ObjectId) : IPlotEvent;

public sealed record PlotBlueprintLoaded(string PlotId, string BlueprintId) : IPlotEvent;

public sealed record PlotSceneOpenRequested(string PlotId, string SceneId) : IPlotEvent;

public sealed record PlotChunkRefreshRequested(string SceneId, int ChunkX, int ChunkZ) : IPlotEvent;

/// <summary>
/// The async channel between submodules. Publishing awaits every subscriber, one after another in the order they
/// subscribed, so the result of a command is only returned after the world and the monitor have reacted.
/// A subscriber that throws is reported through HandlerFailed and never fails the command that caused the event;
/// cancellation is passed on.
/// </summary>
public sealed class PlotEventBus
{
    private readonly object _lock = new();
    private readonly Dictionary<Type, List<Func<object, CancellationToken, ValueTask>>> _handlers = new();

    /// <summary>Raised with the event type and the exception when a subscriber fails.</summary>
    public event Action<Type, Exception>? HandlerFailed;

    public IDisposable Subscribe<T>(Func<T, CancellationToken, ValueTask> handler) where T : IPlotEvent
    {
        ArgumentNullException.ThrowIfNull(handler);
        Func<object, CancellationToken, ValueTask> wrapped = (e, ct) => handler((T)e, ct);
        lock (_lock)
        {
            if (!_handlers.TryGetValue(typeof(T), out var list))
            {
                list = new List<Func<object, CancellationToken, ValueTask>>();
                _handlers[typeof(T)] = list;
            }
            list.Add(wrapped);
        }
        return new Subscription(() =>
        {
            lock (_lock)
            {
                if (_handlers.TryGetValue(typeof(T), out var l)) l.Remove(wrapped);
            }
        });
    }

    public async ValueTask PublishAsync<T>(T evt, CancellationToken ct = default) where T : IPlotEvent
    {
        Func<object, CancellationToken, ValueTask>[] snapshot;
        lock (_lock)
        {
            snapshot = _handlers.TryGetValue(typeof(T), out var list)
                ? list.ToArray()
                : Array.Empty<Func<object, CancellationToken, ValueTask>>();
        }

        foreach (var handler in snapshot)
        {
            try
            {
                await handler(evt!, ct);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                try { HandlerFailed?.Invoke(typeof(T), ex); } catch (Exception) { /* a faulty error listener must not break anything */ }
            }
        }
    }

    private sealed class Subscription(Action remove) : IDisposable
    {
        private Action? _remove = remove;
        public void Dispose() => Interlocked.Exchange(ref _remove, null)?.Invoke();
    }
}
