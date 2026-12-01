# RiftWorld WorldStream Shared Spawn Fix (.NET 11)

This is an installable repair package for the `beta1a` branch of:

`https://github.com/espenzetto-glitch/testbeta1/tree/beta1a`

It makes the two test clients start in the same scene and shared spawn area, while publishing the actual locally controlled `PlayerController` transform to WorldStream.

## What it changes

- Uses the scene's real `Player` object (the object carrying `PlayerController`) as the local WorldStream player instead of creating a second local proxy.
- Publishes that object's actual position and yaw, so remote clients see player movement and facing direction.
- Uses the scene's authored starting position. In the inspected `_1.cs` world script that is `(0, 0.9, -4)`.
- In shared-spawn test mode, applies a stable profile offset: Client A starts at the authored X position; Client B starts 1.5 world units to the right. Both remain in the same streamed chunk and scene, without overlapping exactly.
- Includes a matching fallback spawn if a scene has not created the controlled Player object yet.
- Keeps each client's SpacetimeDB identity/token separate (`game-client-A.token`, `game-client-B.token`).
- Includes the previous lifecycle repair: reconnect rejoin state, presence freshness filtering, identity-based deduplication, and removal of the invalid `Scenes/NewScene` build entry while retaining NewScene1-NewScene7.
- Leaves persistent `PlayerCharacter` records, the admin integration, ability paths, generated bindings, and other scene code intact.

## Install

1. Close all Game3D windows.
2. Extract the `WorldStreamSharedSpawnFix` folder directly into:

   `E:\mmorpggo\testbeta1\WorldStreamSharedSpawnFix`

3. Open Windows PowerShell 5.1 and enter that folder:

   ```powershell
   Set-Location -LiteralPath "E:\mmorpggo\testbeta1\WorldStreamSharedSpawnFix"
   Set-ExecutionPolicy -Scope Process Bypass -Force
   .\Install-WorldStreamSharedSpawnFix.ps1
   ```

4. The installer checks for the .NET 11 SDK, validates the source versions, makes timestamped backups, applies the repair, and builds using `net11.0` and the SDK's Roslyn compiler.

The installer accepts the inspected `beta1a` files or the previous `WorldStreamLifecycleFix` package versions. If a file contains other local edits, it stops before overwriting it.

## Start both clients

After the installer reports `BUILD SUCCEEDED`, run:

```powershell
.\Start-TwoClients.ps1
```

It opens two separate PowerShell windows. Each runs the player build, not the editor:

- Client A: `--player --client A`
- Client B: `--player --client B`

Both use `RIFTWORLD_SHARED_SPAWN=1` and target `net11.0`.

You can also start them manually in two PowerShell windows from `E:\mmorpggo\testbeta1\Ny mappe (49)`:

**Window A**

```powershell
$env:RIFTWORLD_SHARED_SPAWN = '1'
dotnet run --no-build --framework net11.0 --project ".\samples\Game3D\Game3D.csproj" -- --player --client A
```

**Window B**

```powershell
$env:RIFTWORLD_SHARED_SPAWN = '1'
dotnet run --no-build --framework net11.0 --project ".\samples\Game3D\Game3D.csproj" -- --player --client B
```

## What to verify

Both clients should load the same first enabled scene (NewScene1 after the invalid entry is removed). The local player bodies should start roughly 1.5 units apart. Each log should show a `[WORLD PLAYER] Join requested` line and then `Visible remote players: 1` once the other client's presence row is subscribed and in range.

Move Client A with WASD. Client B should see A's network avatar move; move Client B and Client A should see B move. The `WorldStreamMultiplayerBridge` is now linked to the actual controlled player object.

## Notes and limits

- This is a client-side shared spawn/test-mode change. It does not move or overwrite persistent RPG `PlayerCharacter.X/Y` values.
- Both client profiles should be different. Do not launch two windows with the same `--client` profile because they would share one saved identity/token.
- Server-side cleanup for abruptly disconnected presence rows still depends on the authoritative SpacetimeDB module. The client-side 45-second freshness filter only removes stale rows from client visibility.
- A successful local build does not prove live multiplayer visibility; perform the two-client test above.
