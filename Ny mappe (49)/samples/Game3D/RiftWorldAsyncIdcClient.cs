#nullable enable
using System;
using System.Linq;
using System.Reflection;
using SpacetimeDB;

using SpacetimeDB.Types;
namespace Game3D;

/// <summary>
/// Game3D-facing Async IDC publisher. It reuses the existing shared admin
/// connection and invokes the generated reducer binding by name so this file
/// remains compatible with the repository's existing generated bindings until
/// they are regenerated from the upgraded main module.
/// </summary>
public static class RiftWorldAsyncIdcClient
{
    public static RiftWorldCommandResult Publish(string eventType, string payload)
    {
        if (string.IsNullOrWhiteSpace(eventType))
            return RiftWorldCommandResult.Rejected("AsyncIDC", "Event type is required.");
        if (payload is null || payload.Length > 16384)
            return RiftWorldCommandResult.Rejected("AsyncIDC", "Payload must not exceed 16 KB.");

        return RiftWorldCommandBus.Dispatch(
            new AdminPublishAsyncWorldEventCommand(eventType, payload));
    }

    internal static void InvokePublish(DbConnection connection, string eventType, string payload)
    {
        ArgumentNullException.ThrowIfNull(connection);

        object reducers = connection.Reducers;
        MethodInfo? reducer = reducers.GetType()
            .GetMethods(BindingFlags.Instance | BindingFlags.Public)
            .FirstOrDefault(method =>
                string.Equals(method.Name, "PublishRiftWorldAsyncEvent", StringComparison.Ordinal) &&
                method.GetParameters().Length == 2);

        if (reducer is null)
        {
            throw new InvalidOperationException(
                "The generated SpacetimeDB client bindings do not contain PublishRiftWorldAsyncEvent. " +
                "Run spacetime generate after publishing the upgraded RiftWorld module, then rebuild Game3D.");
        }

        try
        {
            reducer.Invoke(reducers, new object?[] { eventType, payload });
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            throw new InvalidOperationException(ex.InnerException.Message, ex.InnerException);
        }
    }
}
