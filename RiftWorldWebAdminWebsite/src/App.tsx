import { useCallback, useEffect, useMemo, useRef, useState } from 'react';
import type { ReactNode } from 'react';
import { DbConnection, tables } from './module_bindings';

type AnyRow = Record<string, any>;
type AnyConnection = any;
type ModuleDef = { id: string; title: string; description: string; viewId: string; group: string; sortOrder: number; enabled: boolean; configJson: string };

type SessionReply = { ok: boolean; found?: boolean; token?: string; profile?: string; error?: string };

const STDB_URI = 'wss://maincloud.spacetimedb.com';
const DATABASE = 'my-spacetime-app-xch90';

const TABLE_NAMES = [
  'rift_world_admin_studio_module',
  'player_character', 'world_admin_settings', 'ability_definition', 'player_ability',
  'world_plot_parcel', 'world_plot_collaborator', 'world_plot_object', 'world_plot_audit',
  'world_plot_gate_monitor', 'world_plot_gate_policy', 'world_plot_gate_rule',
  'world_plot_gate_member', 'world_plot_gate_invitation', 'world_plot_gate_block',
  'world_plot_gate_occupant', 'world_plot_gate_audit', 'world_plot_gate_admission_result',
  'world_plot_town', 'world_plot_town_auction_listing', 'world_plot_town_auction_bid', 'world_plot_dungeon_config',
  'world_plot_ai_agent', 'world_plot_ai_npc', 'world_plot_ai_navmesh',
  'rift_world_cloud_plot_scene_layout', 'rift_world_cloud_my_plot_scene_chunks',
  'world_stream.world_chunks', 'world_stream.world_entities', 'world_stream.world_players',
  'world_command_log', 'mmo_event_log', 'monster', 'rift_instance',
];

const BUILT_INS: ModuleDef[] = [
  { id: 'overview', title: 'Overview', description: 'Live server state, connection health and system activity.', viewId: 'overview', group: 'Workspace', sortOrder: 0, enabled: true, configJson: '{}' },
  { id: 'players', title: 'Players & Characters', description: 'Player identities, character levels, health and balances.', viewId: 'players', group: 'Gameplay', sortOrder: 10, enabled: true, configJson: '{}' },
  { id: 'world-rules', title: 'World Rules', description: 'Encounter waves, bosses, respawn and damage settings.', viewId: 'world-rules', group: 'Gameplay', sortOrder: 20, enabled: true, configJson: '{}' },
  { id: 'abilities', title: 'Abilities', description: 'Ability catalog and server enablement.', viewId: 'abilities', group: 'Gameplay', sortOrder: 30, enabled: true, configJson: '{}' },
  { id: 'world-plots', title: 'Plots & Ownership', description: 'Plot parcels, owners, persistent scene metadata and collaborators.', viewId: 'world-plots', group: 'World', sortOrder: 40, enabled: true, configJson: '{}' },
  { id: 'gate', title: 'Gate & Admission', description: 'Per-plot gate monitors, admission policies, rules, members and blocks.', viewId: 'gate', group: 'World', sortOrder: 50, enabled: true, configJson: '{}' },
  { id: 'town-economy', title: 'Town Economy', description: 'Town progression, auction listings and bids.', viewId: 'town-economy', group: 'World', sortOrder: 60, enabled: true, configJson: '{}' },
  { id: 'worldstream', title: 'WorldStream', description: 'Live multiplayer players, chunks and world entities.', viewId: 'worldstream', group: 'Systems', sortOrder: 70, enabled: true, configJson: '{}' },
  { id: 'dungeons', title: 'Dungeons', description: 'Plot dungeon settings and instance requests.', viewId: 'dungeons', group: 'World', sortOrder: 80, enabled: true, configJson: '{}' },
  { id: 'world3d', title: 'World3D Cloud', description: 'Cloud scene layouts, revisions and current-client scene access.', viewId: 'world3d', group: 'Systems', sortOrder: 90, enabled: true, configJson: '{}' },
  { id: 'activity', title: 'Activity & Audits', description: 'Gate, plot and world activity records.', viewId: 'activity', group: 'Systems', sortOrder: 100, enabled: true, configJson: '{}' },
  { id: 'modules', title: 'Module Manager', description: 'Configure the server-backed Admin Studio navigation manifest.', viewId: 'modules', group: 'Workspace', sortOrder: 110, enabled: true, configJson: '{}' },
];

// Server manifests can select only a view that is already installed with this website.
// They cannot provide executable components or remote code.
const SAFE_VIEW_IDS = new Set(BUILT_INS.map(module => module.viewId));

function norm(value: string) { return value.replace(/[^a-z0-9]/gi, '').toLowerCase(); }
function isObject(value: unknown): value is Record<string, any> { return !!value && (typeof value === 'object' || typeof value === 'function'); }

function findPath(root: unknown, canonical: string): string[] | null {
  const wanted = norm(canonical);
  const stack: Array<{ value: any; path: string[] }> = [{ value: root, path: [] }];
  const visited = new Set<any>();
  while (stack.length) {
    const current = stack.pop()!;
    if (!isObject(current.value) || visited.has(current.value) || current.path.length > 5) continue;
    visited.add(current.value);
    let entries: Array<[string, any]> = [];
    try { entries = Object.entries(current.value); } catch { continue; }
    for (const [key, value] of entries) {
      const path = [...current.path, key];
      if (norm(path.join('.')) === wanted || (path.length === 1 && norm(key) === wanted)) return path;
      if (isObject(value) && path.length < 5) stack.push({ value, path });
    }
  }
  return null;
}

function atPath(root: any, path: string[] | null): any {
  if (!path) return undefined;
  return path.reduce((value, key) => value?.[key], root);
}

function tableRows(connection: AnyConnection | null, tableName: string): AnyRow[] {
  if (!connection) return [];
  const path = findPath(connection.db, tableName);
  const handle = atPath(connection.db, path);
  if (!handle || typeof handle.iter !== 'function') return [];
  try { return Array.from(handle.iter()) as AnyRow[]; } catch { return []; }
}

function field(row: AnyRow | undefined, name: string, fallback: any = ''): any {
  if (!row) return fallback;
  const wanted = norm(name);
  const entry = Object.entries(row).find(([key]) => norm(key) === wanted);
  return entry ? entry[1] : fallback;
}

function display(value: any): string {
  if (value === null || value === undefined || value === '') return '—';
  if (typeof value === 'boolean') return value ? 'Yes' : 'No';
  if (typeof value === 'bigint') return value.toString();
  if (typeof value === 'object') {
    if (typeof value.toHexString === 'function') return value.toHexString();
    if (typeof value.toString === 'function' && value.toString !== Object.prototype.toString) return value.toString();
    return JSON.stringify(value, (_key, item) => typeof item === 'bigint' ? item.toString() : item);
  }
  return String(value);
}

function numberValue(value: any, fallback = 0): number {
  const parsed = Number(value);
  return Number.isFinite(parsed) ? parsed : fallback;
}

function boolValue(value: any) { return value === true || value === 'true' || value === 1; }
function same(left: any, right: any) { return display(left).toLowerCase().replace(/^0x/, '') === display(right).toLowerCase().replace(/^0x/, ''); }
function rowId(row: AnyRow, key: string) { return display(field(row, key)); }

function rowsSnapshot(connection: AnyConnection) {
  const snapshot: Record<string, AnyRow[]> = {};
  for (const name of TABLE_NAMES) snapshot[name] = tableRows(connection, name);
  return snapshot;
}

function buildModules(manifest: AnyRow[]): ModuleDef[] {
  const byId = new Map(BUILT_INS.map(module => [module.id, module]));
  for (const row of manifest) {
    const id = display(field(row, 'module_id'));
    if (!id || id === '—') continue;
    const base = byId.get(id) || {
      id, title: id, description: 'Server-configured module. Its view must exist in the local safe renderer catalog.',
      viewId: '', group: 'Custom', sortOrder: 500, enabled: true, configJson: '{}',
    };
    byId.set(id, {
      ...base,
      title: display(field(row, 'title', base.title)),
      description: display(field(row, 'description', base.description)),
      viewId: display(field(row, 'view_id', base.viewId)),
      sortOrder: numberValue(field(row, 'sort_order'), base.sortOrder),
      enabled: boolValue(field(row, 'enabled', base.enabled)),
      configJson: display(field(row, 'config_json', base.configJson)),
    });
  }
  return [...byId.values()].sort((a, b) => a.sortOrder - b.sortOrder || a.title.localeCompare(b.title));
}

function short(value: any, max = 34) {
  const text = display(value);
  return text.length > max ? `${text.slice(0, max - 1)}…` : text;
}

function Table({ rows, columns, empty = 'No rows in the current subscription.' }: { rows: AnyRow[]; columns: Array<[string, string]>; empty?: string }) {
  if (!rows.length) return <div className="empty-state">{empty}</div>;
  return <div className="table-wrap"><table><thead><tr>{columns.map(([key, label]) => <th key={key}>{label}</th>)}</tr></thead><tbody>
    {rows.map((row, index) => <tr key={rowId(row, columns[0]?.[0] || 'id') + index}>{columns.map(([key]) => <td key={key}>{short(field(row, key))}</td>)}</tr>)}
  </tbody></table></div>;
}

function configSettings(json: string) {
  try {
    const value = JSON.parse(json || '{}');
    return value && typeof value === 'object' && !Array.isArray(value) ? value : {};
  } catch { return {}; }
}

function App() {
  const connectionRef = useRef<AnyConnection | null>(null);
  const lastDefaultPlotApplied = useRef('');
  const [connection, setConnection] = useState<AnyConnection | null>(null);
  const [identity, setIdentity] = useState('');
  const [status, setStatus] = useState('Not connected');
  const [connected, setConnected] = useState(false);
  const [loading, setLoading] = useState(false);
  const [missingTables, setMissingTables] = useState<string[]>([]);
  const [snapshot, setSnapshot] = useState<Record<string, AnyRow[]>>({});
  const [selectedModule, setSelectedModule] = useState('overview');
  const [search, setSearch] = useState('');
  const [selectedPlotId, setSelectedPlotId] = useState('plot-001');
  const [busy, setBusy] = useState(false);
  const [toast, setToast] = useState('');
  const [error, setError] = useState('');
  const [profile, setProfile] = useState('default');

  const [waves, setWaves] = useState('5');
  const [bosses, setBosses] = useState(true);
  const [respawn, setRespawn] = useState(true);
  const [damage, setDamage] = useState('100');

  const [gateEnabled, setGateEnabled] = useState(true);
  const [gatePolicyEnabled, setGatePolicyEnabled] = useState(true);
  const [accessMode, setAccessMode] = useState('invite-only');
  const [minLevel, setMinLevel] = useState('1');
  const [allowBuild, setAllowBuild] = useState(false);
  const [allowStations, setAllowStations] = useState(false);
  const [allowStorage, setAllowStorage] = useState(false);
  const [ruleId, setRuleId] = useState('web-rule-001');
  const [ruleSubject, setRuleSubject] = useState('item');
  const [ruleValue, setRuleValue] = useState("Warden's Relic");
  const [ruleEffect, setRuleEffect] = useState('deny');
  const [ruleMessage, setRuleMessage] = useState('This item is not permitted inside this plot.');
  const [memberIdentity, setMemberIdentity] = useState('');
  const [memberRole, setMemberRole] = useState('builder');
  const [inviteIdentity, setInviteIdentity] = useState('');
  const [inviteRole, setInviteRole] = useState('visitor');
  const [inviteMinutes, setInviteMinutes] = useState('60');
  const [blockIdentity, setBlockIdentity] = useState('');
  const [blockReason, setBlockReason] = useState('Blocked by the plot owner or administrator.');

  const [moduleDraftId, setModuleDraftId] = useState('overview');
  const [moduleDraftTitle, setModuleDraftTitle] = useState('Overview');
  const [moduleDraftDescription, setModuleDraftDescription] = useState('Live server state and connection health.');
  const [moduleDraftView, setModuleDraftView] = useState('overview');
  const [moduleDraftOrder, setModuleDraftOrder] = useState('0');
  const [moduleDraftEnabled, setModuleDraftEnabled] = useState(true);
  const [moduleDraftConfig, setModuleDraftConfig] = useState('{\n  "readOnly": false,\n  "requireConfirmation": true,\n  "refreshIntervalMs": 1000,\n  "defaultPlotId": "plot-001",\n  "permissionProfile": "standard"\n}');

  const data = useMemo(() => ({
    players: snapshot.player_character || [],
    rules: snapshot.world_admin_settings || [],
    abilities: snapshot.ability_definition || [],
    plots: snapshot.world_plot_parcel || [],
    gateMonitors: snapshot.world_plot_gate_monitor || [],
    gatePolicies: snapshot.world_plot_gate_policy || [],
    gateRules: snapshot.world_plot_gate_rule || [],
    gateMembers: snapshot.world_plot_gate_member || [],
    gateInvitations: snapshot.world_plot_gate_invitation || [],
    gateBlocks: snapshot.world_plot_gate_block || [],
    gateOccupants: snapshot.world_plot_gate_occupant || [],
    gateAudits: snapshot.world_plot_gate_audit || [],
    gateAdmissions: snapshot.world_plot_gate_admission_result || [],
    collaborators: snapshot.world_plot_collaborator || [],
    plotAudits: snapshot.world_plot_audit || [],
    sceneLayouts: snapshot.rift_world_cloud_plot_scene_layout || [],
    sceneChunks: snapshot.rift_world_cloud_my_plot_scene_chunks || [],
    towns: snapshot.world_plot_town || [],
    auctions: snapshot.world_plot_town_auction_listing || [],
    bids: snapshot.world_plot_town_auction_bid || [],
    worldPlayers: snapshot['world_stream.world_players'] || [],
    worldChunks: snapshot['world_stream.world_chunks'] || [],
    worldEntities: snapshot['world_stream.world_entities'] || [],
    dungeons: snapshot.world_plot_dungeon_config || [],
    modules: buildModules(snapshot.rift_world_admin_studio_module || []),
  }), [snapshot]);

  const visibleModules = useMemo(() => data.modules.filter(module =>
    (module.enabled || module.id === 'modules' || module.id === 'overview') &&
    (!search.trim() || `${module.title} ${module.group} ${module.description}`.toLowerCase().includes(search.toLowerCase()))
  ), [data.modules, search]);

  const selected = data.modules.find(module => module.id === selectedModule) || data.modules[0];
  const selectedViewId = selected?.viewId || selected?.id || '';
  const selectedPlot = data.plots.find(plot => same(field(plot, 'plot_id'), selectedPlotId)) || data.plots[0];
  const activePlotId = selectedPlot ? display(field(selectedPlot, 'plot_id')) : selectedPlotId;
  const selectedGateMonitor = data.gateMonitors.find(row => same(field(row, 'plot_id'), activePlotId));
  const selectedGatePolicy = data.gatePolicies.find(row => same(field(row, 'plot_id'), activePlotId));
  const plotRules = data.gateRules.filter(row => same(field(row, 'plot_id'), activePlotId));
  const plotMembers = data.gateMembers.filter(row => same(field(row, 'plot_id'), activePlotId));
  const plotInvitations = data.gateInvitations.filter(row => same(field(row, 'plot_id'), activePlotId));
  const plotBlocks = data.gateBlocks.filter(row => same(field(row, 'plot_id'), activePlotId));
  const plotOccupants = data.gateOccupants.filter(row => same(field(row, 'plot_id'), activePlotId));
  const plotLayout = data.sceneLayouts.find(row => same(field(row, 'plot_id'), activePlotId));
  const selectedModuleManifestRow = (snapshot.rift_world_admin_studio_module || []).find(row => same(field(row, 'module_id'), selectedModule));
  const selectedModuleManifestKey = selectedModuleManifestRow
    ? ['module_id', 'title', 'description', 'view_id', 'sort_order', 'enabled', 'config_json'].map(key => display(field(selectedModuleManifestRow, key))).join('\u001f')
    : 'default:' + selectedModule;
  const selectedGateStateKey = [
    selectedGateMonitor ? ['plot_id', 'enabled', 'revision', 'updated_at'].map(key => display(field(selectedGateMonitor, key))).join(':') : 'no-monitor',
    selectedGatePolicy ? ['plot_id', 'enabled', 'access_mode', 'minimum_player_level', 'allow_visitors_to_build', 'allow_visitors_to_use_stations', 'allow_visitors_to_open_storage', 'updated_unix_microseconds'].map(key => display(field(selectedGatePolicy, key))).join(':') : 'no-policy',
  ].join('|');
  const worldSettingsRow = data.rules.find((row: AnyRow) => numberValue(field(row, 'id')) === 1) || data.rules[0];
  const selectedWorldSettingsKey = worldSettingsRow
    ? ['wave_spawn_count', 'bosses_enabled', 'respawn_enabled', 'ability_damage_multiplier_percent'].map(key => display(field(worldSettingsRow, key))).join('|')
    : 'no-world-settings';
  const moduleSettings = selected ? configSettings(selected.configJson) : {};
  const isReadOnly = moduleSettings.readOnly === true || moduleSettings.permissionProfile === 'read-only';
  const requireConfirmation = moduleSettings.requireConfirmation !== false;
  const refreshIntervalMs = Math.max(200, Math.min(10000, numberValue(moduleSettings.refreshIntervalMs, 1000)));

  const syncSnapshot = useCallback((conn: AnyConnection) => {
    setSnapshot(rowsSnapshot(conn));
  }, []);

  const disconnect = useCallback(() => {
    const conn = connectionRef.current;
    connectionRef.current = null;
    setConnection(null);
    setConnected(false);
    setIdentity('');
    setStatus('Disconnected');
    if (conn && typeof conn.disconnect === 'function') conn.disconnect();
  }, []);

  const connect = useCallback(async () => {
    setLoading(true);
    setError('');
    setToast('Looking for the existing Game3D Maincloud profile token…');
    try {
      const sessionResponse = await fetch('/api/session', { cache: 'no-store' });
      const session = await sessionResponse.json() as SessionReply;
      if (!sessionResponse.ok || !session.found || !session.token) {
        throw new Error(session.error || 'No saved Maincloud Game3D token was found. Start Game3D and connect once first.');
      }
      setProfile(session.profile || 'default');
      setStatus('Connecting to Maincloud…');
      const builder = DbConnection.builder()
        .withUri(STDB_URI)
        .withDatabaseName(DATABASE)
        .withToken(session.token)
        .withAutomaticReconnect({ minDelayMs: 1000, maxDelayMs: 20000 })
        .onConnect((conn: AnyConnection, connectedIdentity: any, token: string) => {
          connectionRef.current = conn;
          setConnection(conn);
          setIdentity(typeof connectedIdentity?.toHexString === 'function' ? connectedIdentity.toHexString() : display(connectedIdentity));
          setStatus('Connected · applying live subscriptions…');
          setToast('Using the Game3D profile identity. No new admin identity was created.');
          // Persist a refreshed SDK token back to the same profile token file, through localhost only.
          void fetch('/api/session', {
            method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ token }),
          }).catch(() => undefined);

          const subscriptions: any[] = [];
          const missing: string[] = [];
          for (const tableName of TABLE_NAMES) {
            const path = findPath(tables, tableName);
            const handle = atPath(tables, path);
            if (handle) subscriptions.push(handle);
            else missing.push(tableName);
          }
          setMissingTables(missing);
          if (!subscriptions.length) {
            setError('The generated bindings did not expose any of the expected public tables. Regenerate the web bindings from the exact Maincloud WASM.');
            return;
          }
          conn.subscriptionBuilder()
            .onApplied(() => {
              syncSnapshot(conn);
              setConnected(true);
              setStatus('LIVE · Maincloud subscription applied');
              setToast(`Live subscription active · ${subscriptions.length} table/view bindings attached.`);
            })
            .onError((_ctx: any, err: Error) => {
              setStatus('Subscription error');
              setError(err?.message || String(err));
            })
            .subscribe(subscriptions);

          for (const tableName of TABLE_NAMES) {
            const path = findPath(conn.db, tableName);
            const handle = atPath(conn.db, path);
            if (!handle) continue;
            const refresh = () => syncSnapshot(conn);
            try {
              handle.onInsert?.(refresh);
              handle.onUpdate?.(refresh);
              handle.onDelete?.(refresh);
            } catch { /* Some generated view handles expose only iteration. */ }
          }
        })
        .onAutomaticReconnect((_conn: AnyConnection, connectedIdentity: any, token: string) => {
          setIdentity(typeof connectedIdentity?.toHexString === 'function' ? connectedIdentity.toHexString() : display(connectedIdentity));
          setStatus('Reconnected · refreshing Maincloud subscription…');
          void fetch('/api/session', {
            method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ token }),
          }).catch(() => undefined);
        })
        .onConnectError((_ctx: any, err: Error, attempt?: number, delayMs?: number) => {
          setConnected(false);
          setStatus(attempt ? `Reconnect attempt ${attempt} in ${Math.round((delayMs || 0) / 1000)}s` : 'Connection rejected');
          setError(err?.message || String(err));
        })
        .onDisconnect((_ctx: any, err?: Error, attempt?: number, delayMs?: number) => {
          setConnected(false);
          setStatus(attempt ? `Disconnected · retry ${attempt} in ${Math.round((delayMs || 0) / 1000)}s` : 'Disconnected');
          if (err) setError(err.message);
        });
      const conn = builder.build();
      connectionRef.current = conn;
    } catch (err: any) {
      setStatus('Not connected');
      setError(err?.message || String(err));
    } finally {
      setLoading(false);
    }
  }, [syncSnapshot]);

  useEffect(() => () => {
    const conn = connectionRef.current;
    connectionRef.current = null;
    try { conn?.disconnect?.(); } catch { /* Ignore teardown errors. */ }
  }, []);

  useEffect(() => {
    const configuredPlot = typeof moduleSettings.defaultPlotId === 'string' ? moduleSettings.defaultPlotId.trim() : '';
    const marker = selectedModule + ':' + configuredPlot;
    if (configuredPlot && data.plots.some((plot: AnyRow) => same(field(plot, 'plot_id'), configuredPlot)) && lastDefaultPlotApplied.current !== marker) {
      lastDefaultPlotApplied.current = marker;
      setSelectedPlotId(configuredPlot);
    }
  }, [selectedModule, moduleSettings.defaultPlotId, data.plots]);

  useEffect(() => {
    if (!selected) return;
    if (!selectedModuleManifestRow) {
      setModuleDraftId(selected.id);
      setModuleDraftTitle(selected.title);
      setModuleDraftDescription(selected.description);
      setModuleDraftView(selected.viewId || selected.id);
      setModuleDraftOrder(String(selected.sortOrder));
      setModuleDraftEnabled(selected.enabled);
      setModuleDraftConfig(JSON.stringify(configSettings(selected.configJson), null, 2));
      return;
    }
    setModuleDraftId(display(field(selectedModuleManifestRow, 'module_id')));
    setModuleDraftTitle(display(field(selectedModuleManifestRow, 'title')));
    setModuleDraftDescription(display(field(selectedModuleManifestRow, 'description')));
    setModuleDraftView(display(field(selectedModuleManifestRow, 'view_id')));
    setModuleDraftOrder(display(field(selectedModuleManifestRow, 'sort_order')));
    setModuleDraftEnabled(boolValue(field(selectedModuleManifestRow, 'enabled')));
    setModuleDraftConfig(JSON.stringify(configSettings(display(field(selectedModuleManifestRow, 'config_json', '{}'))), null, 2));
  }, [selectedModule, selectedModuleManifestKey]);

  useEffect(() => {
    if (!worldSettingsRow) return;
    setWaves(display(field(worldSettingsRow, 'wave_spawn_count', 5)));
    setBosses(boolValue(field(worldSettingsRow, 'bosses_enabled', true)));
    setRespawn(boolValue(field(worldSettingsRow, 'respawn_enabled', true)));
    setDamage(display(field(worldSettingsRow, 'ability_damage_multiplier_percent', 100)));
  }, [selectedWorldSettingsKey]);

  useEffect(() => {
    setGateEnabled(selectedGateMonitor ? boolValue(field(selectedGateMonitor, 'enabled')) : true);
    if (selectedGatePolicy) {
      setGatePolicyEnabled(boolValue(field(selectedGatePolicy, 'enabled', true)));
      setAccessMode(display(field(selectedGatePolicy, 'access_mode', 'invite-only')));
      setMinLevel(display(field(selectedGatePolicy, 'minimum_player_level', 1)));
      setAllowBuild(boolValue(field(selectedGatePolicy, 'allow_visitors_to_build')));
      setAllowStations(boolValue(field(selectedGatePolicy, 'allow_visitors_to_use_stations')));
      setAllowStorage(boolValue(field(selectedGatePolicy, 'allow_visitors_to_open_storage')));
    } else {
      setGatePolicyEnabled(true);
      setAccessMode('invite-only');
      setMinLevel('1');
      setAllowBuild(false);
      setAllowStations(false);
      setAllowStorage(false);
    }
  }, [activePlotId, selectedGateStateKey]);

  useEffect(() => {
    if (!connected || !connection) return;
    const timer = window.setInterval(() => syncSnapshot(connection), refreshIntervalMs);
    return () => window.clearInterval(timer);
  }, [connected, connection, refreshIntervalMs, syncSnapshot]);

  const callReducer = useCallback(async (name: string, args: Record<string, any>, confirmation?: string) => {
    const conn = connectionRef.current;
    if (!conn || !connected) {
      setError('No live Maincloud connection. No reducer was sent.');
      return;
    }
    if (confirmation && requireConfirmation && !window.confirm(confirmation)) return;
    setBusy(true);
    setError('');
    try {
      const path = findPath(conn.reducers, name);
      const reducer = atPath(conn.reducers, path);
      if (typeof reducer !== 'function') throw new Error(`Reducer '${name}' was not found in the generated Maincloud bindings.`);
      await reducer(args);
      setToast(`${name.replace(/_/g, ' ')} request sent. The server remains authoritative.`);
      syncSnapshot(conn);
    } catch (err: any) {
      setError(err?.message || String(err));
    } finally {
      setBusy(false);
    }
  }, [connected, syncSnapshot, requireConfirmation]);

  const enableModule = (module: ModuleDef, enabled: boolean) => callReducer(
    'set_rift_world_admin_studio_module_enabled', { moduleId: module.id, enabled },
    `${enabled ? 'Enable' : 'Disable'} the '${module.title}' module in the shared server-backed Admin Studio?`
  );

  const saveModule = async () => {
    let parsed: any;
    try { parsed = JSON.parse(moduleDraftConfig || '{}'); }
    catch { setError('Module ConfigJson must be valid JSON.'); return; }
    if (!parsed || typeof parsed !== 'object' || Array.isArray(parsed)) { setError('Module ConfigJson must be a JSON object.'); return; }
    await callReducer('upsert_rift_world_admin_studio_module', {
      moduleId: moduleDraftId.trim(), title: moduleDraftTitle.trim(), description: moduleDraftDescription.trim(),
      viewId: moduleDraftView.trim(), sortOrder: Math.max(0, Math.trunc(numberValue(moduleDraftOrder))),
      enabled: moduleDraftEnabled, configJson: JSON.stringify(parsed),
    }, `Save the server-backed Admin Studio module '${moduleDraftId}'? This updates its title, description, order, enabled flag and JSON settings.`);
  };

  const saveWorldRules = () => callReducer('admin_set_world_rules', {
    waveSpawnCount: Math.max(0, Math.min(100, Math.trunc(numberValue(waves)))),
    bossesEnabled: bosses, respawnEnabled: respawn,
    damageMultiplierPercent: Math.max(0, Math.min(2000, Math.trunc(numberValue(damage)))),
  }, 'Apply these global world encounter settings to Maincloud?');

  const saveGateMonitor = () => callReducer('owner_configure_world_plot_gate_monitor', { plotId: activePlotId, enabled: gateEnabled }, `Change the Gate Monitor state for ${activePlotId}? The server will verify that this identity can manage the plot.`);
  const saveGatePolicy = () => callReducer('owner_save_world_plot_gate_policy', {
    plotId: activePlotId, enabled: gatePolicyEnabled, accessMode, minimumPlayerLevel: Math.max(0, Math.trunc(numberValue(minLevel))),
    allowVisitorsToBuild: allowBuild, allowVisitorsToUseStations: allowStations, allowVisitorsToOpenStorage: allowStorage,
  }, `Save the gate access policy for ${activePlotId}?`);

  return <div className="app-shell">
    <aside className="sidebar">
      <div className="brand"><div className="brand-mark">RW</div><div><strong>RIFTWORLD</strong><span>WEB ADMIN STUDIO</span></div></div>
      <div className="connection-card">
        <div className="connection-top"><span className={`status-dot ${connected ? 'online' : 'offline'}`} /><span>{connected ? 'MAINcloud live' : 'Not connected'}</span></div>
        <div className="db-name">{DATABASE}</div>
        <div className="server-name">maincloud.spacetimedb.com</div>
        <button className="connect-button" onClick={connected ? disconnect : connect} disabled={loading || busy}>
          {loading ? 'CONNECTING…' : connected ? 'DISCONNECT' : 'CONNECT GAME3D PROFILE'}
        </button>
        {identity && <div className="identity-line"><span>IDENTITY</span><code title={identity}>{identity.slice(0, 12)}…{identity.slice(-8)}</code></div>}
      </div>

      <label className="nav-search"><span>⌕</span><input value={search} onChange={e => setSearch(e.target.value)} placeholder="Find an editor" /></label>
      <nav className="module-nav">
        {visibleModules.map(module => <button key={module.id} className={`nav-item ${selectedModule === module.id ? 'active' : ''}`} onClick={() => setSelectedModule(module.id)}>
          <span className="nav-icon">{iconFor(module.viewId || module.id)}</span><span className="nav-label">{module.title}</span>
          {!module.enabled && <span className="off-mark">OFF</span>}
        </button>)}
        {!visibleModules.length && <div className="nav-empty">No matching editors.</div>}
      </nav>
      <div className="sidebar-footer"><span className="live-pulse" /> SERVER-DRIVEN MANIFEST <small>Local safe renderer allow-list</small></div>
    </aside>

    <main className="main-content">
      <header className="topbar">
        <div><div className="breadcrumb">RIFTWORLD <span>/</span> ADMIN STUDIO <span>/</span> {selected?.title.toUpperCase()}</div><h1>{selected?.title || 'Admin Studio'}</h1><p>{selected?.description || 'Maincloud administration workspace.'}</p></div>
        <div className="topbar-actions"><div className={`live-badge ${connected ? 'good' : 'muted'}`}><span className="status-dot" />{status}</div><button className="ghost-button" onClick={() => connectionRef.current && syncSnapshot(connectionRef.current)} disabled={!connected}>↻ Refresh</button></div>
      </header>

      {(toast || error) && <div className={`notice ${error ? 'notice-error' : 'notice-ok'}`}><span>{error ? '!' : '✓'}</span><div>{error || toast}</div><button onClick={() => { setToast(''); setError(''); }}>×</button></div>}

      {!connected ? <section className="connect-gate card"><div className="connect-illustration">☁</div><div><div className="eyebrow">LOCAL GAME3D SESSION</div><h2>Connect your existing Maincloud identity</h2><p>This website reads the saved Game3D token on this PC through a localhost-only helper. It does not create a new player identity, ask you to paste a token, or open another database.</p><div className="connect-steps"><span>01 · Start Game3D</span><span>02 · Connect to Maincloud</span><span>03 · Click Connect Game3D Profile</span></div><button className="primary-button" onClick={connect} disabled={loading}>{loading ? 'CONNECTING…' : 'Connect existing Game3D profile'}</button></div></section> : <>
        {selectedViewId === 'overview' && <OverviewPage data={data} identity={identity} missingTables={missingTables} config={moduleSettings} />}
        {selectedViewId === 'players' && <PlayersPage rows={data.players} />}
        {selectedViewId === 'world-rules' && <WorldRulesPage data={data} waves={waves} setWaves={setWaves} bosses={bosses} setBosses={setBosses} respawn={respawn} setRespawn={setRespawn} damage={damage} setDamage={setDamage} save={saveWorldRules} spawn={() => callReducer('admin_spawn_extra_wave', {}, 'Spawn an extra encounter wave on the live world?')} busy={busy} readOnly={isReadOnly} />}
        {selectedViewId === 'abilities' && <AbilitiesPage rows={data.abilities} callReducer={callReducer} busy={busy} readOnly={isReadOnly} />}
        {selectedViewId === 'world-plots' && <PlotsPage plots={data.plots} layouts={data.sceneLayouts} collaborators={data.collaborators} selectedPlotId={activePlotId} setSelectedPlotId={setSelectedPlotId} />}
        {selectedViewId === 'gate' && <GatePage plotId={activePlotId} plots={data.plots} selectedPlotId={selectedPlotId} setSelectedPlotId={setSelectedPlotId} monitor={selectedGateMonitor} policy={selectedGatePolicy} enabled={gateEnabled} setEnabled={setGateEnabled} policyEnabled={gatePolicyEnabled} setPolicyEnabled={setGatePolicyEnabled} accessMode={accessMode} setAccessMode={setAccessMode} minLevel={minLevel} setMinLevel={setMinLevel} allowBuild={allowBuild} setAllowBuild={setAllowBuild} allowStations={allowStations} setAllowStations={setAllowStations} allowStorage={allowStorage} setAllowStorage={setAllowStorage} saveMonitor={saveGateMonitor} savePolicy={saveGatePolicy} rules={plotRules} members={plotMembers} invitations={plotInvitations} blocks={plotBlocks} occupants={plotOccupants} audits={data.gateAudits.filter(row => same(field(row, 'plot_id'), activePlotId))} admissions={data.gateAdmissions.filter(row => same(field(row, 'plot_id'), activePlotId))} ruleId={ruleId} setRuleId={setRuleId} ruleSubject={ruleSubject} setRuleSubject={setRuleSubject} ruleValue={ruleValue} setRuleValue={setRuleValue} ruleEffect={ruleEffect} setRuleEffect={setRuleEffect} ruleMessage={ruleMessage} setRuleMessage={setRuleMessage} memberIdentity={memberIdentity} setMemberIdentity={setMemberIdentity} memberRole={memberRole} setMemberRole={setMemberRole} inviteIdentity={inviteIdentity} setInviteIdentity={setInviteIdentity} inviteRole={inviteRole} setInviteRole={setInviteRole} inviteMinutes={inviteMinutes} setInviteMinutes={setInviteMinutes} blockIdentity={blockIdentity} setBlockIdentity={setBlockIdentity} blockReason={blockReason} setBlockReason={setBlockReason} callReducer={callReducer} busy={busy} readOnly={isReadOnly} />}
        {selectedViewId === 'town-economy' && <TownPage towns={data.towns} auctions={data.auctions} bids={data.bids} />}
        {selectedViewId === 'worldstream' && <WorldStreamPage players={data.worldPlayers} chunks={data.worldChunks} entities={data.worldEntities} />}
        {selectedViewId === 'dungeons' && <DungeonsPage plots={data.plots} dungeons={data.dungeons} callReducer={callReducer} busy={busy} readOnly={isReadOnly} />}
        {selectedViewId === 'world3d' && <CloudScenesPage layouts={data.sceneLayouts} chunks={data.sceneChunks} plots={data.plots} />}
        {selectedViewId === 'activity' && <ActivityPage gateAudits={data.gateAudits} plotAudits={data.plotAudits} worldCommands={snapshot.world_command_log || []} />}
        {(selected?.id === 'modules' || selectedViewId === 'modules') && <ModulesPage modules={data.modules} selected={selected} draftId={moduleDraftId} setDraftId={setModuleDraftId} title={moduleDraftTitle} setTitle={setModuleDraftTitle} description={moduleDraftDescription} setDescription={setModuleDraftDescription} view={moduleDraftView} setView={setModuleDraftView} order={moduleDraftOrder} setOrder={setModuleDraftOrder} enabled={moduleDraftEnabled} setEnabled={setModuleDraftEnabled} config={moduleDraftConfig} setConfig={setModuleDraftConfig} onSave={saveModule} onToggle={enableModule} loadDraft={(module: ModuleDef) => { setModuleDraftId(module.id); setModuleDraftTitle(module.title); setModuleDraftDescription(module.description); setModuleDraftView(module.viewId); setModuleDraftOrder(String(module.sortOrder)); setModuleDraftEnabled(module.enabled); setModuleDraftConfig(JSON.stringify(configSettings(module.configJson), null, 2)); }} busy={busy} />}
        {selected && selected?.id !== 'modules' && !SAFE_VIEW_IDS.has(selectedViewId) && <UnknownModule module={selected} />}
      </>}

      <footer className="page-footer"><span>RIFTWORLD MAINcloud · SAME DATABASE AS GAME3D</span><span>Server reducers remain the authorization authority · {profile}</span></footer>
    </main>
  </div>;
}

function iconFor(id: string) {
  const icons: Record<string, string> = { overview: '◫', players: '♙', 'world-rules': '⚙', abilities: '✧', 'world-plots': '⌂', gate: '⛨', 'town-economy': '¤', worldstream: '◎', dungeons: '⌘', world3d: '▧', activity: '≋', modules: '▦' };
  return icons[id] || '◇';
}

function Metric({ label, value, helper, accent = '' }: { label: string; value: string | number; helper?: string; accent?: string }) {
  return <div className={`metric-card ${accent}`}><div className="metric-label">{label}</div><div className="metric-value">{value}</div>{helper && <div className="metric-helper">{helper}</div>}</div>;
}

function Section({ title, description, action, children }: { title: string; description?: string; action?: ReactNode; children: ReactNode }) {
  return <section className="card section-card"><div className="section-heading"><div><h2>{title}</h2>{description && <p>{description}</p>}</div>{action}</div>{children}</section>;
}

function OverviewPage({ data, identity, missingTables, config }: { data: any; identity: string; missingTables: string[]; config: any }) {
  return <div className="page-grid">
    <div className="metrics-grid">
      <Metric label="PLAYER CHARACTERS" value={data.players.length} helper="Subscribed live rows" />
      <Metric label="OWNED PLOTS" value={data.plots.filter((row: AnyRow) => boolValue(field(row, 'owned'))).length} helper={`${data.plots.length} total parcels`} />
      <Metric label="GATE RULES" value={data.gateRules.length} helper={`${data.gateMonitors.length} monitor records`} />
      <Metric label="CLOUD SCENES" value={data.sceneLayouts.length} helper="Public scene layout manifests" accent="metric-gold" />
    </div>
    <div className="two-col">
      <Section title="Maincloud connection" description="Live browser connection using the existing Game3D profile identity.">
        <div className="detail-list"><Detail label="DATABASE" value={DATABASE} /><Detail label="SERVER" value="maincloud.spacetimedb.com" /><Detail label="IDENTITY" value={identity} /><Detail label="DATA MODE" value="Live subscriptions · server reducers" /></div>
      </Section>
      <Section title="Connected gameplay systems" description="Public projections currently available to this connection.">
        <div className="system-list">{[['Plots & ownership', data.plots.length], ['Gate members', data.gateMembers.length], ['Gate invitations', data.gateInvitations.length], ['Active occupants', data.gateOccupants.length], ['Town auctions', data.auctions.length], ['WorldStream players', data.worldPlayers.length]].map(([label, value]) => <div className="system-row" key={String(label)}><span>{label}</span><strong>{value}</strong></div>)}</div>
      </Section>
    </div>
    {missingTables.length > 0 && <Section title="Binding compatibility notice" description="Some requested data accessors were not found in the generated bindings. This can happen when a table is private or not included in the current module build."><div className="tag-cloud">{missingTables.map(name => <code key={name}>{name}</code>)}</div></Section>}
    <CustomWidgets definitions={config?.widgets} data={data} />
    <Section title="Architecture" description="The website is a second client connection to the same Maincloud database; it does not create a second database or alter Game3D's connection owner.">
      <div className="architecture-line"><div className="arch-node">Game3D · NetClient</div><span>Same saved identity token</span><div className="arch-node">Web Admin Studio</div><span>Both connect to</span><div className="arch-node maincloud-node">SpacetimeDB Maincloud</div></div>
    </Section>
  </div>;
}

function CustomWidgets({ definitions, data }: { definitions: any; data: any }) {
  if (!Array.isArray(definitions) || definitions.length === 0) return null;
  const sources: Record<string, AnyRow[]> = {
    players: data.players, plots: data.plots, gateRules: data.gateRules,
    gateMembers: data.gateMembers, gateInvitations: data.gateInvitations,
    gateBlocks: data.gateBlocks, gateOccupants: data.gateOccupants,
    gateAudits: data.gateAudits, gateAdmissions: data.gateAdmissions, plotAudits: data.plotAudits,
    cloudScenes: data.sceneLayouts, towns: data.towns, auctions: data.auctions,
    bids: data.bids, worldPlayers: data.worldPlayers,
    worldChunks: data.worldChunks, worldEntities: data.worldEntities,
    dungeons: data.dungeons,
  };
  const widgets = definitions.filter((widget: any) => widget &&
    (widget.type === 'metric' || widget.type === 'table') &&
    typeof widget.source === 'string' && Object.prototype.hasOwnProperty.call(sources, widget.source)
  ).slice(0, 12);
  if (!widgets.length) return null;
  return <section className="custom-widget-section"><div className="custom-widget-heading"><span className="eyebrow">SERVER-CONFIGURED DASHBOARD</span><span className="pill pill-good">SAFE WIDGETS</span></div><div className="custom-widget-grid">
    {widgets.map((widget: any, index: number) => {
      const rows = sources[widget.source] || [];
      const title = typeof widget.title === 'string' ? widget.title.slice(0, 72) : widget.source;
      if (widget.type === 'metric') return <div className="custom-widget-card" key={`${widget.source}-${index}`}><div className="metric-label">{title}</div><div className="metric-value">{rows.length}</div><div className="metric-helper">Rows in live subscription · {widget.source}</div></div>;
      const columns = (Array.isArray(widget.columns) ? widget.columns : []).filter((column: any) => typeof column === 'string' && /^[A-Za-z][A-Za-z0-9_]{0,47}$/.test(column)).slice(0, 8).map((column: string) => [column, column.replace(/_/g, ' ')] as [string, string]);
      const safeColumns: Array<[string, string]> = columns.length ? columns : [['id', 'ID']];
      return <div className="custom-widget-table" key={`${widget.source}-${index}`}><h3>{title}</h3><p>{widget.source} · {rows.length} rows</p><Table rows={rows.slice(0, 25)} columns={safeColumns} empty="No live rows in this data source." /></div>;
    })}
  </div></section>;
}

function Detail({ label, value }: { label: string; value: string }) { return <div className="detail-row"><span>{label}</span><strong title={value}>{short(value, 48)}</strong></div>; }

function PlayersPage({ rows }: { rows: AnyRow[] }) {
  return <div className="page-grid"><div className="metrics-grid"><Metric label="CHARACTERS" value={rows.length} /><Metric label="TOTAL LEVELS" value={rows.reduce((sum, row) => sum + numberValue(field(row, 'level')), 0)} /><Metric label="TOTAL GOLD" value={rows.reduce((sum, row) => sum + numberValue(field(row, 'gold')), 0).toLocaleString()} /></div><Section title="Player characters" description="The public character projection. Sensitive private session data is not exposed here."><Table rows={rows} columns={ [['identity', 'Identity'], ['name', 'Name'], ['class_name', 'Class'], ['level', 'Level'], ['experience', 'XP'], ['health', 'Health'], ['max_health', 'Max HP'], ['gold', 'Gold']] } /></Section></div>;
}

function WorldRulesPage(props: any) {
  const settings = props.data.rules.find((row: AnyRow) => numberValue(field(row, 'id')) === 1) || props.data.rules[0];
  return <div className="page-grid"><Section title="Global encounter settings" description="Changes are sent through the existing admin reducer. The server checks the sender's admin permission.">
    {!settings && <div className="empty-state">world_admin_settings row is not currently subscribed.</div>}
    <div className="form-grid"><Field label="Wave spawn count"><input type="number" min="0" max="100" value={props.waves} onChange={e => props.setWaves(e.target.value)} /></Field><Field label="Ability damage multiplier (%)"><input type="number" min="0" max="2000" value={props.damage} onChange={e => props.setDamage(e.target.value)} /></Field><label className="check-field"><input type="checkbox" checked={props.bosses} onChange={e => props.setBosses(e.target.checked)} /> Boss spawning enabled</label><label className="check-field"><input type="checkbox" checked={props.respawn} onChange={e => props.setRespawn(e.target.checked)} /> Respawn waves enabled</label></div>
    {settings && <div className="current-values"><span>SERVER CURRENTLY</span><strong>Waves {display(field(settings, 'wave_spawn_count'))} · Bosses {display(field(settings, 'bosses_enabled'))} · Respawn {display(field(settings, 'respawn_enabled'))} · Damage {display(field(settings, 'ability_damage_multiplier_percent'))}%</strong></div>}
    <div className="button-row"><button className="primary-button" disabled={props.busy || props.readOnly} onClick={props.save}>Apply world rules</button><button className="secondary-button" disabled={props.busy || props.readOnly} onClick={props.spawn}>Spawn extra wave</button></div>
  </Section><div className="callout">A successful browser connection does not grant administrator permissions. Maincloud validates every reducer call against the sender identity.</div></div>;
}

function Field({ label, children }: { label: string; children: ReactNode }) { return <label className="field"><span>{label}</span>{children}</label>; }

function AbilitiesPage({ rows, callReducer, busy, readOnly }: any) {
  const [filter, setFilter] = useState('');
  const filtered = rows.filter((row: AnyRow) => `${display(field(row, 'code'))} ${display(field(row, 'name'))}`.toLowerCase().includes(filter.toLowerCase()));
  return <div className="page-grid"><Section title="Ability catalog" description="Enable or disable an ability using the existing AdminSetAbilityEnabled reducer." action={<input className="search-input" placeholder="Search abilities" value={filter} onChange={e => setFilter(e.target.value)} />}>
    {!filtered.length ? <div className="empty-state">No ability definitions found.</div> : <div className="record-list">{filtered.map((row: AnyRow) => { const code = display(field(row, 'code')); const enabled = boolValue(field(row, 'enabled')); return <div className="record-row" key={code}><div className="record-primary"><strong>{display(field(row, 'name', code))}</strong><span>{code} · Power {display(field(row, 'power'))} · Req. level {display(field(row, 'required_level'))}</span></div><span className={`pill ${enabled ? 'pill-good' : 'pill-muted'}`}>{enabled ? 'ENABLED' : 'DISABLED'}</span><button className="secondary-button small" disabled={busy || readOnly} onClick={() => callReducer('admin_set_ability_enabled', { abilityCode: code, enabled: !enabled }, `${enabled ? 'Disable' : 'Enable'} ability '${code}' globally?`)}>{enabled ? 'Disable' : 'Enable'}</button></div>; })}</div>}
  </Section></div>;
}

function PlotsPage({ plots, layouts, collaborators, selectedPlotId, setSelectedPlotId }: any) {
  const selected = plots.find((row: AnyRow) => same(field(row, 'plot_id'), selectedPlotId)) || plots[0];
  const plotId = selected ? display(field(selected, 'plot_id')) : '';
  const layout = layouts.find((row: AnyRow) => same(field(row, 'plot_id'), plotId));
  const plotCollaborators = collaborators.filter((row: AnyRow) => same(field(row, 'plot_id'), plotId));
  return <div className="page-grid"><Section title="Plot registry" description="Select a plot to inspect ownership, scene and cloud persistence metadata.">
    <Field label="Selected plot"><select value={plotId} onChange={e => setSelectedPlotId(e.target.value)}>{plots.map((row: AnyRow) => <option key={display(field(row, 'plot_id'))} value={display(field(row, 'plot_id'))}>{display(field(row, 'plot_id'))} · {display(field(row, 'scene_id'))}</option>)}</select></Field>
    {!selected ? <div className="empty-state">No world_plot_parcel rows are available.</div> : <div className="detail-grid"><Detail label="PLOT ID" value={plotId} /><Detail label="SCENE ID" value={display(field(selected, 'scene_id'))} /><Detail label="OWNER" value={display(field(selected, 'owner'))} /><Detail label="OWNED" value={display(field(selected, 'owned'))} /><Detail label="LOCKED" value={display(field(selected, 'is_locked'))} /><Detail label="FOR SALE" value={display(field(selected, 'is_for_sale'))} /><Detail label="PRICE" value={display(field(selected, 'price'))} /><Detail label="REVISION" value={display(field(selected, 'revision'))} /></div>}
  </Section><Section title="Plot collaborators" description="Existing collaborator grants on this plot. Gate membership is managed in the Gate & Admission editor."><Table rows={plotCollaborators} columns={ [['collaborator', 'Identity'], ['owner', 'Owner'], ['can_build', 'Can build']] } empty="No collaborator rows are stored for this plot." /></Section><Section title="Cloud scene status" description="The cloud layout row is public metadata. Full scene chunks remain behind the private access/lease view.">
    {layout ? <div className="detail-grid"><Detail label="CLOUD SCENE" value={display(field(layout, 'scene_id'))} /><Detail label="CLOUD REVISION" value={display(field(layout, 'revision'))} /><Detail label="SHA-256" value={display(field(layout, 'sha_256'))} /><Detail label="WORLD CELL" value={`${display(field(layout, 'world_x'))}, ${display(field(layout, 'world_y'))}`} /><Detail label="SIZE" value={`${display(field(layout, 'size_x'))} × ${display(field(layout, 'size_z'))}`} /><Detail label="UPDATED" value={display(field(layout, 'updated_unix_microseconds'))} /></div> : <div className="empty-state">No Maincloud scene layout has been uploaded for this plot yet.</div>}
  </Section></div>;
}

function GatePage(props: any) {
  const plotId = props.plotId;
  const [tab, setTab] = useState('policy');
  const confirm = props.callReducer;
  return <div className="page-grid">
    <Section title="Plot gate control" description="Gate changes are sent to the existing owner/admin reducers. The server enforces the actual permission check.">
      <Field label="Plot"><select value={plotId} onChange={e => props.setSelectedPlotId(e.target.value)}>{props.plots.map((row: AnyRow) => <option key={display(field(row, 'plot_id'))} value={display(field(row, 'plot_id'))}>{display(field(row, 'plot_id'))} · {display(field(row, 'scene_id'))}</option>)}</select></Field>
      <div className="gate-status-row"><div><span className="eyebrow">LEGACY GATE MONITOR</span><strong>{props.enabled ? 'MONITOR ENABLED' : 'MONITOR DISABLED'}</strong><small>Current row: {display(field(props.monitor, 'revision', 'No monitor row'))}</small></div><label className="toggle"><input type="checkbox" checked={props.enabled} onChange={e => props.setEnabled(e.target.checked)} /><span /></label></div>
      <button className="primary-button" disabled={props.busy || props.readOnly || !plotId} onClick={props.saveMonitor}>Save Gate Monitor state</button>
    </Section>
    <Section title="Gate editors" description="Policy, admission rules, memberships, invitations and blocks for the selected plot.">
      <div className="tab-row">{[['policy', 'Policy'], ['rules', `Rules (${props.rules.length})`], ['members', `Members (${props.members.length})`], ['invitations', `Invitations (${props.invitations.length})`], ['blocks', `Blocks (${props.blocks.length})`], ['admissions', `Admissions (${props.admissions.length})`], ['presence', `Occupants (${props.occupants.length})`]].map(([id, title]) => <button key={id} className={tab === id ? 'tab active' : 'tab'} onClick={() => setTab(id)}>{title}</button>)}</div>
      {tab === 'policy' && <div className="form-grid">
        <label className="check-field"><input type="checkbox" checked={props.policyEnabled} onChange={e => props.setPolicyEnabled(e.target.checked)} /> Gate access policy enabled</label>
        <Field label="Access mode"><select value={props.accessMode} onChange={e => props.setAccessMode(e.target.value)}><option value="open">Open</option><option value="invite-only">Invite only</option><option value="members">Members</option><option value="owner-only">Owner only</option></select></Field>
        <Field label="Minimum player level"><input type="number" min="0" max="1000" value={props.minLevel} onChange={e => props.setMinLevel(e.target.value)} /></Field>
        <label className="check-field"><input type="checkbox" checked={props.allowBuild} onChange={e => props.setAllowBuild(e.target.checked)} /> Visitors may build</label>
        <label className="check-field"><input type="checkbox" checked={props.allowStations} onChange={e => props.setAllowStations(e.target.checked)} /> Visitors may use stations</label>
        <label className="check-field"><input type="checkbox" checked={props.allowStorage} onChange={e => props.setAllowStorage(e.target.checked)} /> Visitors may open storage</label>
        <div className="form-actions"><button className="primary-button" disabled={props.busy || props.readOnly} onClick={props.savePolicy}>Save access policy</button></div>
        <div className="current-values"><span>CURRENT SERVER POLICY</span><strong>{display(field(props.policy, 'access_mode', 'No policy row'))} · Min level {display(field(props.policy, 'minimum_player_level', '—'))} · Updated {display(field(props.policy, 'updated_unix_microseconds', '—'))}</strong></div>
      </div>}
      {tab === 'rules' && <div className="editor-stack"><div className="form-grid compact-form">
        <Field label="Rule ID"><input value={props.ruleId} onChange={e => props.setRuleId(e.target.value)} /></Field>
        <Field label="Subject type"><select value={props.ruleSubject} onChange={e => props.setRuleSubject(e.target.value)}><option value="item">Inventory item</option><option value="rarity">Item rarity</option><option value="level">Player level</option><option value="class">Player class</option><option value="identity">Player identity</option></select></Field>
        <Field label="Match value"><input value={props.ruleValue} onChange={e => props.setRuleValue(e.target.value)} /></Field>
        <Field label="Effect"><select value={props.ruleEffect} onChange={e => props.setRuleEffect(e.target.value)}><option value="deny">Deny</option><option value="allow">Allow</option></select></Field>
        <Field label="Message"><input value={props.ruleMessage} onChange={e => props.setRuleMessage(e.target.value)} /></Field>
      </div><button className="primary-button" disabled={props.busy || props.readOnly || !plotId} onClick={() => confirm('owner_upsert_world_plot_gate_rule', { plotId, ruleId: props.ruleId, subjectType: props.ruleSubject, matchValue: props.ruleValue, effect: props.ruleEffect, message: props.ruleMessage, enabled: true }, `Save gate rule '${props.ruleId}' for ${plotId}?`)}>Save gate rule</button>
      <Table rows={props.rules} columns={ [['rule_id', 'Rule'], ['subject_type', 'Subject'], ['match_value', 'Match'], ['effect', 'Effect'], ['enabled', 'Enabled'], ['revision', 'Revision']] } />
      {props.rules.map((row: AnyRow) => <button key={rowId(row, 'rule_id')} className="text-danger" disabled={props.busy || props.readOnly} onClick={() => confirm('owner_delete_world_plot_gate_rule', { plotId, ruleId: display(field(row, 'rule_id')) }, `Delete gate rule '${display(field(row, 'rule_id'))}'?`)}>Delete {display(field(row, 'rule_id'))}</button>)}
      </div>}
      {tab === 'members' && <div className="editor-stack"><div className="form-grid compact-form"><Field label="Player identity"><input value={props.memberIdentity} onChange={e => props.setMemberIdentity(e.target.value)} placeholder="0x…" /></Field><Field label="Role"><select value={props.memberRole} onChange={e => props.setMemberRole(e.target.value)}><option value="visitor">Visitor</option><option value="builder">Builder</option><option value="manager">Manager</option></select></Field></div><button className="primary-button" disabled={props.busy || props.readOnly || !props.memberIdentity.trim()} onClick={() => confirm('owner_set_world_plot_gate_member', { plotId, memberIdentity: props.memberIdentity.trim(), role: props.memberRole }, `Grant ${props.memberRole} membership to this identity on ${plotId}?`)}>Grant membership</button><Table rows={props.members} columns={ [['member_identity', 'Identity'], ['role', 'Role'], ['granted_by', 'Granted by'], ['updated_unix_microseconds', 'Updated']] } />{props.members.map((row: AnyRow) => <button key={rowId(row, 'member_id')} className="text-danger" disabled={props.busy || props.readOnly} onClick={() => confirm('owner_remove_world_plot_gate_member', { plotId, memberIdentity: display(field(row, 'member_identity')) }, `Remove membership for ${display(field(row, 'member_identity'))}?`)}>Remove {short(field(row, 'member_identity'), 22)}</button>)}</div>}
      {tab === 'invitations' && <div className="editor-stack"><div className="form-grid compact-form"><Field label="Target identity"><input value={props.inviteIdentity} onChange={e => props.setInviteIdentity(e.target.value)} placeholder="0x…" /></Field><Field label="Role"><select value={props.inviteRole} onChange={e => props.setInviteRole(e.target.value)}><option value="visitor">Visitor</option><option value="builder">Builder</option><option value="manager">Manager</option></select></Field><Field label="Duration (minutes)"><input type="number" min="1" max="10080" value={props.inviteMinutes} onChange={e => props.setInviteMinutes(e.target.value)} /></Field></div><button className="primary-button" disabled={props.busy || props.readOnly || !props.inviteIdentity.trim()} onClick={() => confirm('owner_create_world_plot_gate_invitation', { plotId, invitationId: `web-${Date.now()}`, targetIdentity: props.inviteIdentity.trim(), durationMinutes: Math.max(1, Math.min(10080, Math.trunc(numberValue(props.inviteMinutes, 60)))), role: props.inviteRole }, `Create a ${props.inviteRole} invitation for this identity on ${plotId}?`)}>Create invitation</button><Table rows={props.invitations} columns={ [['invitation_id', 'Invitation'], ['target_identity', 'Target'], ['role', 'Role'], ['expires_unix_microseconds', 'Expires'], ['revoked', 'Revoked']] } />{props.invitations.filter((row: AnyRow) => !boolValue(field(row, 'revoked'))).map((row: AnyRow) => <button key={rowId(row, 'invitation_id')} className="text-danger" disabled={props.busy || props.readOnly} onClick={() => confirm('owner_revoke_world_plot_gate_invitation', { plotId, invitationId: display(field(row, 'invitation_id')) }, `Revoke invitation '${display(field(row, 'invitation_id'))}'?`)}>Revoke {short(field(row, 'invitation_id'))}</button>)}</div>}
      {tab === 'blocks' && <div className="editor-stack"><div className="form-grid compact-form"><Field label="Player identity"><input value={props.blockIdentity} onChange={e => props.setBlockIdentity(e.target.value)} placeholder="0x…" /></Field><Field label="Reason"><input value={props.blockReason} onChange={e => props.setBlockReason(e.target.value)} /></Field></div><button className="danger-button" disabled={props.busy || props.readOnly || !props.blockIdentity.trim()} onClick={() => confirm('owner_block_world_plot_gate_player', { plotId, playerIdentity: props.blockIdentity.trim(), reason: props.blockReason }, `Block this player from ${plotId}? Their active scene access should be revoked by the server hook.`)}>Block player</button><Table rows={props.blocks} columns={ [['player_identity', 'Identity'], ['reason', 'Reason'], ['blocked_by', 'Blocked by'], ['created_unix_microseconds', 'Created']] } />{props.blocks.map((row: AnyRow) => <button key={rowId(row, 'block_id')} className="text-good" disabled={props.busy || props.readOnly} onClick={() => confirm('owner_unblock_world_plot_gate_player', { plotId, playerIdentity: display(field(row, 'player_identity')) }, `Unblock ${display(field(row, 'player_identity'))} on ${plotId}?`)}>Unblock {short(field(row, 'player_identity'), 22)}</button>)}</div>}
      {tab === 'admissions' && <div className="editor-stack"><div className="callout">Server-recorded admission decisions for this plot. The gate reducer remains responsible for deciding access.</div><Table rows={[...props.admissions].sort((a: AnyRow, b: AnyRow) => numberValue(field(b, 'expires_unix_microseconds')) - numberValue(field(a, 'expires_unix_microseconds')))} columns={ [['request_id', 'Request'], ['approved', 'Approved'], ['message', 'Message'], ['expires_unix_microseconds', 'Expires']] } /></div>}
      {tab === 'presence' && <div className="editor-stack"><div className="metrics-grid compact-metrics"><Metric label="CURRENT OCCUPANT ROWS" value={props.occupants.length} /><Metric label="GATE AUDIT ROWS" value={props.audits.length} /></div><Table rows={props.occupants} columns={ [['display_name', 'Player'], ['player_identity', 'Identity'], ['scene_id', 'Scene'], ['x', 'X'], ['y', 'Y'], ['z', 'Z'], ['last_seen_unix_microseconds', 'Last seen']] } /></div>}
    </Section>
  </div>;
}

function TownPage({ towns, auctions, bids }: any) {
  return <div className="page-grid"><div className="metrics-grid"><Metric label="TOWNS" value={towns.length} /><Metric label="AUCTIONS" value={auctions.length} /><Metric label="BIDS" value={bids.length} /></div><Section title="Plot towns" description="Live plot-town progression from Maincloud."><Table rows={towns} columns={ [['plot_id', 'Plot'], ['level', 'Level'], ['experience', 'XP'], ['health', 'Health'], ['is_destroyed', 'Destroyed'], ['counted_build_objects', 'Build objects']] } /></Section><Section title="Town auction listings" description="The current website editor exposes read-only auction inspection; the existing in-game auction reducers remain available."><Table rows={auctions} columns={ [['listing_id', 'Listing'], ['plot_id', 'Plot'], ['opening_bid', 'Opening'], ['highest_bid', 'Highest'], ['highest_bidder_name', 'Bidder'], ['is_closed', 'Closed'], ['was_settled', 'Settled']] } /></Section></div>;
}

function WorldStreamPage({ players, chunks, entities }: any) {
  return <div className="page-grid"><div className="metrics-grid"><Metric label="LIVE WORLD PLAYERS" value={players.length} /><Metric label="WORLD CHUNKS" value={chunks.length} /><Metric label="WORLD ENTITIES" value={entities.length} /></div><Section title="World players" description="Current public multiplayer positions."><Table rows={players} columns={ [['display_name', 'Name'], ['identity', 'Identity'], ['scene', 'Scene'], ['chunk_x', 'Chunk X'], ['chunk_y', 'Chunk Y'], ['x', 'X'], ['y', 'Y'], ['z', 'Z'], ['yaw', 'Yaw']] } /></Section><Section title="World chunks"><Table rows={chunks} columns={ [['scene', 'Scene'], ['x', 'X'], ['y', 'Y'], ['width', 'Width'], ['depth', 'Depth'], ['enabled', 'Enabled'], ['revision', 'Revision']] } /></Section><Section title="World entities"><Table rows={entities} columns={ [['entity_id', 'Entity'], ['scene', 'Scene'], ['kind', 'Kind'], ['archetype', 'Archetype'], ['chunk_x', 'Chunk X'], ['chunk_y', 'Chunk Y'], ['revision', 'Revision']] } /></Section></div>;
}

function DungeonsPage({ plots, dungeons, callReducer, busy, readOnly }: any) {
  const [plotId, setPlotId] = useState('plot-001');
  const [enabled, setEnabled] = useState(true);
  const [type, setType] = useState('standard');
  const [difficulty, setDifficulty] = useState('normal');
  const [party, setParty] = useState('4');
  useEffect(() => {
    if (plots.length && !plots.some((row: AnyRow) => rowId(row, 'plot_id') === plotId))
      setPlotId(rowId(plots[0], 'plot_id'));
  }, [plots, plotId]);
  return <div className="page-grid"><Section title="Plot dungeon configuration" description="Configure a plot dungeon using the existing ConfigureWorldPlotDungeon reducer.">
    <div className="form-grid"><Field label="Plot"><select value={plotId} onChange={e => setPlotId(e.target.value)}>{plots.map((row: AnyRow) => <option key={rowId(row, 'plot_id')} value={rowId(row, 'plot_id')}>{rowId(row, 'plot_id')}</option>)}</select></Field><Field label="Dungeon type"><select value={type} onChange={e => setType(e.target.value)}><option value="standard">Standard</option><option value="trial">Trial</option><option value="raid">Raid</option><option value="arena">Arena</option></select></Field><Field label="Difficulty"><select value={difficulty} onChange={e => setDifficulty(e.target.value)}><option value="normal">Normal</option><option value="hard">Hard</option><option value="nightmare">Nightmare</option></select></Field><Field label="Max party size"><input type="number" min="1" max="64" value={party} onChange={e => setParty(e.target.value)} /></Field><label className="check-field"><input type="checkbox" checked={enabled} onChange={e => setEnabled(e.target.checked)} /> Dungeon enabled</label></div>
    <button className="primary-button" disabled={busy || readOnly || !plots.length} onClick={() => callReducer('configure_world_plot_dungeon', { plotId, enabled, dungeonType: type, difficulty, maxPartySize: Math.max(1, Math.min(64, Math.trunc(numberValue(party, 4)))) }, `Save dungeon configuration for ${plotId}?`)}>Save dungeon settings</button>
  </Section><Section title="Current dungeon configurations"><Table rows={dungeons} columns={ [['plot_id', 'Plot'], ['enabled', 'Enabled'], ['dungeon_type', 'Type'], ['difficulty', 'Difficulty'], ['max_party_size', 'Party size'], ['updated_at', 'Updated']] } /></Section></div>;
}

function CloudScenesPage({ layouts, chunks, plots }: any) {
  return <div className="page-grid"><div className="metrics-grid"><Metric label="CLOUD LAYOUTS" value={layouts.length} /><Metric label="PLOTS" value={plots.length} /><Metric label="MY PRIVATE CHUNK ROWS" value={chunks.length} helper="Visible only when this client has valid access" /></div><Section title="Maincloud plot scene layouts" description="Public metadata only. Scene chunks are stored privately and delivered through the sender-scoped view when the current identity has valid access."><Table rows={layouts} columns={ [['plot_id', 'Plot'], ['scene_id', 'Scene'], ['revision', 'Revision'], ['sha_256', 'SHA-256'], ['world_x', 'World X'], ['world_y', 'World Y'], ['size_x', 'Size X'], ['size_z', 'Size Z'], ['updated_unix_microseconds', 'Updated']] } /></Section><Section title="Current identity's private scene chunk view" description="This connection does not query the underlying private chunk table directly."><Table rows={chunks} columns={ [['plot_id', 'Plot'], ['scene_id', 'Scene'], ['revision', 'Revision'], ['chunk_index', 'Chunk'], ['chunk_count', 'Chunk count'], ['sha_256', 'SHA-256']] } empty="No private scene chunks are visible to this identity. This is expected until the identity receives a valid scene access lease." /></Section><div className="callout">Scene upload remains the existing chunked begin → put chunk → commit workflow. This website does not bypass the cloud-scene upload validation.</div></div>;
}

function ActivityPage({ gateAudits, plotAudits, worldCommands }: any) {
  const recent = (rows: AnyRow[], id: string) => [...rows].sort((a, b) => numberValue(field(b, id)) - numberValue(field(a, id))).slice(0, 100);
  return <div className="page-grid"><Section title="Gate audit" description="Server-recorded gate and admission events."><Table rows={recent(gateAudits, 'created_unix_microseconds')} columns={ [['plot_id', 'Plot'], ['actor_identity', 'Actor'], ['action', 'Action'], ['allowed', 'Allowed'], ['message', 'Message'], ['created_unix_microseconds', 'When']] } /></Section><Section title="Plot audit"><Table rows={recent(plotAudits, 'id')} columns={ [['plot_id', 'Plot'], ['actor', 'Actor'], ['action', 'Action'], ['detail', 'Detail'], ['revision', 'Revision']] } /></Section><Section title="World command log"><Table rows={recent(worldCommands, 'id')} columns={ [['kind', 'Kind'], ['message', 'Message'], ['id', 'ID']] } /></Section></div>;
}

function ModulesPage(props: any) {
  return <div className="page-grid two-col modules-layout">
    <Section title="Server-backed modules" description="The manifest controls titles, descriptions, order and enabled state. View rendering remains restricted to the local safe allow-list.">
      <div className="module-manager-list">{props.modules.map((module: ModuleDef) => <div className={`module-manager-row ${props.draftId === module.id ? 'selected' : ''}`} key={module.id}>
        <button className="module-select" onClick={() => props.loadDraft(module)}><strong>{module.title}</strong><span>{module.id} · {module.viewId || 'no view id'}</span></button>
        <span className={`pill ${module.enabled ? 'pill-good' : 'pill-muted'}`}>{module.enabled ? 'ON' : 'OFF'}</span>
        <button className="text-button" onClick={() => props.onToggle(module, !module.enabled)} disabled={props.busy || module.id === 'overview' || module.id === 'modules'}>{module.enabled ? 'Disable' : 'Enable'}</button>
      </div>)}</div>
    </Section>
    <Section title="Module configuration" description="Changes are stored in rift_world_admin_studio_module through the existing upsert reducer.">
      <div className="form-grid"><Field label="Module ID"><input value={props.draftId} onChange={e => props.setDraftId(e.target.value)} /></Field><Field label="Title"><input value={props.title} onChange={e => props.setTitle(e.target.value)} /></Field><Field label="Description"><input value={props.description} onChange={e => props.setDescription(e.target.value)} /></Field><Field label="Local view ID"><select value={props.view} onChange={e => props.setView(e.target.value)}>{BUILT_INS.map(module => <option key={module.id} value={module.viewId}>{module.viewId}</option>)}</select></Field><Field label="Sort order"><input type="number" min="0" value={props.order} onChange={e => props.setOrder(e.target.value)} /></Field><label className="check-field"><input type="checkbox" checked={props.enabled} onChange={e => props.setEnabled(e.target.checked)} /> Module enabled</label></div>
      <Field label="ConfigJson · safe UI options"><textarea className="code-area" rows={10} value={props.config} onChange={e => props.setConfig(e.target.value)} spellCheck={false} /></Field>
      <div className="helper-note">Dynamic UI settings: <code>readOnly</code>, <code>requireConfirmation</code>, <code>refreshIntervalMs</code>, <code>defaultPlotId</code>, <code>permissionProfile</code>, and safe <code>widgets</code> for the Overview page. Widgets can only show approved data sources as metric cards or tables. This JSON cannot inject or execute JavaScript.</div><button className="secondary-button" type="button" onClick={() => props.setConfig(JSON.stringify({ readOnly: false, requireConfirmation: true, refreshIntervalMs: 1000, defaultPlotId: "plot-001", permissionProfile: "standard", widgets: [{ type: "metric", title: "Gate Rules", source: "gateRules" }, { type: "table", title: "Recent Gate Rules", source: "gateRules", columns: ["plot_id", "rule_id", "subject_type", "match_value", "effect", "enabled"] }] }, null, 2))}>Load dynamic Overview widget example</button>
      <button className="primary-button" disabled={props.busy || !props.draftId.trim()} onClick={props.onSave}>Save module manifest</button>
    </Section>
  </div>;
}

function UnknownModule({ module }: { module: ModuleDef }) {
  return <div className="page-grid"><Section title="Renderer not installed locally" description="The server manifest can describe modules, but this website only runs views that are included in its local allow-list."><div className="detail-grid"><Detail label="MODULE ID" value={module.id} /><Detail label="VIEW ID" value={module.viewId || '—'} /><Detail label="STATUS" value="No local renderer registered" /></div><div className="callout">No remote code was downloaded or executed. Add a reviewed local editor component to support this module.</div></Section></div>;
}

export default App;
