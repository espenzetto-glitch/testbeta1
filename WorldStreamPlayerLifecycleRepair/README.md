# RiftWorld Player Lifecycle Repair (SharpEngine / .NET 11)

This patch targets the runtime symptoms seen in the two-client test:

- `PlayerController.Start()` was being logged again as `NewScene3`, `NewScene4`, etc. streamed in. That indicates player controllers are being activated from multiple scene copies.
- `[WORLD PLAYER] Visible remote players` changed from `1` to `0` during scene loading. The bridge previously removed every remote proxy immediately when one snapshot did not contain that player.
- The multiplayer bridge must use the live controller transform, not the saved `PlayerCharacter` coordinates, as the authoritative position.

## What it changes

1. Adds a per-`World` singleton claim to the existing `PlayerController`. The first controller owns movement and camera; later streamed copies of the saved `Player` object are destroyed at runtime. The original file is patched in place, not replaced.
2. For bridge revisions that still used saved `PlayerCharacter.X/Y`, switches presence publishing to the live `PlayerController` transform and yaw, and attaches the existing `WorldStreamEntityLink` to that controller. If your currently installed bridge already contains controller-transform logic, the installer preserves it rather than replacing it.
3. Adds an eight-second remote-presence grace cache. A temporary empty table read during a merged-scene transition will not instantly remove a remote player's visual. Existing 45-second row freshness logic remains in place.
4. Retains the user's current `NetClient`, ability/PvP integration, player character rows, social C# 15 unions, scene streamer and generated SpacetimeDB bindings.

## Install (Windows PowerShell 5.1)

Extract this folder inside `E:\mmorpggo\testbeta1`, next to `Ny mappe (49)`. Close both game clients first, then:

```powershell
Set-Location -LiteralPath "E:\mmorpggo\testbeta1\WorldStreamPlayerLifecycleRepair"
Set-ExecutionPolicy -Scope Process Bypass -Force
.\Install-WorldStreamPlayerLifecycleRepair.ps1
```

The installer creates a timestamped backup under:

`E:\mmorpggo\testbeta1\Backups\WorldStreamPlayerLifecycleRepair\`

It stops before writing if expected source anchors are missing. It does not touch the generated SpacetimeDB bindings or NetClient.

## Test two clients

After a successful install, use the already-extracted runner:

```powershell
Set-Location -LiteralPath "E:\mmorpggo\testbeta1\WorldStreamSharedSpawnFix"
.\Start-TwoClients.ps1
```

Expected runtime pattern:

```text
[Player] Claimed the single local-player slot for this merged World
[Player] Removing duplicate PlayerController from a streamed scene: Player
[WORLD PLAYER] Join requested: ...
[WORLD PLAYER] Visible remote players: 1
```

A repeated `Removing duplicate...` line while new scenes stream is acceptable if those scenes contain saved Player objects; a repeated `Third-person controller started` for those duplicates should stop.

## Validation limitation

The installer builds the `Game3D` .NET 11 project. The project excludes `Scripts/**` from MSBuild and SharpEngine compiles those files dynamically when the game starts. Therefore the first game startup must also be checked for script compilation errors. The installer is source-anchored and refuses mismatched layouts. This package has not been run against the user's Windows environment from this container.
