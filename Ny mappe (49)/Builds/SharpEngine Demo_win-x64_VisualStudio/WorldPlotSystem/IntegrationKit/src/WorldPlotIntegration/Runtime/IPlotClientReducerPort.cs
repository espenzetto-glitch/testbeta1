using RiftWorld.WorldPlots.Domain;

namespace RiftWorld.WorldPlots.Runtime;

/// <summary>
/// Adapter boundary for the generated SpacetimeDB C# bindings. Implement this
/// by forwarding to the actual generated connection.Reducers methods; the
/// generated method names are intentionally not guessed in this package.
/// </summary>
public interface IPlotClientReducerPort
{
    ValueTask PurchasePlotAsync(string plotId, CancellationToken cancellationToken = default);
    ValueTask PlaceObjectAsync(PlacePlotObjectRequest request, CancellationToken cancellationToken = default);
    ValueTask MoveObjectAsync(string plotId, string objectId, PlotPosition position, PlotRotation rotation, double scale, CancellationToken cancellationToken = default);
    ValueTask DeleteObjectAsync(string plotId, string objectId, CancellationToken cancellationToken = default);
    ValueTask InviteCollaboratorAsync(string plotId, string identity, PlotPermission permission, CancellationToken cancellationToken = default);
    ValueTask RemoveCollaboratorAsync(string plotId, string identity, CancellationToken cancellationToken = default);
    ValueTask SaveBlueprintAsync(string plotId, string blueprintId, string name, CancellationToken cancellationToken = default);
    ValueTask LoadBlueprintAsync(string plotId, string blueprintId, CancellationToken cancellationToken = default);
}
