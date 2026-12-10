#nullable enable
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using RiftWorld.Net;
using RiftWorld.WorldPlots;
using RiftWorld.WorldPlots.Runtime;
using SharpEngine.Graphics3D.Editor;

namespace Game3D;

/// <summary>
/// The in-game plot admin layer.
///  - Wrap(...) puts a gate in front of Game3DWorldPlotCommandDispatcher: a command whose module an administrator switched off
///    is refused at once, and every command lands in a live activity feed. The existing server calls are untouched.
///  - Controller holds the panel logic (rows out, actions in). It knows nothing about drawing, so this file draws it in the
///    3D editor (DrawPanel) and PlotAdminHud2D.cs draws the same rows for 2D scenes.
/// Settings are saved next to the game in RiftWorldPlotSettings.json.
/// </summary>
public static class Game3DPlotAdmin
{
    private static readonly object Sync = new();
    private static PlotSettings? _settings;
    private static PlotAdminController? _controller;
    private static readonly PlotActivityLog Log = new(200);
    private static readonly string SettingsPath = Path.Combine(AppContext.BaseDirectory, "RiftWorldPlotSettings.json");
    private static string _limitText = "";
    private static string _status = "";

    public static PlotSettings Settings { get { EnsureCreated(); return _settings!; } }
    public static PlotAdminController Controller { get { EnsureCreated(); return _controller!; } }
    public static string Status => _status;

    private static void EnsureCreated()
    {
        lock (Sync)
        {
            if (_settings is not null) return;
            var s = new PlotSettings();
            foreach (string name in PlotModuleNames.All) s.Register(name);
            try { if (File.Exists(SettingsPath)) s.TryLoadJson(File.ReadAllText(SettingsPath)); }
            catch (Exception ex) { Console.Error.WriteLine("[PLOT ADMIN] Could not read settings: " + ex.Message); }
            _limitText = s.MaxJsonBytes.ToString();
            _settings = s;
            _controller = new PlotAdminController(s, Log);
            _controller.SettingsChanged += Save;
        }
    }

    public static IWorldPlotCommandDispatcher<WorldPlotCommand> Wrap(IWorldPlotCommandDispatcher<WorldPlotCommand> inner) =>
        new GatedDispatcher(inner);

    public static PlotActor CurrentActor() =>
        new((NetClient.Current?.Identity ?? "local").ToLowerInvariant(), RiftWorldAdminSession.CanAdmin);

    /// <summary>Applies one admin action and remembers the answer for the status line.</summary>
    public static void Act(PlotAdminAction action)
    {
        WorldPlotResult result = Controller.Apply(action, CurrentActor());
        _status = result.Describe();
        if (action is ApplyDataLimit or ResetPlotSettings) _limitText = Settings.MaxJsonBytes.ToString();
    }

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

    // ---- 3D editor renderer (PanelBuilder) ------------------------------------------------------------

    public static void DrawPanel(PanelBuilder ui)
    {
        ui.Separator();
        ui.Heading("PLOT ADMIN");

        foreach (PlotAdminRow row in Controller.BuildRows(RiftWorldAdminSession.CanAdmin, 10))
        {
            switch (row)
            {
                case SectionRow s:
                    ui.Space(4);
                    ui.Heading(s.Title.ToUpperInvariant());
                    break;

                case ModuleRow m:
                {
                    string label = (m.Enabled ? "[ ON ]   " : "[ OFF ]  ") + m.Name;
                    if (m.Editable)
                    {
                        if (ui.Button(label)) Act(new ToggleModule(m.Name, !m.Enabled));
                    }
                    else
                    {
                        ui.Label(label, dim: !m.Enabled);
                    }
                    if (m.Description.Length > 0) ui.Dim("     " + m.Description);
                    break;
                }

                case LimitRow l:
                    if (l.Editable)
                    {
                        ui.Text("Data limit (B)", ref _limitText);
                        int clicked = ui.Buttons("APPLY LIMIT", "RESET ALL");
                        if (clicked == 0)
                        {
                            if (int.TryParse(_limitText, out int bytes)) Act(new ApplyDataLimit(bytes));
                            else _status = $"Enter a number between {l.Min} and {l.Max}.";
                        }
                        else if (clicked == 1) Act(new ResetPlotSettings());
                    }
                    else
                    {
                        ui.Label("Object data limit: " + l.Bytes + " bytes");
                    }
                    break;

                case FeedRow f:
                    ui.Label((f.Ok ? "OK  " : "NO  ") + f.Time + "  " + f.Text, dim: f.Ok);
                    break;

                case NoteRow n:
                    ui.Dim(n.Text);
                    break;
            }
        }

        if (_status.Length > 0) ui.Dim(_status);
    }
}
