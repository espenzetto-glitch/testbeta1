using System.Globalization;
using Raylib_cs;
using SharpEngine.Graphics3D;
using SharpEngine.Graphics3D.Editor;
using SpacetimeDB.Types;

namespace Game3D;

/// <summary>
/// Atavism-inspired modular manager hosted inside SharpEngine's existing editor.
/// Dark editor sections, module navigation, overview counters, detail forms and actions.
/// All operations go through RiftWorldAdminSession and authoritative SpacetimeDB reducers.
/// </summary>
public sealed class RiftWorldAdminEditorScript : EditorScript
{
    private enum Page { Overview, World, Abilities, Players, Monsters, Rifts, Inventory, Events, WorldStream, PlotMarketplace, PlotDebugger }

    private EditorApi? _editor;
    private FloatingPanel? _worldPlotsWindow;
    private GameObject? _host;
    private Page _page;
    private int _spatialMode; // 0 = 2D XY, 1 = 3D XZ (server Y field maps to scene Z)
    private int _lastSettingsRevision = -1;

    private int _abilityIndex;
    private uint? _abilityDraftId;
    private string _abilityName = "";
    private string _abilityDescription = "";
    private int _abilityPower;
    private int _abilityRequiredLevel;
    private bool _abilityEnabled;
    private bool _abilityHealing;

    private int _playerIndex;
    private string _playerIdentity = "";
    private string _playerName = "";
    private string _playerClass = "";
    private int _playerLevel;
    private int _playerExperience;
    private int _playerHealth;
    private int _playerMaxHealth;
    private string _playerGold = "0";
    private int _playerX;
    private int _playerY;

    private int _monsterIndex;
    private ulong? _monsterDraftId;
    private string _monsterName = "";
    private int _monsterLevel;
    private int _monsterHealth;
    private int _monsterMaxHealth;
    private int _monsterExperienceReward;
    private bool _monsterBoss;
    private bool _monsterAlive;
    private int _monsterX;
    private int _monsterY;

    private int _riftIndex;
    private ulong? _riftDraftId;
    private string _riftName = "";
    private bool _riftActive;
    private int _riftX;
    private int _riftY;

    private int _inventoryIndex;
    private ulong? _inventoryDraftId;
    private string _itemName = "";
    private string _itemRarity = "Common";
    private int _itemPower;

    private string _deleteTable = "";
    private string _deleteKey = "";
    private string _deleteLabel = "";
    private DateTime _deleteExpires;

    public override void OnRegister(EditorApi editor)
    {
        _editor = editor;
        RiftWorldAdminSession.SetLogger(message => editor.Say("RiftWorld: " + message));

        editor.AddToolbarButton("RiftWorld", _ =>
        {
            _page = Page.Overview;
            ReSelectAdminObject();
            RiftWorldUnifiedWorkspace.Open(RiftWorldWorkspaceTab.Overview);
            editor.Say("RiftWorld Manager opened.");
        });        editor.AddToolbarButton("Plots", _ =>
        {
            _page = Page.PlotMarketplace;
            ReSelectAdminObject();
            OpenWorldPlots();
            editor.Say("World Plot Marketplace opened.");
        });
        editor.AddCommand("RiftWorld Manager / Plot Marketplace", _ => OpenWorldPlots());
        editor.AddCommand("RiftWorld Manager / Plot Physical Debugger", _ => RiftWorldUnifiedWorkspace.Open(RiftWorldWorkspaceTab.PlotDebugger));
        editor.AddCommand("RiftWorld Manager / Dashboard", _ => RiftWorldUnifiedWorkspace.Open(RiftWorldWorkspaceTab.Overview));
        editor.AddCommand("RiftWorld Manager / World Settings", _ => { _page = Page.World; RiftWorldUnifiedWorkspace.Open(RiftWorldWorkspaceTab.Administration); });
        editor.AddCommand("RiftWorld Manager / WorldStream", _ => RiftWorldUnifiedWorkspace.Open(RiftWorldWorkspaceTab.WorldStream));
        editor.AddCommand("RiftWorld Manager / Connect or Retry", _ => { RiftWorldAdminSession.RetryConnection(); RiftWorldUnifiedWorkspace.Open(RiftWorldWorkspaceTab.Administration); });
        editor.AddShortcut(KeyboardKey.F10, _ => _page = Page.Overview, name: "Open RiftWorld Manager");

        // The full manager remains visible in the Inspector. The selected helper object
        // also exposes the original RiftWorldAdminComponent-style request controls.
        editor.AddPanel("RIFTWORLD ONLINE  /  ADMIN MANAGER", DrawManager);
        // A real floating workspace makes plots discoverable without scrolling the Inspector.
        // The engine restores its saved position, size and visibility automatically.
        _worldPlotsWindow = editor.AddFloatingPanel(
            "WORLD PLOTS  /  LAND & BUILDING",
            WorldPlotsGame3DIntegration.DrawPanel,
            width: 620f,
            height: 720f);

        editor.AddToolbarButton("World Plots", _ => OpenWorldPlots());
        editor.AddCommand("RiftWorld Manager / World Plots", _ => OpenWorldPlots());
        editor.AddShortcut(KeyboardKey.F9, _ => OpenWorldPlots(), name: "Open World Plots");

        // Keep the previous Inspector section as a fallback, collapsed to avoid duplicate UI.
        editor.AddPanel("RIFTWORLD PLOTS  /  LAND & BUILDING", WorldPlotsGame3DIntegration.DrawPanel).Collapsed = true;
        editor.AddObjectInspector<RiftWorldAdminComponent>(
            "RiftWorldAdminComponent", (ui, go) => DrawComponentControls(ui, go.GetComponent<RiftWorldAdminComponent>()));

        EnsureAdminObject(editor);
        RiftWorldAdminSession.Start();
    }

    public override void OnUpdate(float dt)
    {
        RiftWorldAdminSession.Start();
        RiftWorldAdminSession.FrameTick();
        SynchronizeComponentFromServer();
        WorldPlotsGame3DIntegration.Tick(_editor);
    }

    public override void OnSceneLoaded(string scene)
    {
        WorldPlotsGame3DIntegration.SetActiveScene(scene);
        if (_editor is not null) EnsureAdminObject(_editor);
    }

    private void OpenWorldPlots()
    {
        RiftWorldUnifiedWorkspace.OpenWorldPlots();
        _editor?.Say("World Plots opened inside the unified RiftWorld workspace.");
    }
    private void EnsureAdminObject(EditorApi editor)
    {
        var host = editor.World.Objects.FirstOrDefault(o =>
            !o.Destroyed && o.GetComponent<RiftWorldAdminComponent>() is not null);

        if (host is null)
        {
            host = editor.World.Instantiate("RiftWorld Admin");
            host.Folder = "Systems/Administration";
            host.Active = false; // a data-only editor object: it never appears in the rendered world
            host.AddComponent(new RiftWorldAdminComponent());
            editor.Say("RiftWorld Admin control component added to the scene hierarchy.");
        }

        _host = host;
        editor.Select(host);
    }

    private void ReSelectAdminObject()
    {
        if (_editor is null) return;
        if (_host is null || _host.Destroyed || _host.GetComponent<RiftWorldAdminComponent>() is null)
            EnsureAdminObject(_editor);
        else
            _editor.Select(_host);
    }

    private void SynchronizeComponentFromServer()
    {
        if (_host is null || _host.Destroyed) return;
        if (RiftWorldAdminSession.SettingsRevision == _lastSettingsRevision) return;
        if (RiftWorldAdminSession.Settings is not { } settings) return;

        if (_host.GetComponent<RiftWorldAdminComponent>() is { } component)
        {
            component.WaveSpawnCount = checked((int)Math.Min(settings.WaveSpawnCount, (uint)int.MaxValue));
            component.BossesEnabled = settings.BossesEnabled;
            component.RespawnEnabled = settings.RespawnEnabled;
            component.AbilityDamage = checked((int)Math.Min(settings.AbilityDamageMultiplierPercent, (uint)int.MaxValue));
        }
        _lastSettingsRevision = RiftWorldAdminSession.SettingsRevision;
    }

    private void DrawManager(PanelBuilder ui)
    {
        ui.Heading("RIFTWORLD  /  WORLD ADMINISTRATION");
        ui.Dim("ATAVISM-INSPIRED MODULAR MANAGER  Â·  SHARPENGINE 2D / 3D");
        ui.Label("SERVER  " + RiftWorldAdminSession.ServerUri);
        ui.Label("DATABASE  " + RiftWorldAdminSession.DatabaseName);
        ui.Label("STATUS  " + RiftWorldAdminSession.StatusText);
        ui.Label("ADMIN ID  " + ShortIdentity(RiftWorldAdminSession.Identity));
        if (ui.Button("OPEN WORLD PLOTS / LAND & BUILDING")) OpenWorldPlots();
        if (!string.IsNullOrWhiteSpace(RiftWorldAdminSession.LastError))
            ui.Dim("LAST ERROR  " + RiftWorldAdminSession.LastError);

        if (!RiftWorldAdminSession.IsConnected)
        {
            if (ui.Button("CONNECT / RETRY MAIN CLOUD")) RiftWorldAdminSession.RetryConnection();
        }
        else if (!RiftWorldAdminSession.IsAuthorized)
        {
            ui.Dim("Read-only cache. Set RIFTWORLD_ADMIN_IDENTITY to the server's configured admin identity.");
        }

        ui.Separator();
        int nav = ui.Buttons("OVERVIEW", "WORLD", "ABILITIES", "PLAYERS");
        if (nav >= 0) _page = (Page)nav;
        nav = ui.Buttons("MONSTERS", "RIFTS", "INVENTORY", "EVENTS");
        if (nav >= 0) _page = (Page)(nav + 4);
        nav = ui.Buttons("WORLDSTREAM  /  SCENE SYNC");
        if (nav >= 0) _page = Page.WorldStream;
        nav = ui.Buttons("PLOT MARKETPLACE", "PHYSICAL DEBUGGER");
        if (nav == 0) _page = Page.PlotMarketplace;
        if (nav == 1) _page = Page.PlotDebugger;
        ui.Separator();

        switch (_page)
        {
            case Page.Overview: DrawOverview(ui); break;
            case Page.World: DrawWorldPage(ui); break;
            case Page.Abilities: DrawAbilitiesPage(ui); break;
            case Page.Players: DrawPlayersPage(ui); break;
            case Page.Monsters: DrawMonstersPage(ui); break;
            case Page.Rifts: DrawRiftsPage(ui); break;
            case Page.Inventory: DrawInventoryPage(ui); break;
            case Page.Events: DrawEventsPage(ui); break;
            case Page.WorldStream: EditorExtensions.DrawAdminManagerPage("WORLDSTREAM", ui); break;
            case Page.PlotMarketplace: WorldPlotsGame3DIntegration.DrawPanel(ui); break;
            case Page.PlotDebugger: WorldPlotsGame3DIntegration.DrawDebuggerPanel(ui); break;
        }

        ui.Separator();
        ui.Heading("LIVE ACTIVITY");
        foreach (var line in RiftWorldAdminSession.RecentLogs(4)) ui.Dim(line);
        if (ui.Button("PRINT DATABASE DASHBOARD")) RiftWorldAdminSession.PrintDashboard();
    }

    private void DrawOverview(PanelBuilder ui)
    {
        ui.Heading("WORLD OVERVIEW");
        var settings = RiftWorldAdminSession.Settings;
        if (settings is { } s)
        {
            ui.Label($"WAVE SPAWN  {s.WaveSpawnCount}");
            ui.Label($"BOSSES  {(s.BossesEnabled ? "ENABLED" : "DISABLED")}");
            ui.Label($"RESPAWN WAVES  {(s.RespawnEnabled ? "ENABLED" : "DISABLED")}");
            ui.Label($"ABILITY DAMAGE  {s.AbilityDamageMultiplierPercent}%");
        }
        else
        {
            ui.Dim("World settings are not initialized in this database yet.");
            if (RiftWorldAdminSession.CanAdmin && ui.Button("INITIALIZE ADMIN EDITOR / DEFAULT ABILITIES"))
                RiftWorldAdminSession.InitializeAdminEditor();
        }

        ui.Separator();
        ui.Heading("LIVE DATABASE COUNTERS");
        ui.Label($"PLAYERS       {RiftWorldAdminSession.Players.Count}");
        ui.Label($"MONSTERS      {RiftWorldAdminSession.Monsters.Count}");
        ui.Label($"RIFTS         {RiftWorldAdminSession.Rifts.Count}");
        ui.Label($"ABILITIES     {RiftWorldAdminSession.Abilities.Count}");
        ui.Label($"INVENTORY     {RiftWorldAdminSession.Inventory.Count}");
        ui.Label($"WORLD EVENTS  {RiftWorldAdminSession.MmoEvents.Count}");
        if (ui.Button("REFRESH / PRINT FULL DASHBOARD")) RiftWorldAdminSession.PrintDashboard();
        ui.Dropdown("Scene Projection", new[] { "2D  /  X-Y", "3D  /  X-Z (DB Y maps to Z)" }, ref _spatialMode);
        ui.Dim("The manager is renderer-independent and works in 2D and 3D editor scenes.");
        ui.Dim(_spatialMode == 0 ? "Database coordinates are shown as X/Y." : "Database Y is interpreted as ground-plane Z; the current schema has no separate Z column.");
    }

    private void DrawWorldPage(PanelBuilder ui)
    {
        ui.Heading("WORLD RULES  /  SERVER AUTHORITATIVE");
        if (_host?.GetComponent<RiftWorldAdminComponent>() is { } component)
            DrawWorldRules(ui, component);
        else
            ui.Dim("Select the RiftWorld Admin control object in the Hierarchy.");
    }

    private void DrawWorldRules(PanelBuilder ui, RiftWorldAdminComponent component)
    {
        if (!component.Enabled) { ui.Dim("RiftWorldAdminComponent is disabled."); return; }
        var server = RiftWorldAdminSession.Settings;
        if (server is { } s)
            ui.Dim($"Server values: waves={s.WaveSpawnCount}, bosses={s.BossesEnabled}, respawn={s.RespawnEnabled}, damage={s.AbilityDamageMultiplierPercent}%");
        else
        {
            ui.Dim("No WorldAdminSettings row. Initialize the admin editor first.");
            if (RiftWorldAdminSession.CanAdmin && ui.Button("INITIALIZE ADMIN EDITOR")) RiftWorldAdminSession.InitializeAdminEditor();
        }

        int waves = component.WaveSpawnCount;
        if (ui.Slider("Wave Spawn Count", ref waves, 1, 20)) component.WaveSpawnCount = waves;
        bool bosses = component.BossesEnabled;
        if (ui.Toggle("Bosses Enabled", ref bosses)) component.BossesEnabled = bosses;
        bool respawn = component.RespawnEnabled;
        if (ui.Toggle("Respawn Enabled", ref respawn)) component.RespawnEnabled = respawn;
        int damage = component.AbilityDamage;
        if (ui.Slider("Ability Damage %", ref damage, 50, 300)) component.AbilityDamage = damage;

        if (!RiftWorldAdminSession.CanAdmin)
        {
            ui.Dim("World rules are read-only until Maincloud admin authorization is verified.");
            return;
        }

        if (ui.Button("APPLY WORLD RULES REQUEST"))
            RiftWorldAdminSession.ApplyWorldRules(ToUInt(component.WaveSpawnCount), component.BossesEnabled,
                component.RespawnEnabled, ToUInt(component.AbilityDamage));
        int action = ui.Buttons("TOGGLE BOSSES", "TOGGLE RESPAWN");
        if (action == 0) RiftWorldAdminSession.ToggleBossSpawning();
        if (action == 1) RiftWorldAdminSession.ToggleRespawnWaves();
        if (ui.Button("SPAWN EXTRA WAVE REQUEST")) RiftWorldAdminSession.SpawnExtraWave();
    }

    private void DrawComponentControls(PanelBuilder ui, RiftWorldAdminComponent? component)
    {
        if (component is null) return;
        ui.Heading("SERVER REQUEST ACTIONS");
        ui.Dim($"World rules draft: waves={component.WaveSpawnCount}, bosses={component.BossesEnabled}, respawn={component.RespawnEnabled}, damage={component.AbilityDamage}%");
        ui.Dim($"Ability: {component.AbilityCode}  Â·  Enabled={component.AbilityEnabled}  Â·  Monster ID={component.MonsterId}");

        if (!component.Enabled)
        {
            ui.Dim("RiftWorldAdminComponent is disabled. Enable it in the component properties above.");
            return;
        }
        if (!RiftWorldAdminSession.CanAdmin)
        {
            ui.Dim("Connected admin identity and completed table subscription are required before requests can be sent.");
            return;
        }

        if (ui.Button("Apply World Rules Request"))
            RiftWorldAdminSession.ApplyWorldRules(ToUInt(component.WaveSpawnCount), component.BossesEnabled,
                component.RespawnEnabled, ToUInt(component.AbilityDamage));
        if (ui.Button("Toggle Boss Spawning Request")) RiftWorldAdminSession.ToggleBossSpawning();
        if (ui.Button("Toggle Respawn Waves Request")) RiftWorldAdminSession.ToggleRespawnWaves();
        if (ui.Button("Spawn Extra Wave Request")) RiftWorldAdminSession.SpawnExtraWave();
        if (ui.Button("Set Ability Enabled Request"))
            RiftWorldAdminSession.SetAbilityEnabled(component.AbilityCode, component.AbilityEnabled);
        if (ui.Button("Toggle Ability Request")) RiftWorldAdminSession.ToggleAbility(component.AbilityCode);

        bool hasPlayerForCurrentIdentity = RiftWorldAdminSession.Players.Any(p =>
            string.Equals(p.Identity.ToString(), RiftWorldAdminSession.Identity, StringComparison.OrdinalIgnoreCase));
        if (!hasPlayerForCurrentIdentity)
            ui.Dim("Learn / cast require a PlayerCharacter for the connected identity. Current database has none for this identity.");

        if (ui.Button("Learn Ability Request"))
        {
            if (hasPlayerForCurrentIdentity) RiftWorldAdminSession.LearnAbility(component.AbilityCode);
            else RiftWorldAdminSession.LogMessage("LearnAbility is player-scoped; the connected identity has no PlayerCharacter row.");
        }
        if (ui.Button("Cast Ability Request"))
        {
            if (!ulong.TryParse(component.MonsterId, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id))
                RiftWorldAdminSession.LogMessage("Monster Id must be an unsigned whole number.");
            else if (!hasPlayerForCurrentIdentity)
                RiftWorldAdminSession.LogMessage("CastAbility is player-scoped; the connected identity has no PlayerCharacter row.");
            else
                RiftWorldAdminSession.CastAbility(component.AbilityCode, id);
        }
        if (ui.Button("Print Dashboard Request")) RiftWorldAdminSession.PrintDashboard();
        if (ui.Button("Initialize Admin Editor Request")) RiftWorldAdminSession.InitializeAdminEditor();
    }

    private void DrawAbilitiesPage(PanelBuilder ui)
    {
        ui.Heading("COMBAT  /  ABILITY CATALOGUE");
        var rows = RiftWorldAdminSession.Abilities;
        if (rows.Count == 0) { ui.Dim("No ability definitions are currently subscribed."); return; }

        if (_abilityIndex >= rows.Count) _abilityIndex = 0;
        string[] options = rows.Select(a => $"{a.Code}  |  {a.Name}").ToArray();
        if (ui.Dropdown("Ability", options, ref _abilityIndex)) _abilityDraftId = null;
        var selected = rows[_abilityIndex];
        if (_abilityDraftId != selected.Id) LoadAbilityDraft(selected);

        ui.Dim($"CODE  {selected.Code}    ID  {selected.Id}");
        ui.Text("Name", ref _abilityName);
        ui.Text("Description", ref _abilityDescription);
        ui.Slider("Power", ref _abilityPower, 0, 10000);
        ui.Slider("Required Level", ref _abilityRequiredLevel, 1, 1000);
        ui.Toggle("Enabled", ref _abilityEnabled);
        ui.Toggle("Healing", ref _abilityHealing);

        if (RiftWorldAdminSession.CanAdmin && ui.Button("APPLY ABILITY DEFINITION"))
        {
            string changes = string.Join("\n", new[]
            {
                "Name=" + Wire(_abilityName),
                "Description=" + Wire(_abilityDescription),
                "Power=" + Math.Max(0, _abilityPower).ToString(CultureInfo.InvariantCulture),
                "RequiredLevel=" + Math.Max(0, _abilityRequiredLevel).ToString(CultureInfo.InvariantCulture),
                "IsHealing=" + _abilityHealing.ToString().ToLowerInvariant()
            });
            RiftWorldAdminSession.EditRow("ability", selected.Id.ToString(CultureInfo.InvariantCulture), changes);
            RiftWorldAdminSession.SetAbilityEnabled(selected.Code, _abilityEnabled);
        }
        bool hasPlayerForCurrentIdentity = RiftWorldAdminSession.Players.Any(p =>
            string.Equals(p.Identity.ToString(), RiftWorldAdminSession.Identity, StringComparison.OrdinalIgnoreCase));
        if (!hasPlayerForCurrentIdentity)
            ui.Dim("Learn / cast are player-scoped reducers. Create or enter a PlayerCharacter for the connected identity first.");

        int action = ui.Buttons("LEARN", "TEST CAST");
        if (RiftWorldAdminSession.CanAdmin && action == 0)
        {
            if (hasPlayerForCurrentIdentity) RiftWorldAdminSession.LearnAbility(selected.Code);
            else RiftWorldAdminSession.LogMessage("No PlayerCharacter exists for the connected admin identity; LearnAbility is player-scoped.");
        }
        if (RiftWorldAdminSession.CanAdmin && action == 1)
        {
            if (!hasPlayerForCurrentIdentity)
                RiftWorldAdminSession.LogMessage("No PlayerCharacter exists for the connected admin identity; CastAbility is player-scoped.");
            else if (selected.IsHealing) RiftWorldAdminSession.CastAbility(selected.Code, 0UL);
            else RiftWorldAdminSession.CastAbilityAtFirstAliveMonster(selected.Code);
        }

        ui.Separator();
        ui.Heading("LEARNED ABILITIES");
        foreach (var learned in RiftWorldAdminSession.LearnedAbilities.Take(10))
            ui.Dim($"{ShortIdentity(learned.Owner.ToString())}  Â·  {learned.AbilityCode}  rank {learned.Rank}");
    }

    private void LoadAbilityDraft(AbilityDefinition a)
    {
        _abilityDraftId = a.Id;
        _abilityName = a.Name;
        _abilityDescription = a.Description;
        _abilityPower = checked((int)Math.Min(a.Power, (uint)int.MaxValue));
        _abilityRequiredLevel = checked((int)Math.Min(a.RequiredLevel, (uint)int.MaxValue));
        _abilityEnabled = a.Enabled;
        _abilityHealing = a.IsHealing;
    }

    private void DrawPlayersPage(PanelBuilder ui)
    {
        ui.Heading("CHARACTER  /  PLAYER ACCOUNTS");
        var rows = RiftWorldAdminSession.Players;
        if (rows.Count == 0) { ui.Dim("No player characters are currently in the subscribed world cache."); return; }
        if (_playerIndex >= rows.Count) _playerIndex = 0;
        string[] options = rows.Select(p => $"{p.Name}  Â·  {p.ClassName}  Â·  Lv {p.Level}").ToArray();
        if (ui.Dropdown("Player", options, ref _playerIndex)) _playerIdentity = "";
        var selected = rows[_playerIndex];
        if (_playerIdentity != selected.Identity.ToString()) LoadPlayerDraft(selected);

        ui.Dim("IDENTITY  " + ShortIdentity(selected.Identity.ToString()));
        ui.Text("Name", ref _playerName);
        ui.Text("Class", ref _playerClass);
        ui.Slider("Level", ref _playerLevel, 1, 1000);
        ui.Slider("Experience", ref _playerExperience, 0, 10000000);
        ui.Slider("Max Health", ref _playerMaxHealth, 1, 1000000);
        ui.Slider("Health", ref _playerHealth, 0, Math.Max(1, _playerMaxHealth));
        ui.Text("Gold", ref _playerGold);
        ui.Slider("X", ref _playerX, -1000000, 1000000);
        ui.Slider(_spatialMode == 0 ? "Y" : "Z (DB Y)", ref _playerY, -1000000, 1000000);

        if (RiftWorldAdminSession.CanAdmin && ui.Button("SAVE PLAYER CHANGES"))
        {
            if (!ulong.TryParse(_playerGold, NumberStyles.Integer, CultureInfo.InvariantCulture, out _))
                RiftWorldAdminSession.LogMessage("Gold must be a non-negative whole number.");
            else if (_playerHealth > _playerMaxHealth)
                RiftWorldAdminSession.LogMessage("Health cannot exceed Max Health.");
            else
                RiftWorldAdminSession.EditRow("player", _playerIdentity, string.Join("\n", new[]
                {
                    "Name=" + Wire(_playerName), "ClassName=" + Wire(_playerClass),
                    "Level=" + _playerLevel.ToString(CultureInfo.InvariantCulture),
                    "Experience=" + _playerExperience.ToString(CultureInfo.InvariantCulture),
                    "Health=" + _playerHealth.ToString(CultureInfo.InvariantCulture),
                    "MaxHealth=" + _playerMaxHealth.ToString(CultureInfo.InvariantCulture),
                    "Gold=" + _playerGold.Trim(), "X=" + _playerX.ToString(CultureInfo.InvariantCulture),
                    "Y=" + _playerY.ToString(CultureInfo.InvariantCulture)
                }));
        }

        if (RiftWorldAdminSession.CanAdmin && ui.Button("FULL HEAL SELECTED PLAYER"))
            RiftWorldAdminSession.EditRow("player", _playerIdentity, "Health=" + _playerMaxHealth.ToString(CultureInfo.InvariantCulture));
        DrawDeleteAction(ui, "player", _playerIdentity, _playerName);
    }

    private void LoadPlayerDraft(PlayerCharacter p)
    {
        _playerIdentity = p.Identity.ToString();
        _playerName = p.Name;
        _playerClass = p.ClassName;
        _playerLevel = checked((int)Math.Min(p.Level, (uint)int.MaxValue));
        _playerExperience = checked((int)Math.Min(p.Experience, (uint)int.MaxValue));
        _playerHealth = checked((int)Math.Min(p.Health, (uint)int.MaxValue));
        _playerMaxHealth = checked((int)Math.Min(p.MaxHealth, (uint)int.MaxValue));
        _playerGold = p.Gold.ToString(CultureInfo.InvariantCulture);
        _playerX = p.X;
        _playerY = p.Y;
    }

    private void DrawMonstersPage(PanelBuilder ui)
    {
        ui.Heading("MOB / NPC  Â·  MONSTER CONTROL");
        var rows = RiftWorldAdminSession.Monsters;
        if (rows.Count == 0) { ui.Dim("No monsters are currently spawned in this database."); return; }
        if (_monsterIndex >= rows.Count) _monsterIndex = 0;
        string[] options = rows.Select(m => $"#{m.Id}  {m.Name}  {(m.IsBoss ? "BOSS" : "MOB")}").ToArray();
        if (ui.Dropdown("Monster", options, ref _monsterIndex)) _monsterDraftId = null;
        var selected = rows[_monsterIndex];
        if (_monsterDraftId != selected.Id) LoadMonsterDraft(selected);

        ui.Dim($"MONSTER ID  {selected.Id}    RIFT  {selected.RiftId}");
        ui.Text("Name", ref _monsterName);
        ui.Slider("Level", ref _monsterLevel, 1, 1000);
        ui.Slider("Max Health", ref _monsterMaxHealth, 1, 1000000);
        ui.Slider("Health", ref _monsterHealth, 0, Math.Max(1, _monsterMaxHealth));
        ui.Slider("XP Reward", ref _monsterExperienceReward, 0, 10000000);
        ui.Toggle("Boss", ref _monsterBoss);
        ui.Toggle("Alive", ref _monsterAlive);
        ui.Slider("X", ref _monsterX, -1000000, 1000000);
        ui.Slider(_spatialMode == 0 ? "Y" : "Z (DB Y)", ref _monsterY, -1000000, 1000000);

        if (RiftWorldAdminSession.CanAdmin && ui.Button("SAVE MONSTER CHANGES"))
        {
            if (_monsterHealth > _monsterMaxHealth)
                RiftWorldAdminSession.LogMessage("Monster health cannot exceed Max Health.");
            else
                SaveMonster(selected.Id);
        }
        int action = ui.Buttons("KILL", "REVIVE");
        if (RiftWorldAdminSession.CanAdmin && action == 0)
            RiftWorldAdminSession.EditRow("monster", selected.Id.ToString(CultureInfo.InvariantCulture), "Health=0\nIsAlive=false");
        if (RiftWorldAdminSession.CanAdmin && action == 1)
            RiftWorldAdminSession.EditRow("monster", selected.Id.ToString(CultureInfo.InvariantCulture),
                "Health=" + _monsterMaxHealth.ToString(CultureInfo.InvariantCulture) + "\nIsAlive=true");

        if (_host?.GetComponent<RiftWorldAdminComponent>() is { } component && RiftWorldAdminSession.CanAdmin)
        {
            if (ui.Button("CAST COMPONENT ABILITY AT SELECTED MONSTER"))
                RiftWorldAdminSession.CastAbility(component.AbilityCode, selected.Id);
        }
        DrawDeleteAction(ui, "monster", selected.Id.ToString(CultureInfo.InvariantCulture), _monsterName);
    }

    private void LoadMonsterDraft(Monster m)
    {
        _monsterDraftId = m.Id;
        _monsterName = m.Name;
        _monsterLevel = checked((int)Math.Min(m.Level, (uint)int.MaxValue));
        _monsterHealth = checked((int)Math.Min(m.Health, (uint)int.MaxValue));
        _monsterMaxHealth = checked((int)Math.Min(m.MaxHealth, (uint)int.MaxValue));
        _monsterExperienceReward = checked((int)Math.Min(m.ExperienceReward, (uint)int.MaxValue));
        _monsterBoss = m.IsBoss;
        _monsterAlive = m.IsAlive;
        _monsterX = m.X;
        _monsterY = m.Y;
    }

    private void SaveMonster(ulong id)
    {
        RiftWorldAdminSession.EditRow("monster", id.ToString(CultureInfo.InvariantCulture), string.Join("\n", new[]
        {
            "Name=" + Wire(_monsterName), "Level=" + _monsterLevel.ToString(CultureInfo.InvariantCulture),
            "Health=" + _monsterHealth.ToString(CultureInfo.InvariantCulture),
            "MaxHealth=" + _monsterMaxHealth.ToString(CultureInfo.InvariantCulture),
            "ExperienceReward=" + _monsterExperienceReward.ToString(CultureInfo.InvariantCulture),
            "IsBoss=" + _monsterBoss.ToString().ToLowerInvariant(),
            "IsAlive=" + _monsterAlive.ToString().ToLowerInvariant(),
            "X=" + _monsterX.ToString(CultureInfo.InvariantCulture), "Y=" + _monsterY.ToString(CultureInfo.InvariantCulture)
        }));
    }

    private void DrawRiftsPage(PanelBuilder ui)
    {
        ui.Heading("INSTANCES  /  RIFT CONTROL");
        var rows = RiftWorldAdminSession.Rifts;
        if (rows.Count == 0) { ui.Dim("No rift instances are currently present."); return; }
        if (_riftIndex >= rows.Count) _riftIndex = 0;
        string[] options = rows.Select(r => $"#{r.Id}  {r.Name}  {(r.IsActive ? "ACTIVE" : "INACTIVE")}").ToArray();
        if (ui.Dropdown("Rift", options, ref _riftIndex)) _riftDraftId = null;
        var selected = rows[_riftIndex];
        if (_riftDraftId != selected.Id) LoadRiftDraft(selected);

        ui.Dim("RIFT ID  " + selected.Id.ToString(CultureInfo.InvariantCulture));
        ui.Text("Name", ref _riftName);
        ui.Toggle("Active", ref _riftActive);
        ui.Slider("X", ref _riftX, -1000000, 1000000);
        ui.Slider(_spatialMode == 0 ? "Y" : "Z (DB Y)", ref _riftY, -1000000, 1000000);
        if (RiftWorldAdminSession.CanAdmin && ui.Button("SAVE RIFT CHANGES"))
            RiftWorldAdminSession.EditRow("rift", selected.Id.ToString(CultureInfo.InvariantCulture), string.Join("\n", new[]
            {
                "Name=" + Wire(_riftName), "IsActive=" + _riftActive.ToString().ToLowerInvariant(),
                "X=" + _riftX.ToString(CultureInfo.InvariantCulture), "Y=" + _riftY.ToString(CultureInfo.InvariantCulture)
            }));
        DrawDeleteAction(ui, "rift", selected.Id.ToString(CultureInfo.InvariantCulture), _riftName);
    }

    private void LoadRiftDraft(RiftInstance r)
    {
        _riftDraftId = r.Id;
        _riftName = r.Name;
        _riftActive = r.IsActive;
        _riftX = r.X;
        _riftY = r.Y;
    }

    private void DrawInventoryPage(PanelBuilder ui)
    {
        ui.Heading("ITEMS  /  INVENTORY");
        var rows = RiftWorldAdminSession.Inventory;
        if (rows.Count == 0) { ui.Dim("No inventory rows are currently present."); return; }
        if (_inventoryIndex >= rows.Count) _inventoryIndex = 0;
        string[] options = rows.Select(i => $"#{i.Id}  {i.Name}  [{i.Rarity}]").ToArray();
        if (ui.Dropdown("Item", options, ref _inventoryIndex)) _inventoryDraftId = null;
        var selected = rows[_inventoryIndex];
        if (_inventoryDraftId != selected.Id) LoadInventoryDraft(selected);

        ui.Dim("ITEM ID  " + selected.Id.ToString(CultureInfo.InvariantCulture));
        ui.Dim("OWNER  " + ShortIdentity(selected.Owner.ToString()));
        ui.Text("Name", ref _itemName);
        ui.Text("Rarity", ref _itemRarity);
        ui.Slider("Power", ref _itemPower, 0, 100000);
        if (RiftWorldAdminSession.CanAdmin && ui.Button("SAVE ITEM CHANGES"))
            RiftWorldAdminSession.EditRow("inventory", selected.Id.ToString(CultureInfo.InvariantCulture), string.Join("\n", new[]
            {
                "Name=" + Wire(_itemName), "Rarity=" + Wire(_itemRarity),
                "Power=" + _itemPower.ToString(CultureInfo.InvariantCulture)
            }));
        DrawDeleteAction(ui, "inventory", selected.Id.ToString(CultureInfo.InvariantCulture), _itemName);
    }

    private void LoadInventoryDraft(InventoryItem item)
    {
        _inventoryDraftId = item.Id;
        _itemName = item.Name;
        _itemRarity = item.Rarity;
        _itemPower = checked((int)Math.Min(item.Power, (uint)int.MaxValue));
    }

    private void DrawEventsPage(PanelBuilder ui)
    {
        ui.Heading("SERVER  /  WORLD COMMAND LOG");
        if (RiftWorldAdminSession.WorldCommands.Count == 0) ui.Dim("No admin command log entries yet.");
        foreach (var row in RiftWorldAdminSession.WorldCommands.Take(15))
            ui.Label($"{row.Kind}: {row.Message}", dim: true);

        ui.Separator();
        ui.Heading("MMO EVENT STREAM");
        if (RiftWorldAdminSession.MmoEvents.Count == 0) ui.Dim("No MMO events are currently in the subscribed cache.");
        foreach (var row in RiftWorldAdminSession.MmoEvents.Take(15))
            ui.Label($"{row.Kind}: {row.Message}", dim: true);
    }

    private void DrawDeleteAction(PanelBuilder ui, string table, string key, string label)
    {
        if (!RiftWorldAdminSession.CanAdmin) return;
        bool armed = _deleteTable == table && _deleteKey == key && DateTime.UtcNow <= _deleteExpires;
        if (!armed)
        {
            if (ui.Button("ARM DELETE  /  " + label))
            {
                _deleteTable = table;
                _deleteKey = key;
                _deleteLabel = label;
                _deleteExpires = DateTime.UtcNow.AddSeconds(8);
            }
            return;
        }

        ui.Dim("Delete is irreversible. Confirm within 8 seconds.");
        int action = ui.Buttons("CONFIRM DELETE", "CANCEL");
        if (action == 0)
        {
            RiftWorldAdminSession.DeleteRow(_deleteTable, _deleteKey);
            _deleteTable = _deleteKey = _deleteLabel = "";
        }
        else if (action == 1)
        {
            _deleteTable = _deleteKey = _deleteLabel = "";
        }
    }

    private static uint ToUInt(int value) => (uint)Math.Clamp(value, 0, int.MaxValue);
    private static string Wire(string value) => (value ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
    private static string ShortIdentity(string value) =>
        string.IsNullOrEmpty(value) ? "--" : value.Length <= 12 ? value : value[..6] + "..." + value[^4..];
}

