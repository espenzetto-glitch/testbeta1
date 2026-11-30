#nullable enable

/// <summary>
/// Native SharpEngine editor tool for RiftWorld. The window is available in edit mode
/// before Play is pressed, remains visible while testing in editor Play mode, and uses
/// the shared C# 15 command union/service registry rather than direct database calls.
/// </summary>
public sealed class RiftWorldAdminEditorTool : EditorScript
{
    private enum Page { Overview, World, Waves, Abilities, Layout }
    private int _refreshCount;

    private FloatingPanel? _panel;
    private Page _page = Page.Overview;
    private int _waveCount = 5;
    private int _damageMultiplier = 100;
    private bool _bossesEnabled = true;
    private bool _respawnEnabled = true;
    private bool _abilityEnabled = true;
    private bool _lockWindow;
    private string _abilityCode = "mend";
    private string _monsterId = "0";
    private string _playerName = "Player";
    private string _className = "Mage";
    private string _lastAction = "Ready. This panel works before Play mode.";
    private float _layoutWidth = 440f;
    private float _layoutHeight = 520f;

    public override void OnRegister(EditorApi editor)
    {

        // Add a command to the existing Tools menu.
        editor.AddCommand("RiftWorld Admin - Show Status", world =>
        {
            int objects = world.Objects.Count(o => !o.IsScene && !o.Destroyed);
            int active = world.Objects.Count(o => !o.IsScene && !o.Destroyed && o.Active);
            IRiftWorldAdminCommandSink? service = RiftWorldAdminServiceRegistry.Current;
            bool online = service is { IsDisposed: false };

            editor.Say(
                $"RiftWorld Admin | Scene: {SceneManager.CurrentName} | " +
                $"Objects: {objects} | Active: {active} | " +
                $"SpacetimeDB: {(online ? "Connected" : "Waiting for host")}"
            );
        });

        // Add a live panel to the existing Inspector.
        editor.AddPanel("RiftWorld Admin", ui =>
        {
            var world = editor.World;
            IRiftWorldAdminCommandSink? panelService = RiftWorldAdminServiceRegistry.Current;
            bool panelOnline = panelService is { IsDisposed: false };

            int objects = world.Objects.Count(
                o => !o.IsScene && !o.Destroyed
            );

            int active = world.Objects.Count(
                o => !o.IsScene && !o.Destroyed && o.Active
            );

            int inactive = objects - active;

            int components = world.Objects
                .Where(o => !o.IsScene && !o.Destroyed)
                .Sum(o => o.Components.Count);

            ui.Heading("RIFTWORLD CONTROL");

            ui.Label("Scene: " + SceneManager.CurrentName);
            ui.Label("World objects: " + objects);
            ui.Label("Active objects: " + active);
            ui.Label("Inactive objects: " + inactive);
            ui.Label("Folders: " + world.Folders.All.Count);
            ui.Label("Components: " + components);

            ui.Separator();
            ui.Heading("SPACETIMEDB");

            ui.Dim(panelOnline ? "Connection: CONNECTED" : "Connection: WAITING FOR HOST");
            ui.Dim("Client adapter: Shared Game3D connection");
            ui.Dim(panelOnline ? "Admin command bridge: Available" : "Admin command bridge: Waiting");

            ui.Separator();
            ui.Heading("ADMINISTRATION");

            ui.Dim("This panel currently monitors the local world.");
            ui.Dim("Remote admin actions are available in the floating admin window.");

            if (ui.Button("Refresh World Statistics"))
            {
                _refreshCount++;
                editor.Say("RiftWorld statistics refreshed");
            }

            ui.Dim("Manual refreshes: " + _refreshCount);
            ui.Dim("Panel updates automatically every frame.");
        });

        _panel = editor.AddFloatingPanel("RIFTWORLD ADMIN", DrawPanel, 440f, 520f);
        _lockWindow = _panel.Locked;
        _layoutWidth = _panel.Size.X;
        _layoutHeight = _panel.Size.Y;

        editor.AddToolbarButton("Rift Admin", _ => TogglePanel());
        editor.AddCommand("Show RiftWorld Admin", _ => SetPanelVisible(true));
        editor.AddCommand("Hide RiftWorld Admin", _ => SetPanelVisible(false));
        editor.AddCommand("Reset RiftWorld Admin Layout", _ => _panel?.ResetLayout());
        editor.AddShortcut(KeyboardKey.F8, _ => TogglePanel(), name: "Toggle RiftWorld Admin");
    }

    private void TogglePanel()
    {
        if (_panel is null) return;
        _panel.Visible = !_panel.Visible;
        _panel.SaveLayout();
    }

    private void SetPanelVisible(bool visible)
    {
        if (_panel is null) return;
        _panel.Visible = visible;
        _panel.SaveLayout();
    }

    private void DrawPanel(PanelBuilder ui)
    {
        if (_panel is null) return;

        ui.Heading("RIFTWORLD • WORLD ADMINISTRATION");
        ui.Dim(World.PlayMode ? "PLAY MODE • LIVE EDITOR WINDOW" : "EDIT MODE • AVAILABLE BEFORE PLAY");

        IRiftWorldAdminCommandSink? service = RiftWorldAdminServiceRegistry.Current;
        bool online = service is { IsDisposed: false };
        ui.Label(online ? "Command bridge: available" : "Command bridge: waiting for Game3D host connection", dim: !online);
        ui.Separator();

        int firstTab = ui.Buttons("Overview", "World", "Waves");
        if (firstTab >= 0) _page = (Page)firstTab;
        int secondTab = ui.Buttons("Abilities", "Layout");
        if (secondTab >= 0) _page = secondTab == 0 ? Page.Abilities : Page.Layout;
        ui.Space(3f);

        switch (_page)
        {
            case Page.Overview: DrawOverview(ui, service); break;
            case Page.World: DrawWorld(ui, service); break;
            case Page.Waves: DrawWaves(ui, service); break;
            case Page.Abilities: DrawAbilities(ui, service); break;
            case Page.Layout: DrawLayout(ui); break;
        }

        ui.Separator();
        ui.Dim(_lastAction);
        ui.Dim("SpacetimeDB validates every command on the server.");
    }

    private void DrawOverview(PanelBuilder ui, IRiftWorldAdminCommandSink? service)
    {
        ui.Heading("ENTER WORLD");
        ui.Text("Player name (1-32)", ref _playerName);
        ui.Text("Character class (1-32)", ref _className);
        if (ui.Button("Enter World"))
        {
            string playerName = _playerName.Trim();
            string className = _className.Trim();
            if (playerName.Length < 1 || playerName.Length > 32)
                _lastAction = "Player name must contain 1-32 characters.";
            else if (className.Length < 1 || className.Length > 32)
                _lastAction = "Class name must contain 1-32 characters.";
            else
                Send(service, new EnterWorldAction(playerName, className),
                    "EnterWorld request queued. Wait for [COMMITTED] EnterWorld.");
        }
        ui.Separator();
        ui.Heading("WORLD CONTROL");
        ui.Label("Scene: " + SceneManager.CurrentName);
        ui.Label("Mode: " + (World.PlayMode ? "Playing" : "Editing"));
        ui.Label("Admin runtime: " + (service is { IsDisposed: false } ? "Ready" : "Offline"));
        ui.Space(8f);
        if (ui.Button("Refresh live admin dashboard"))
            Send(service, new PrintAdminDashboardAction(), "Dashboard request queued.");
        if (ui.Button("Spawn an extra wave"))
            Send(service, new SpawnExtraWaveAction(), "Extra wave request queued.");
        ui.Space(8f);
        ui.Dim("Move this window by dragging its title bar.");
        ui.Dim("Resize it using the lower-right corner.");
        ui.Dim("Use Layout to change its position, size or lock state.");
    }

    private void DrawWorld(PanelBuilder ui, IRiftWorldAdminCommandSink? service)
    {
        ui.Heading("GLOBAL WORLD RULES");
        ui.Slider("Wave spawn count", ref _waveCount, 1, 50);
        ui.Slider("Ability damage (%)", ref _damageMultiplier, 0, 500);
        ui.Toggle("Bosses enabled", ref _bossesEnabled);
        ui.Toggle("Respawn enabled", ref _respawnEnabled);
        ui.Space(8f);
        if (ui.Button("Apply world rules"))
        {
            if (_waveCount < 0 || _damageMultiplier < 0)
                _lastAction = "World rules must be non-negative.";
            else
                Send(service, new SetWorldRulesAction((uint)_waveCount, _bossesEnabled, _respawnEnabled,
                    (uint)_damageMultiplier), "World rules request queued.");
        }
    }

    private void DrawWaves(PanelBuilder ui, IRiftWorldAdminCommandSink? service)
    {
        ui.Heading("WAVES & BOSSES");
        ui.Toggle("Bosses enabled (local draft)", ref _bossesEnabled);
        ui.Toggle("Respawn enabled (local draft)", ref _respawnEnabled);
        ui.Space(8f);
        if (ui.Button("Toggle boss spawning"))
            Send(service, new ToggleBossSpawningAction(), "Boss toggle request queued.");
        if (ui.Button("Toggle respawn waves"))
            Send(service, new ToggleRespawnWavesAction(), "Respawn toggle request queued.");
        if (ui.Button("Spawn extra wave"))
            Send(service, new SpawnExtraWaveAction(), "Extra wave request queued.");
        ui.Dim("Draft toggles change the server only after Apply in World.");
    }

    private void DrawAbilities(PanelBuilder ui, IRiftWorldAdminCommandSink? service)
    {
        ui.Heading("ABILITY MANAGEMENT");
        ui.Text("Ability code", ref _abilityCode);
        ui.Toggle("Ability enabled", ref _abilityEnabled);
        if (ui.Button("Learn ability"))
        {
            if (TryAbility(out string code)) Send(service, new LearnAbilityAction(code), "Learn ability request queued.");
        }
        if (ui.Button("Set ability enabled state"))
        {
            if (TryAbility(out string code)) Send(service, new SetAbilityEnabledAction(code, _abilityEnabled), "Ability state request queued.");
        }
        if (ui.Button("Toggle ability"))
        {
            if (TryAbility(out string code)) Send(service, new ToggleAbilityAction(code), "Ability toggle request queued.");
        }
        ui.Separator();
        ui.Text("Target monster ID", ref _monsterId);
        if (ui.Button("Cast ability on monster"))
        {
            if (!TryAbility(out string code)) return;
            if (!ulong.TryParse(_monsterId, System.Globalization.NumberStyles.None,
                    System.Globalization.CultureInfo.InvariantCulture, out ulong monsterId))
            {
                _lastAction = "Monster ID must be an unsigned integer.";
                return;
            }
            Send(service, new CastAbilityAction(code, monsterId), "Cast request queued.");
        }
    }

    private void DrawLayout(PanelBuilder ui)
    {
        ui.Heading("EDITABLE WINDOW LAYOUT");
        ui.Dim("Drag the title bar in the viewport to move the window.");
        ui.Dim("Drag the bottom-right grip to resize it.");
        if (ui.Toggle("Lock movement and resizing", ref _lockWindow))
        {
            _panel.Locked = _lockWindow;
            _panel.SaveLayout();
        }
        else
        {
            _panel.Locked = _lockWindow;
        }

        if (ui.Slider("Window width", ref _layoutWidth, 340f, 760f))
        {
            _panel.Size = new Vector2(_layoutWidth, _panel.Size.Y);
            _panel.SaveLayout();
        }
        if (ui.Slider("Window height", ref _layoutHeight, 300f, 680f))
        {
            _panel.Size = new Vector2(_panel.Size.X, _layoutHeight);
            _panel.SaveLayout();
        }

        float x = float.IsFinite(_panel.Position.X) ? _panel.Position.X : 280f;
        float y = float.IsFinite(_panel.Position.Y) ? _panel.Position.Y : 75f;
        _panel.Position = new Vector2(x, y);
        if (ui.Slider("Window X", ref x, 0f, MathF.Max(0f, Gui.ScreenWidth - _panel.Size.X)))
        {
            _panel.Position = new Vector2(x, _panel.Position.Y);
            _panel.SaveLayout();
        }
        if (ui.Slider("Window Y", ref y, 0f, MathF.Max(0f, Gui.ScreenHeight - _panel.Size.Y)))
        {
            _panel.Position = new Vector2(_panel.Position.X, y);
            _panel.SaveLayout();
        }

        if (ui.Button("Reset position, size and lock"))
        {
            _panel.ResetLayout();
            _lockWindow = false;
            _layoutWidth = _panel.Size.X;
            _layoutHeight = _panel.Size.Y;
            _lastAction = "Window layout reset.";
        }
        ui.Dim("Layout is saved in the project and restored next time.");
    }

    private bool TryAbility(out string code)
    {
        code = _abilityCode.Trim();
        if (code.Length > 0) return true;
        _lastAction = "Enter an ability code first.";
        return false;
    }

    private void Send(IRiftWorldAdminCommandSink? service, RiftWorldAdminCommand command, string success)
    {
        if (service is null || service.IsDisposed)
        {
            _lastAction = "Admin runtime is offline. Connect Game3D to SpacetimeDB first.";
            return;
        }

        _lastAction = service.Enqueue(command)
            ? success
            : "Command not accepted: runtime unavailable or queue full.";
    }
}