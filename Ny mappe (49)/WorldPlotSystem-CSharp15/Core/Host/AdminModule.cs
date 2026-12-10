namespace RiftWorld.WorldPlots;

/// <summary>
/// The dynamic admin editor logic. An admin panel (the Game3D editor, a console, a web page) talks only to this module:
/// read the state, switch modules on or off, change limits, save and load. Changes apply to the next command and are
/// announced on the event bus as PlotSettingsChanged, so other modules can react.
/// Gate rules, prices, locks and dungeons are edited through the normal commands, which already check admin rights.
/// </summary>
public sealed class AdminModule(PlotModuleContext ctx) : PlotModule(ctx)
{
    public override string Name => "Admin";

    public PlotAdminState GetState() => Ctx.Settings.Snapshot();

    public async ValueTask<WorldPlotResult> SetModuleEnabledAsync(string module, bool enabled, PlotActor actor, CancellationToken ct = default)
    {
        if (!actor.IsAdmin) return PlotOutcome.Reject(PlotFailure.AdminRequired, "Administrator permission required.");
        if (!Ctx.Settings.IsKnown(module)) return PlotOutcome.Reject(PlotFailure.InvalidRequest, $"Unknown module \"{module}\".");
        if (!enabled && string.Equals(module, Name, StringComparison.OrdinalIgnoreCase))
            return PlotOutcome.Reject(PlotFailure.InvalidRequest, "The Admin module cannot disable itself.");
        Ctx.Settings.SetEnabled(module, enabled);
        await AnnounceAsync(actor, $"{module} {(enabled ? "enabled" : "disabled")}", ct);
        return PlotOutcome.Ok($"{module} {(enabled ? "enabled" : "disabled")}.");
    }

    public async ValueTask<WorldPlotResult> SetMaxJsonBytesAsync(int bytes, PlotActor actor, CancellationToken ct = default)
    {
        if (!actor.IsAdmin) return PlotOutcome.Reject(PlotFailure.AdminRequired, "Administrator permission required.");
        if (!Ctx.Settings.SetMaxJsonBytes(bytes))
            return PlotOutcome.Reject(PlotFailure.InvalidRequest, $"Limit must be between {PlotSettings.MinJsonBytes} and {PlotSettings.MaxJsonBytesLimit} bytes.");
        await AnnounceAsync(actor, $"MaxJsonBytes = {bytes}", ct);
        return PlotOutcome.Ok($"Object data limit is now {bytes} bytes.");
    }

    /// <summary>Saves the current settings. Called by the code that hosts the game, not by players.</summary>
    public async ValueTask SaveAsync(string path, CancellationToken ct = default) =>
        await File.WriteAllTextAsync(path, Ctx.Settings.ToJson(), ct);

    /// <summary>Loads settings if the file exists. Returns false when the file is missing or not valid.</summary>
    public async ValueTask<bool> LoadAsync(string path, CancellationToken ct = default) =>
        File.Exists(path) && Ctx.Settings.TryLoadJson(await File.ReadAllTextAsync(path, ct));

    private ValueTask AnnounceAsync(PlotActor actor, string what, CancellationToken ct) =>
        Ctx.Events.PublishAsync(new PlotSettingsChanged(actor.Identity, what, Ctx.Settings.Snapshot()), ct);
}
