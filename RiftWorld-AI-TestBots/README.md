# RiftWorld AI Test Bots

This is an additive, headless multiplayer test-client launcher for the RiftWorld Game3D / SpacetimeDB project.

## What the bots do

- Launch multiple independent SpacetimeDB client connections.
- Create and persist a separate anonymous identity token for each `RiftBotNN` profile. They do not read or reuse the Game3D administrator token.
- Read the selected `WorldPlotParcel` row and use its `SceneId` and bounds.
- Join the existing `WorldStream` player table using the same `JoinWorld` and `UpdateMyPosition` reducers used by Game3D.
- Approach the plot, submit `RequestWorldPlotGateAdmission` and `RequestWorldPlotGateEntry`, and move inside only when the reported checks allow it.
- Patrol inside the plot for a short period, leave, and retry admission. This makes it possible to block a bot while it is inside and observe its next re-entry attempt being denied.
- Create a normal `Mage` character for each bot identity using the existing `EnterWorld` reducer, then publish `WorldStream` presence.
- Print each bot's SpacetimeDB identity so the owner can add that exact identity to the plot's block list.
- Discover and call a generated plot-presence/occupant heartbeat reducer by reflection when it is present in the refreshed bindings. This lets the headless clients exercise the same occupant heartbeat path without hard-coding a possibly stale reducer signature.
- Read the occupant table by reflection when the regenerated C# bindings expose it. Also report `WorldStream.WorldPlayer` counts.
- On Ctrl+C or timeout, issue `WorldStream.LeaveWorld` for each joined bot and disconnect.

These are autonomous rule-based test agents, not LLM-driven Qwen agents. They are real independent network clients and exercise server reducers rather than inserting fake rows directly into database tables. They do not open a separate rendered Game3D window; connected Game3D clients should see them as remote WorldStream player avatars when their subscriptions and visibility range include the bots.

## Requirements

- Windows PowerShell 5.1 or PowerShell 7.
- .NET SDK 11.0.100 or newer for this separate client tool.
- SpacetimeDB ClientSDK / BSATN runtime 2.17.0 (restored by `dotnet run`).
- The Game3D `WorldStreamCSharpBindings` folder at `Ny mappe (49)\samples\Game3D\WorldStreamCSharpBindings`.
- Regenerate `WorldStreamCSharpBindings` after the maincloud publish before testing the new occupant table. The launcher can compile with older bindings that include the required WorldStream and gate reducers, but without the new presence reducer it will print a warning and cannot populate `WorldPlotGateOccupant` directly. The bot's regular WorldStream movement and gate admission tests still run.

## Install

Extract the ZIP anywhere, then run:

```powershell
Set-ExecutionPolicy -Scope Process Bypass -Force
& .\RiftWorld-AI-TestBots\Install-RiftWorld-AI-TestBots.ps1 -RepoRoot 'E:\mmorpggo\testbeta1'
```

If the ZIP was extracted into a different folder, adjust the path to `Install-RiftWorld-AI-TestBots.ps1` accordingly.

The installer copies the launcher under `tools\RiftWorldAiBotLauncher`. It does not modify Game3D, backend source, generated bindings, or the database. If an old launcher folder exists, it is backed up first.

## Refresh the current generated bindings (recommended)

The maincloud publish added `world_plot_gate_occupant` and `world_plot_gate_block`. Refresh the current `WorldStreamCSharpBindings` before launching so the bot can see those tables and discover the newly generated presence reducer. The refresh script first moves the entire current binding folder into a timestamped backup and asks for the word `REGENERATE`. If generation fails or either new table is missing, it restores the previous folder automatically.

```powershell
& 'E:\mmorpggo\testbeta1\tools\RiftWorldAiBotLauncher\Refresh-WorldStreamBindings.ps1' `
    -RepoRoot 'E:\mmorpggo\testbeta1' `
    -BackendRoot 'E:\Ny mappe (65)\my-spacetime-app\spacetimedb'
```

The script generates only `WorldStreamCSharpBindings`; it does not touch the legacy `module_bindings`, backend source, or Game3D integration code.

## Launch five bots

```powershell
& 'E:\mmorpggo\testbeta1\tools\RiftWorldAiBotLauncher\Start-RiftWorld-AIBots.ps1' `
    -Count 5 `
    -PlotId 'plot-001' `
    -DurationSeconds 180
```

The script asks you to type `MAIN` before connecting to the live maincloud database. Use Ctrl+C to stop early.

Examples:

```powershell
# Ten bots for five minutes
& 'E:\mmorpggo\testbeta1\tools\RiftWorldAiBotLauncher\Start-RiftWorld-AIBots.ps1' -Count 10 -PlotId 'plot-001' -DurationSeconds 300

# Run until Ctrl+C
& 'E:\mmorpggo\testbeta1\tools\RiftWorldAiBotLauncher\Start-RiftWorld-AIBots.ps1' -Count 5 -PlotId 'plot-001' -DurationSeconds 0

# Explicitly target a different server/database
& 'E:\mmorpggo\testbeta1\tools\RiftWorldAiBotLauncher\Start-RiftWorld-AIBots.ps1' -Count 3 -PlotId 'plot-001' -ServerUri 'http://localhost:3000' -Database 'your-local-database'
```

## Identity tokens

Each bot token is saved under:

`%LOCALAPPDATA%\RiftWorld\AIBots\riftbotNN.token`

Keep these files private. Deleting one causes that bot to create a new identity on its next launch. The bots never read `spacetime-client-token.txt`, `game-client-*.token`, or admin token files.

## Important testing notes

- Start with 3-5 bots. The launcher permits up to 20; increase gradually.
- The bots use the selected live `WorldPlotParcel` bounds and scene. If your target plot is not `plot-001`, pass the correct `-PlotId`.
- The `--chunk-x` and `--chunk-y` values default to 0. If your plot's WorldStreamer location uses another cell, supply its coordinates.
- A bot that is already inside is not forcibly ejected when it becomes blocked. It leaves on its next patrol cycle and then tests whether it can re-enter.
- `WorldPlotGateOccupant` counts require the matching generated client table binding. Regenerate `WorldStreamCSharpBindings` after publishing the new backend schema.
- Admission reducer decisions are server-authoritative. If a gate/policy rejects a bot, the bot remains outside and retries later.
- These bots create persistent `PlayerCharacter` records (one per saved bot identity), write real WorldStream presence, invoke gate admission and may create server-side audit/occupant rows. Their character rows and token files remain after shutdown. Reusing the same token files reuses the same identities; deleting a token creates a new bot identity and another character.
- The `MAIN` confirmation does not isolate the test. This is the live production database, so start with 3-5 bots and stop them when finished.
- A bot already inside is not forcibly ejected when blocked. It exits on its normal patrol cycle and tests whether the next entry is denied.
