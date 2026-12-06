import { DbConnection, tables } from "../../WorldStreamClientBindings/index";

declare global {
  interface Window {
    WorldStreamBridge?: any;
  }
}

const SERVER_URI = "wss://maincloud.spacetimedb.com";
const DATABASE = "my-spacetime-app-xch90";
const TOKEN_KEY = "worldstream.client.token";

type Kind = "chunks" | "players" | "entities";

const state: Record<Kind, Map<string, any>> = {
  chunks: new Map(),
  players: new Map(),
  entities: new Map()
};

const listeners = new Map<string, Set<Function>>();

let connection: any = null;
let connectionStatus = "offline";
let identityHex: string | null = null;
let lastError: string | null = null;
let subscription: any = null;

function normalize(value: string): string {
  return value.replace(/[^a-z0-9]/gi, "").toLowerCase();
}

function findNamedMember(
  root: any,
  requestedName: string,
  visited = new Set<any>(),
  depth = 0
): any {
  if (
    root === null ||
    root === undefined ||
    (typeof root !== "object" && typeof root !== "function") ||
    depth > 7 ||
    visited.has(root)
  ) {
    return undefined;
  }

  visited.add(root);

  let keys: string[] = [];
  let current = root;
  let prototypeDepth = 0;

  while (current && prototypeDepth < 3) {
    try {
      keys.push(...Object.getOwnPropertyNames(current));
      current = Object.getPrototypeOf(current);
    } catch {
      break;
    }
    prototypeDepth++;
  }

  keys = Array.from(new Set(keys));
  const wanted = normalize(requestedName);

  for (const key of keys) {
    if (normalize(key) === wanted) {
      try {
        const value = root[key];
        if (value !== undefined) return value;
      } catch {
        // Ignore inaccessible generated properties.
      }
    }
  }

  for (const key of keys) {
    if (key === "constructor" || key === "__proto__") continue;

    try {
      const child = root[key];

      if (child && (typeof child === "object" || typeof child === "function")) {
        const result = findNamedMember(child, requestedName, visited, depth + 1);
        if (result !== undefined) return result;
      }
    } catch {
      // Ignore inaccessible SDK properties.
    }
  }

  return undefined;
}

function notify(eventName: string, detail: any): void {
  const callbacks = listeners.get(eventName);

  if (callbacks) {
    callbacks.forEach(callback => {
      try {
        callback(detail);
      } catch (error) {
        console.error("[WorldStream] Listener error:", error);
      }
    });
  }

  if (typeof window !== "undefined") {
    window.dispatchEvent(
      new CustomEvent("worldstream:" + eventName, { detail })
    );
  }
}

function setStatus(status: string, error?: unknown): void {
  connectionStatus = status;
  lastError = error ? String(error) : null;

  const detail = {
    status: connectionStatus,
    identity: identityHex,
    error: lastError
  };

  console.log("[WorldStream]", detail);
  notify("status", detail);
}

function serializeValue(value: any): any {
  if (typeof value === "bigint") return value.toString();
  if (value === null || value === undefined) return value;

  if (typeof value === "function") return undefined;

  if (value && typeof value.toHexString === "function") {
    return value.toHexString();
  }

  if (value instanceof Date) return value.toISOString();

  if (Array.isArray(value)) {
    return value.map(serializeValue);
  }

  if (typeof value === "object") {
    const result: Record<string, any> = {};

    Object.keys(value).forEach(key => {
      const item = serializeValue(value[key]);
      if (item !== undefined) result[key] = item;
    });

    return result;
  }

  return value;
}

function rowKey(kind: Kind, row: any): string {
  if (kind === "chunks") return String(row.scene);

  if (kind === "entities") {
    return String(row.entityId ?? row.entity_id);
  }

  const id = row.identity;

  if (id && typeof id.toHexString === "function") {
    return id.toHexString();
  }

  return String(id);
}

function updateCache(kind: Kind, action: string, row: any): void {
  const key = rowKey(kind, row);
  const cleanRow = serializeValue(row);

  if (action === "delete") {
    state[kind].delete(key);
  } else {
    state[kind].set(key, cleanRow);
  }

  notify(kind, {
    action,
    key,
    row: cleanRow,
    rows: getRows(kind)
  });
}

function getRows(kind: Kind): any[] {
  return Array.from(state[kind].values());
}

function snapshotTable(kind: Kind, table: any): void {
  if (!table || typeof table.iter !== "function") return;

  try {
    state[kind].clear();

    for (const row of table.iter()) {
      state[kind].set(rowKey(kind, row), serializeValue(row));
    }
  } catch (error) {
    console.warn("[WorldStream] Snapshot unavailable:", kind, error);
  }
}

function registerTableEvents(kind: Kind, table: any): void {
  if (!table) {
    console.warn("[WorldStream] Table cache not found:", kind);
    return;
  }

  if (typeof table.onInsert === "function") {
    table.onInsert((_ctx: any, row: any) => {
      updateCache(kind, "insert", row);
    });
  }

  if (typeof table.onUpdate === "function") {
    table.onUpdate((_ctx: any, _oldRow: any, newRow: any) => {
      updateCache(kind, "update", newRow);
    });
  }

  if (typeof table.onDelete === "function") {
    table.onDelete((_ctx: any, row: any) => {
      updateCache(kind, "delete", row);
    });
  }
}

function registerSubscriptions(conn: any): void {
  const tableNamespace =
    findNamedMember(tables, "worldStream") ??
    findNamedMember(tables, "WorldStream") ??
    tables;

  const chunkRef = findNamedMember(tableNamespace, "worldChunks");
  const playerRef = findNamedMember(tableNamespace, "worldPlayers");
  const entityRef = findNamedMember(tableNamespace, "worldEntities");

  const databaseNamespace =
    findNamedMember(conn.db, "worldStream") ??
    findNamedMember(conn.db, "WorldStream") ??
    conn.db;

  const chunkCache = findNamedMember(databaseNamespace, "worldChunks");
  const playerCache = findNamedMember(databaseNamespace, "worldPlayers");
  const entityCache = findNamedMember(databaseNamespace, "worldEntities");

  registerTableEvents("chunks", chunkCache);
  registerTableEvents("players", playerCache);
  registerTableEvents("entities", entityCache);

  const typedRefs = [chunkRef, playerRef, entityRef];
  const hasAllTypedRefs = typedRefs.every(Boolean);

  const queries = [
    "SELECT * FROM world_stream.world_chunks",
    "SELECT * FROM world_stream.world_players",
    "SELECT * FROM world_stream.world_entities"
  ];

  let builder = conn.subscriptionBuilder();

  if (typeof builder.onApplied === "function") {
    builder = builder.onApplied(() => {
      snapshotTable("chunks", chunkCache);
      snapshotTable("players", playerCache);
      snapshotTable("entities", entityCache);

      setStatus("subscribed");

      notify("ready", {
        chunks: getRows("chunks"),
        players: getRows("players"),
        entities: getRows("entities")
      });
    });
  }

  if (typeof builder.onError === "function") {
    builder = builder.onError((error: unknown) => {
      console.error("[WorldStream] Subscription error:", error);
      setStatus("subscription-error", error);
    });
  }

  subscription = builder.subscribe(
    hasAllTypedRefs ? typedRefs : queries
  );

  if (connectionStatus !== "subscribed") {
    setStatus("subscribing");
  }
}

function invokeReducer(name: string, args: any): any {
  if (!connection) {
    throw new Error("WorldStream is not connected.");
  }

  const reducerNamespace =
    findNamedMember(connection.reducers, "worldStream") ??
    findNamedMember(connection.reducers, "WorldStream");

  // Preserve the old bridge method names while preferring the generated submodule API.
  const strippedName = name.replace(/^riftWorldStream/, "");
  const submoduleName = strippedName.length > 0
    ? strippedName.charAt(0).toLowerCase() + strippedName.slice(1)
    : name;

  const submoduleReducer = reducerNamespace
    ? findNamedMember(reducerNamespace, submoduleName) ?? findNamedMember(reducerNamespace, strippedName)
    : undefined;
  const legacyReducer = findNamedMember(connection.reducers, name);
  const reducer = submoduleReducer ?? legacyReducer;
  const reducerOwner = submoduleReducer ? reducerNamespace : connection.reducers;

  if (typeof reducer !== "function") {
    throw new Error("Generated WorldStream submodule / legacy reducer not found: " + name);
  }

  return reducer.call(reducerOwner, args);
}

function connect(): any {
  if (connection && (
    connectionStatus === "connecting" ||
    connectionStatus === "connected" ||
    connectionStatus === "subscribing" ||
    connectionStatus === "subscribed"
  )) {
    return connection;
  }

  setStatus("connecting");

  try {
    let builder: any = (DbConnection as any).builder()
      .withUri(SERVER_URI)
      .withDatabaseName(DATABASE);

    try {
      const token = window.sessionStorage.getItem(TOKEN_KEY);

      if (token && typeof builder.withToken === "function") {
        builder = builder.withToken(token);
      }
    } catch {
      // Session storage may be unavailable in restricted browser contexts.
    }

    builder = builder.onConnect((conn: any, identity: any, token: string) => {
      connection = conn;
      identityHex = identity?.toHexString?.() ?? String(identity);

      if (token) {
        try {
          window.sessionStorage.setItem(TOKEN_KEY, token);
        } catch {
          // The connection remains usable without storing the token.
        }
      }

      setStatus("connected");
      registerSubscriptions(conn);
    });

    if (typeof builder.onDisconnect === "function") {
      builder = builder.onDisconnect(() => {
        setStatus("disconnected");
      });
    }

    if (typeof builder.onAutomaticReconnect === "function") {
      builder = builder.onAutomaticReconnect(() => {
        setStatus("reconnecting");
      });
    }

    if (typeof builder.onConnectError === "function") {
      builder = builder.onConnectError((error: unknown) => {
        setStatus("connection-error", error);
      });
    }

    connection = builder.build();
    return connection;
  } catch (error) {
    connection = null;
    setStatus("connection-error", error);
    throw error;
  }
}

const api = {
  connect,

  getStatus: () => ({
    status: connectionStatus,
    identity: identityHex,
    error: lastError,
    database: DATABASE,
    server: SERVER_URI
  }),

  getChunks: () => getRows("chunks"),
  getPlayers: () => getRows("players"),
  getEntities: () => getRows("entities"),

  on(eventName: string, callback: Function) {
    if (!listeners.has(eventName)) listeners.set(eventName, new Set());
    listeners.get(eventName)!.add(callback);

    return () => listeners.get(eventName)?.delete(callback);
  },

  joinWorld(args: any) {
    return invokeReducer("riftWorldStreamJoinWorld", {
      displayName: String(args.displayName),
      scene: String(args.scene),
      chunkX: Number(args.chunkX),
      chunkY: Number(args.chunkY),
      x: Number(args.x),
      y: Number(args.y),
      z: Number(args.z),
      yaw: Number(args.yaw)
    });
  },

  updateMyPosition(args: any) {
    return invokeReducer("riftWorldStreamUpdateMyPosition", {
      scene: String(args.scene),
      chunkX: Number(args.chunkX),
      chunkY: Number(args.chunkY),
      x: Number(args.x),
      y: Number(args.y),
      z: Number(args.z),
      yaw: Number(args.yaw),
      sequence: BigInt(args.sequence ?? 1)
    });
  },

  leaveWorld() {
    return invokeReducer("riftWorldStreamLeaveWorld", {});
  },

  setChunk(args: any) {
    return invokeReducer("riftWorldStreamSetChunk", {
      scene: String(args.scene),
      x: Number(args.x),
      y: Number(args.y),
      width: Number(args.width),
      depth: Number(args.depth),
      assetPath: String(args.assetPath),
      enabled: Boolean(args.enabled)
    });
  },

  removeChunk(scene: string) {
    return invokeReducer("riftWorldStreamRemoveChunk", {
      scene: String(scene)
    });
  },

  upsertMyEntity(args: any) {
    return invokeReducer("riftWorldStreamUpsertMyEntity", {
      entityId: String(args.entityId),
      scene: String(args.scene),
      chunkX: Number(args.chunkX),
      chunkY: Number(args.chunkY),
      kind: String(args.kind),
      archetype: String(args.archetype),
      x: Number(args.x),
      y: Number(args.y),
      z: Number(args.z),
      yaw: Number(args.yaw),
      stateJson: String(args.stateJson ?? "{}")
    });
  },

  deleteMyEntity(entityId: string) {
    return invokeReducer("riftWorldStreamDeleteMyEntity", {
      entityId: String(entityId)
    });
  },

  upsertWorldEntity(args: any) {
    return invokeReducer("riftWorldStreamUpsertWorldEntity", {
      entityId: String(args.entityId),
      scene: String(args.scene),
      chunkX: Number(args.chunkX),
      chunkY: Number(args.chunkY),
      kind: String(args.kind),
      archetype: String(args.archetype),
      x: Number(args.x),
      y: Number(args.y),
      z: Number(args.z),
      yaw: Number(args.yaw),
      stateJson: String(args.stateJson ?? "{}")
    });
  },

  deleteWorldEntity(entityId: string) {
    return invokeReducer("riftWorldStreamDeleteWorldEntity", {
      entityId: String(entityId)
    });
  }
};

if (typeof window !== "undefined") {
  window.WorldStreamBridge = api;

  try {
    connect();
  } catch (error) {
    console.error("[WorldStream] Initial connection failed:", error);
  }
}