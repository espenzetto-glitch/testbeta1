namespace RiftWorld.WorldPlots;

// What an admin can do. One union, one exhaustive switch in PlotAdminController.Apply.
public sealed record ToggleModule(string Module, bool Enable);
public sealed record ApplyDataLimit(int Bytes);
public sealed record ResetPlotSettings();

public union PlotAdminAction(ToggleModule, ApplyDataLimit, ResetPlotSettings);

// What the panel shows. Any renderer (3D editor panel, 2D HUD, web, console) draws these rows with one exhaustive switch.
public sealed record SectionRow(string Title);
public sealed record ModuleRow(string Name, bool Enabled, string Description, bool Editable);
public sealed record LimitRow(int Bytes, int Min, int Max, bool Editable);
public sealed record FeedRow(string Time, bool Ok, string Text);
public sealed record NoteRow(string Text);

public union PlotAdminRow(SectionRow, ModuleRow, LimitRow, FeedRow, NoteRow);

/// <summary>
/// The logic behind the admin panel, with no drawing code in it: it builds the rows to show and applies the actions the
/// admin picks. Because it does not know about any engine, the same controller feeds the 3D editor panel and the 2D HUD.
/// </summary>
public sealed class PlotAdminController(PlotSettings settings, PlotActivityLog log)
{
    private static readonly Dictionary<string, string> Descriptions = new()
    {
        [PlotModuleNames.Ownership] = "Buy plots, prices, sale and lock",
        [PlotModuleNames.Building] = "Place, move and delete objects, blueprints",
        [PlotModuleNames.Collaboration] = "Invite friends to build",
        [PlotModuleNames.Gates] = "Gate monitor and rules",
        [PlotModuleNames.Dungeons] = "Dungeon setup and instances",
        [PlotModuleNames.TownEconomy] = "Town experience and auctions",
        [PlotModuleNames.Streaming] = "Open scenes, refresh chunks",
    };

    /// <summary>Raised after an action changed the settings, so the host can save them.</summary>
    public event Action? SettingsChanged;

    public IReadOnlyList<PlotAdminRow> BuildRows(bool isAdmin, int feedCount = 10)
    {
        var rows = new List<PlotAdminRow>
        {
            new SectionRow("Modules"),
            new NoteRow(isAdmin
                ? "Click a module to switch it on or off. It applies to the next command."
                : "Administrator login required to change modules.")
        };

        var state = settings.Snapshot();
        foreach (var m in state.Modules)
        {
            if (m.Name is PlotModuleNames.Admin or PlotModuleNames.Monitor) continue; // no player commands to switch
            rows.Add(new ModuleRow(m.Name, m.Enabled, Descriptions.GetValueOrDefault(m.Name, ""), isAdmin));
        }

        rows.Add(new SectionRow("Limits"));
        rows.Add(new LimitRow(state.MaxJsonBytes, PlotSettings.MinJsonBytes, PlotSettings.MaxJsonBytesLimit, isAdmin));

        rows.Add(new SectionRow("Activity"));
        var recent = log.Recent(null, feedCount);
        if (recent.Count == 0) rows.Add(new NoteRow("No plot commands yet this session."));
        foreach (var e in recent)
            rows.Add(new FeedRow(e.Time.ToLocalTime().ToString("HH:mm:ss"), e.Result is PlotAccepted,
                $"{e.Command}{(e.PlotId.Length > 0 ? " " + e.PlotId : "")}: {e.Result.Describe()}"));
        return rows;
    }

    public WorldPlotResult Apply(PlotAdminAction action, PlotActor actor)
    {
        if (!actor.IsAdmin) return PlotOutcome.Reject(PlotFailure.AdminRequired, "Administrator permission required.");

        var result = action switch
        {
            ToggleModule t => Toggle(t),
            ApplyDataLimit l => SetLimit(l.Bytes),
            ResetPlotSettings => Reset()
        };
        if (result is PlotAccepted) SettingsChanged?.Invoke();
        return result;
    }

    private WorldPlotResult Toggle(ToggleModule t)
    {
        if (!settings.IsKnown(t.Module)) return PlotOutcome.Reject(PlotFailure.InvalidRequest, $"Unknown module \"{t.Module}\".");
        if (t.Module is PlotModuleNames.Admin or PlotModuleNames.Monitor)
            return PlotOutcome.Reject(PlotFailure.InvalidRequest, $"The {t.Module} module cannot be switched.");
        settings.SetEnabled(t.Module, t.Enable);
        return PlotOutcome.Ok($"{t.Module} {(t.Enable ? "enabled" : "disabled")}.");
    }

    private WorldPlotResult SetLimit(int bytes) =>
        settings.SetMaxJsonBytes(bytes)
            ? PlotOutcome.Ok($"Object data limit is now {bytes} bytes.")
            : PlotOutcome.Reject(PlotFailure.InvalidRequest, $"Limit must be between {PlotSettings.MinJsonBytes} and {PlotSettings.MaxJsonBytesLimit} bytes.");

    private WorldPlotResult Reset()
    {
        settings.ResetToDefaults();
        return PlotOutcome.Ok("Settings reset to defaults.");
    }
}
