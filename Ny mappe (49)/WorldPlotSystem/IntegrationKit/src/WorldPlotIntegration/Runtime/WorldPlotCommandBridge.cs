namespace RiftWorld.WorldPlots.Runtime;

/// <summary>
/// Type-safe adapter for the project's existing WorldPlotCommand C# 15 union.
/// Instantiate WorldPlotCommandBridge&lt;WorldPlotCommand&gt; and pass the existing
/// union values. This intentionally does not declare a second command union.
/// </summary>
public interface IWorldPlotCommandDispatcher<in TCommand>
{
    ValueTask DispatchAsync(TCommand command, CancellationToken cancellationToken = default);
}

public sealed class WorldPlotCommandBridge<TCommand>
{
    private readonly IWorldPlotCommandDispatcher<TCommand> _dispatcher;

    public WorldPlotCommandBridge(IWorldPlotCommandDispatcher<TCommand> dispatcher) =>
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));

    public ValueTask SendAsync(TCommand existingWorldPlotCommand, CancellationToken cancellationToken = default) =>
        _dispatcher.DispatchAsync(existingWorldPlotCommand, cancellationToken);
}
