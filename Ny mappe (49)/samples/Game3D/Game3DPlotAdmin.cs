#nullable enable
using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using RiftWorld.Net;
using RiftWorld.WorldPlots;
using RiftWorld.WorldPlots.Runtime;
using SharpEngine.Graphics3D.Editor;

namespace Game3D;

/// <summary>
/// The dynamic admin layer for the in-game plot system.
///  - Wrap(...) puts a gate in front of the existing Game3DWorldPlotCommandDispatcher: a command whose module an
///    administrator has switched off is refused at once, and every command lands in a live activity feed.
///  - DrawPanel(...) is the admin editor: module switches, the object-data limit and the feed. It is drawn under the plot panel.
/// The existing server calls are untouched. Settings are saved next to the game in RiftWorldPlotSettings.json.
/// </summary>
public static class Game3DPlotAdmin
{
    private static readonly object Sync = new();
    private static PlotSettings? _settings;
    private static readonly PlotActivityLog Log = new(200);
    private static string _limitText = "";
    private static string _status = "";
    private static readonly string SettingsPath = Path.Combine(AppContext.BaseDirectory, "RiftWorldPlotSettings.json");

    public static PlotSettings Settings
    {
        get
        {
            lock (Sync)
            {
                if (_settings is not null) return _settings;
                var s = new PlotSettings();
                foreach (string name in PlotModuleNames.All) s.Register(name);
                try { if (File.Exists(SettingsPath)) s.TryLoadJson(File.ReadAllText(SettingsPath)); }
                catch (Exception ex) { Console.Error.WriteLine("[PLOT ADMIN] Could not read settings: " + ex.Message); }
                _limitText = s.MaxJsonBytes.ToString();
                return _settings = s;
            }
        }
    }

    public static IWorldPlotCommandDispatcher<WorldPlotCommand> Wrap(IWorldPlotCommandDispatcher<WorldPlotCommand> inner) =>
        new GatedDispatcher(inner);

    private static PlotActor CurrentActor() =>
        new((NetClient.Current?.Identity ?? "local").ToLowerInvariant(), RiftWorldAdminSession.CanAdmin);

    private static void Save()
    {
        try { File.WriteAllText(SettingsPath, Settings.ToJson()); }
        catch (Exception ex) { _status = "Could not save settings: " + ex.Message; }
    }

    private sealed class GatedDispatcher(IWorldPlotCommandDispatcher<WorldPlotCommand> inner) : IWorldPlotCommandDispatcher<WorldPlotCommand>
    {
        public async ValueTask DispatchAsync(WorldPlotCommand command, CancellationToken cancellationToken = default)
        {
            PlotActor actor = CurrentActor();
            string module = PlotModuleNames.For(command);
            if (!Settings.IsEnabled(module))
            {
                string message = $"The {module} module is switched off by an administrator.";
                await Log.WriteAsync(actor, command, PlotOutcome.Reject(PlotFailure.Unavailable, message), cancellationToken);
                throw new InvalidOperationException(message);
            }

            try
            {
                await inner.DispatchAsync(command, cancellationToken);
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                await Log.WriteAsync(actor, command, PlotOutcome.Reject(PlotFailure.InvalidRequest, ex.Message), cancellationToken);
                throw;
            }
            await Log.WriteAsync(actor, command, PlotOutcome.Ok("sent to the server"), cancellationToken);
        }
    }

    public static void DrawPanel(PanelBuilder ui)
    {
        ui.Separator();
        ui.Heading("PLOT ADMIN  /  LIVE MODULES");

        if (!RiftWorldAdminSession.CanAdmin)
        {
            ui.Dim("Administrator login required to change modules. The activity feed below is visible to everyone.");
        }
        else
        {
            ui.Dim("Switch a module off and its commands are refused at once. No restart needed. Settings are saved automatically.");
            foreach (PlotModuleState module in Settings.Snapshot().Modules)
            {
                if (module.Name == PlotModuleNames.Admin || module.Name == PlotModuleNames.Monitor)
                    continue; // these two have no player commands to switch
                bool enabled = module.Enabled;
                ui.Toggle(module.Name + " module", ref enabled);
                if (enabled != module.Enabled)
                {
                    Settings.SetEnabled(module.Name, enabled);
                    Save();
                    _status = module.Name + (enabled ? " enabled." : " disabled.");
                }
            }

            ui.Text("Object data limit (bytes)", ref _limitText);
            if (ui.Button("APPLY DATA LIMIT"))
            {
                if (int.TryParse(_limitText, out int bytes) && Settings.SetMaxJsonBytes(bytes))
                {
                    Save();
                    _status = "Data limit is now " + bytes + " bytes.";
                }
                else
                {
                    _status = $"Limit must be a number between {PlotSettings.MinJsonBytes} and {PlotSettings.MaxJsonBytesLimit}.";
                }
            }
        }

        if (_status.Length > 0) ui.Dim(_status);

        ui.Separator();
        ui.Heading("PLOT ACTIVITY (LIVE)");
        var recent = Log.Recent(null, 12);
        if (recent.Count == 0) ui.Dim("No plot commands yet this session.");
        foreach (PlotActivity entry in recent) ui.Label(entry.ToString());
    }
}
