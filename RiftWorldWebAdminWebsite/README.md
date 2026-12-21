# RiftWorld Web Admin Studio

An additive local web-based Admin Studio for the existing RiftWorld Maincloud database `my-spacetime-app-xch90`.

This website extends the same server-backed Admin Studio module manifest used by the in-game editor. It does not replace `RiftWorldAdminStudioRuntime`, `RiftWorldDynamicAdmin`, `RiftWorldCommandBus`, `NetClient`, `RiftWorldAdminSession`, or any other Game3D integration.

## What it includes

- Live Maincloud connection and subscribed data snapshots.
- Overview of players, owned plots, gates, scene manifests, town, and worldstream.
- Player/character inspection.
- World rules and ability editors using the existing reducers.
- Plot ownership and cloud-scene metadata inspection.
- Plot Gate Monitor control, access policy, admission rules/results, members, invitations, blocks, occupant list, and audit data.
- Plot collaborator inspection alongside the newer Gate membership model.
- Town/economy and auction inspection.
- WorldStream player/chunk/entity inspection.
- Plot dungeon configuration through the existing reducer.
- Cloud scene layout and the current identity's sender-scoped private chunk view.
- Activity and audit inspection.
- Dynamic module manager backed by `rift_world_admin_studio_module`.

The website uses a local renderer allow-list. The Maincloud module manifest may change module titles, descriptions, enabled state, sort order, view ID, and supported JSON settings; it cannot download or execute remote JavaScript. Unknown module views are displayed as not installed locally.

The Overview editor also supports declarative dashboard widgets in its `ConfigJson`: up to 12 metric cards or tables can be configured from an approved data-source allow-list. The Module Manager includes a **Load dynamic Overview widget example** button. This creates a metric for gate-rule count and a table showing gate rules. Widget configuration is data only; no HTML, JavaScript, SQL or arbitrary reducer name is evaluated.

Example `ConfigJson` for the `overview` module:

```json
{
  "readOnly": false,
  "requireConfirmation": true,
  "refreshIntervalMs": 1000,
  "defaultPlotId": "plot-001",
  "permissionProfile": "standard",
  "widgets": [
    { "type": "metric", "title": "Gate Rules", "source": "gateRules" },
    {
      "type": "table",
      "title": "Recent Gate Rules",
      "source": "gateRules",
      "columns": ["plot_id", "rule_id", "subject_type", "match_value", "effect", "enabled"]
    }
  ]
}
```

Available widget data sources include `players`, `plots`, `gateRules`, `gateMembers`, `gateInvitations`, `gateBlocks`, `gateOccupants`, `gateAudits`, `gateAdmissions`, `plotAudits`, `cloudScenes`, `towns`, `auctions`, `bids`, `worldPlayers`, `worldChunks`, `worldEntities`, and `dungeons`.

## Requirements

- Windows PowerShell 5.1 or newer.
- Node.js 22.12 or newer (or Node.js 24+) and npm.
- SpacetimeDB CLI 2.17.x (same module schema/codegen used for the deployed WASM).
- The already-built backend WASM at:
  `E:\Ny mappe (65)\my-spacetime-app\spacetimedb\bin\Release\net10.0\wasi-wasm\publish\StdbModule.wasm`
- Game3D has connected to Maincloud at least once using the profile whose token the website should use.

## Build

Extract this folder under the existing repository root so its path is:

`E:\mmorpggo\testbeta1\RiftWorldWebAdminWebsite`

Open PowerShell:

```powershell
Set-Location "E:\mmorpggo\testbeta1"
.\RiftWorldWebAdminWebsite\Build-WebAdminStudio.ps1
```

The build script:

1. Checks the WASM magic header and displays its SHA-256.
2. Generates TypeScript bindings from the exact local WASM using `spacetime generate`.
3. Backs up any previous web package bindings inside this new website folder.
4. Installs npm dependencies and builds the React website.

It does **not** modify Game3D source, backend source, the existing C# generated bindings, or the Maincloud database. It does not publish anything.

## Start

```powershell
Set-Location "E:\mmorpggo\testbeta1"
.\RiftWorldWebAdminWebsite\Start-WebAdminStudio.ps1
```

After the local server has successfully bound to the port, the browser opens at:

`http://127.0.0.1:4174`

Keep the PowerShell window open while using it. Press Ctrl+C in that window to stop the website.

## How the website reuses the Game3D identity

The local Node helper reads the existing Game3D client token file, without printing the token:

- Default profile: `%LOCALAPPDATA%\RiftWorld\spacetime-client-token.txt`
- Optional override: `RIFTWORLD_TOKEN_PATH` or `RIFTWORLD_ADMIN_TOKEN_PATH`
- Non-default profile: `%APPDATA%\RiftWorld\game-client-<profile>.token`

The default Game3D profile saves the identity token it receives from Maincloud. The web app uses that token to connect to the same Maincloud database as the same identity. It opens its own browser WebSocket connection; it does not create another SpacetimeDB identity or a new database. Refreshed tokens are persisted through the loopback-only helper.

If the browser says no token is available, start Game3D with the intended profile, connect to Maincloud, then refresh the website and connect again.

## Security boundaries

- Node binds explicitly to `127.0.0.1:4174`. It does not listen on `0.0.0.0` or your LAN interface.
- `/api/session` checks the local Host and Origin and only serves the existing token to the local website origin.
- The token is never printed to the console or stored in browser localStorage.
- The browser and helper are pinned to `wss://maincloud.spacetimedb.com` and `my-spacetime-app-xch90`. The helper refuses to return a token when the Game3D process environment points at another database/server.
- Do not port-forward this port, expose it with a tunnel, or deploy this package publicly. Public hosting requires a proper sign-in flow that authenticates the same RiftWorld identity; the local file-token bridge is intentionally for this PC only.
- This website does not use the SpacetimeDB CLI management token or publish credentials.
- Server reducers remain the actual authorization authority. UI checks and confirmation dialogs are not security boundaries.

## Scope and limitations

- The current web client reads public tables and the server-defined `rift_world_cloud_my_plot_scene_chunks` view. It never subscribes directly to the private cloud-scene chunk table.
- Cloud scene uploads remain the existing validated begin-upload / put-chunk / commit workflow in Game3D. The web app displays scene layout/revision metadata and the current identity's allowed private chunk rows; it does not bypass or reimplement the chunk uploader.
- Some sections are intentionally read-only when the supplied backend does not expose a matching safe reducer.
- A custom module manifest entry does not install a new React component. A corresponding reviewed local renderer must be added to this package before that custom view can execute.
- Reducer calls can be rejected by Maincloud. Always check the status and latest subscribed rows after changing live data.
