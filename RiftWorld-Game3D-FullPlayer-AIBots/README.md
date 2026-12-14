# RiftWorld — full Game3D player AI test clients

This package upgrades the old headless test bots into **separate, real Game3D player processes**. It is designed for the existing SharpEngine Game3D project (not Unity) and SpacetimeDB ClientSDK 2.17.0.

## What changes

Each bot is launched as the existing Game3D player executable with its own `--client RiftBotNN` profile. That means each one has its own saved SpacetimeDB token/Identity, its own `PlayerCharacter`, the normal Game3D login/enter-world lifecycle, the actual third-person `PlayerController`, the existing `WorldStreamMultiplayerBridge`, and the same connection hub / gate checks used by ordinary clients.

The bot runtime is additive. It uses the already-existing `NetClient` and `RiftWorldCommandBus`; it does not create a second DB connection, insert fake `WorldPlayer` rows, or insert fake plot occupant records. The real `PlayerController` transform is what WorldStream publishes. The existing connection hub heartbeat then asks the backend to calculate plot occupancy from the caller's real WorldPlayer row and the plot bounds.

Autonomous behaviour currently includes:

1. Enter the world through the existing `PlayerEnterWorldCommand` / `EnterWorld` path as a Mage, creating or reusing the persistent character for that profile.
2. Start in the same authored Game3D spawn area, with a small profile-specific horizontal offset so the 3D player models do not spawn exactly on top of one another.
3. Find a loaded `ScenePortal` whose `GatePlotId` equals the requested plot and walk toward that portal using the existing `PlayerController` movement and WorldStream sync. When no matching portal exists and test-portal mode is enabled, the package adds a local runtime test portal in the same authored spawn area. It uses SharpEngine's actual `ScenePortal` component and targets the `SceneId` from `WorldPlotParcel`; it does not bypass gate checks.
4. Request both the existing Gate Monitor check (`RequestWorldPlotGateEntry`) and the explicit plot permission check (`RequestWorldPlotGateAdmission`). The bot only grants the scene transition after the legacy reducer has committed and the explicit result row says `Approved=true`.
5. After admission, load the plot's server-configured `SceneId` and patrol waypoints inside the actual `WorldPlotParcel` XYZ bounds. The existing WorldStream bridge publishes the bot's actual player transform; the existing presence heartbeat populates the owner occupant list.
6. Recheck the explicit plot policy while inside. If the owner blocks the bot, the backend still does **not** eject occupants; the bot voluntarily returns to its original entry scene, then retries the real gate and remains outside while the server denies it. After an owner unblocks it, a later retry can admit it again.

This is a real Game3D player client with autonomous walking and gate/plot testing. It does not yet independently perform every possible human action such as combat strategy, crafting, harvesting, auction bidding, or social interaction. The Game3D UI and player systems remain present in each client.

## Install

Extract the ZIP, then open PowerShell 5.1:

```powershell
Set-ExecutionPolicy -Scope Process Bypass -Force

& ".\RiftWorld-Game3D-FullPlayer-AIBots\Install-RiftWorld-Game3D-AIBots.ps1" `
  -RepoRoot "E:\mmorpggo\testbeta1"
```

To have the installer also run the Game3D Release/net11.0 build:

```powershell
& ".\RiftWorld-Game3D-FullPlayer-AIBots\Install-RiftWorld-Game3D-AIBots.ps1" `
  -RepoRoot "E:\mmorpggo\testbeta1" `
  -Build
```

The installer creates a timestamped backup under:

`E:\mmorpggo\testbeta1\_RiftWorldGame3DAIBotBackups\yyyyMMdd-HHmmss`

It only makes additive, marker-protected edits to `Program.cs` and the existing `Scripts\Player\PlayerController.cs`, and adds `RiftWorldAiBotRuntime.cs` plus a new launcher under `tools\RiftWorldGame3DAIBots`. It does not overwrite the previous `tools\RiftWorldAiBotLauncher` headless-test package, generated bindings, the backend, or other integrations. If expected source anchors are missing, it stops instead of guessing.

## Start the owner/admin view with the same test gate

Close any existing default-profile Game3D client first, because the default profile uses the shared admin token. Then start the owner/admin view in PowerShell window 1:

```powershell
& "E:\mmorpggo\testbeta1\tools\RiftWorldGame3DAIBots\Start-RiftWorld-Owner-Game3D-TestGate.ps1" `
  -RepoRoot "E:\mmorpggo\testbeta1" `
  -PlotId "plot-001"
```

This launches the normal player client with the default/admin identity and creates a local runtime test portal only if no matching authored `ScenePortal` exists. The bot launcher uses the same spawn-relative portal position in each client. The portal is a runtime test object, not a saved scene asset.

## Run five bots

Keep the owner/admin Game3D client open in one window. In a second PowerShell window:

```powershell
& "E:\mmorpggo\testbeta1\tools\RiftWorldGame3DAIBots\Start-RiftWorld-Game3D-AIBots.ps1" `
  -RepoRoot "E:\mmorpggo\testbeta1" `
  -Count 5 `
  -PlotId "plot-001" `
  -DurationSeconds 180
```

Because the default target is live Maincloud, the launcher requires you to type `MAIN` before it starts any bot process. This is intentional. Each bot is a separate Game3D window and independent player identity. `-Count` is limited to 10 because every bot is a full 3D client and uses substantially more resources than a headless test client.

Use `-KeepOpen` to leave the Game3D bot windows running until you close them yourself:

```powershell
& "E:\mmorpggo\testbeta1\tools\RiftWorldGame3DAIBots\Start-RiftWorld-Game3D-AIBots.ps1" `
  -RepoRoot "E:\mmorpggo\testbeta1" `
  -Count 5 `
  -PlotId "plot-001" `
  -KeepOpen
```

## Important scene requirement

The bot does not teleport past the gate. It uses a real loaded `ScenePortal` component or the local runtime test portal described above. The portal targets the `SceneId` registered on the matching `WorldPlotParcel`, and that destination scene must be enabled in Game3D Build Settings. If test-portal mode is disabled and no matching authored portal is loaded, the bot logs a waiting message rather than bypassing the gate. While inside, each bot performs a policy recheck every 15 seconds; these checks use the existing admission reducer and therefore also create normal gate audit entries during this short test.

Movement is direct steering toward the portal and then simple in-bounds waypoints; this is not a full navmesh/pathfinding solver. Dense walls or blocked passages may require a pathfinding layer before bots can navigate around them.

## Verify the result

Watch the bot windows / their console output for:

- `[RIFTWORLD CONNECTED] Identity: ...` — distinct identity per bot.
- `[RIFTWORLD READY]` — its subscription is applied.
- `[RIFTWORLD AI BOT] Entering world ...` — normal player creation/login path.
- `[WORLD PLAYER] Join requested ...` — canonical WorldStream presence has started.
- `[RIFTWORLD AI BOT] BOTH gate checks approved ...` — both gate checks allowed entry.

In the main owner/admin Game3D client, open the plot owner workspace and check the live occupants for `plot-001`. The backend derives occupants from real WorldStream positions; it does not trust a bot-provided occupant identity or location.

The launcher stops the clients when its duration expires unless `-KeepOpen` is used. Player character rows and per-profile authentication tokens are retained. Presence occupant rows are removed by the backend's existing leave/lease cleanup.
