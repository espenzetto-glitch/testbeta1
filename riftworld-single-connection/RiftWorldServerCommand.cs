#nullable enable
using System;
using SpacetimeDB;

// One C# 15 server-side command union for the extension modules that live in
// this repository. Public SpacetimeDB reducers remain scalar wire endpoints;
// their validated command records are routed through this shared union.
public sealed record RiftWorldAdminStudioServerCommandEnvelope(
    RiftWorldAdminStudioServerCommand Command);

public sealed record RiftWorldTownEconomyServerCommandEnvelope(
    WorldPlotTownEconomyServerCommand Command);

public union RiftWorldServerCommand(
    RiftWorldAdminStudioServerCommandEnvelope,
    RiftWorldTownEconomyServerCommandEnvelope);

public static partial class Module
{
    private static void DispatchRiftWorldServerCommand(
        ReducerContext ctx,
        RiftWorldServerCommand command)
    {
        switch (command)
        {
            case RiftWorldAdminStudioServerCommandEnvelope admin:
                DispatchRiftWorldAdminStudioCommand(ctx, admin.Command);
                break;

            case RiftWorldTownEconomyServerCommandEnvelope town:
                DispatchWorldPlotTownEconomyCommand(ctx, town.Command);
                break;

            default:
                throw new Exception("Unsupported RiftWorld server command.");
        }
    }
}
