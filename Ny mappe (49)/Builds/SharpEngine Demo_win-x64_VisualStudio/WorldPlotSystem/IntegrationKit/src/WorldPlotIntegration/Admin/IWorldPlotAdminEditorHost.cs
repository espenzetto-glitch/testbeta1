namespace RiftWorld.WorldPlots.Admin;

public sealed record WorldPlotAdminActionDescriptor(string Id, string Label, string Description);

/// <summary>
/// Small extension point for RiftWorldAdminEditorScript. Implement this with
/// the existing dynamic admin panel API; it does not replace the existing editor.
/// </summary>
public interface IWorldPlotAdminEditorHost
{
    void RegisterSection(string sectionName, IReadOnlyList<WorldPlotAdminActionDescriptor> actions);
}

public static class WorldPlotAdminPanelRegistration
{
    public static void Register(IWorldPlotAdminEditorHost host)
    {
        ArgumentNullException.ThrowIfNull(host);
        host.RegisterSection("Player Plots", new[]
        {
            new WorldPlotAdminActionDescriptor("plot.inspect", "Inspect plot", "Show owner, price, bounds, revision and placed objects."),
            new WorldPlotAdminActionDescriptor("plot.set-price", "Set plot price", "Change the plot sale price in gold."),
            new WorldPlotAdminActionDescriptor("plot.set-lock", "Lock / unlock plot", "Temporarily prevent player building and purchases."),
            new WorldPlotAdminActionDescriptor("plot.set-bounds", "Edit plot bounds", "Change parcel bounds and anchor chunk."),
            new WorldPlotAdminActionDescriptor("plot.refresh-chunk", "Refresh plot chunk", "Reconcile plot objects with the currently loaded chunk."),
            new WorldPlotAdminActionDescriptor("plot.rollback", "Rollback revision", "Restore a previously saved plot revision after server-side validation.")
        });
    }
}
