# RiftWorld – Server Gold / HUD Fix

This is an **additive, guarded package** for the existing RiftWorld / SharpEngine Game3D project.

## What it does

- Verifies that new characters are initialized with `PlayerCharacter.Gold = 1000` in the backend's `MmoWorldEntry.cs`.
- Changes only that one initializer from `0` to `1000` if it is still zero. It creates a timestamped backup first.
- Verifies that Game3D already reads gold from the subscribed server `PlayerCharacter` row:
  - `NetClient` subscribes to all tables.
  - `NetClient.Me()` finds the row matching the authenticated identity.
  - `GameUi` displays `me.Gold`.
  - The town-auction HUD displays `player.Me()?.Gold`.
- Includes a separate backend publish script, a read-only database inspection script, and a new-profile test launcher.

## What it deliberately does NOT do

- It does not create a second/local gold balance.
- It does not alter the HUD to use local state. The current HUD is already database-backed.
- It does not overwrite `Program.cs`, `NetClient.cs`, `GameUi.cs`, `RiftWorldTownAuctionClient.cs`, or generated bindings.
- It does not change existing player balances. The `Gold = 1000` initializer applies only when `EnterWorld` creates a new `PlayerCharacter` row.
- It does not use `--delete-data` and does not reset the database.

## Default paths

- Backend: `E:\Ny mappe (65)\my-spacetime-app\spacetimedb`
- Game3D: `E:\mmorpggo\testbeta1\Ny mappe (49)\samples\Game3D`
- Maincloud database: `my-spacetime-app-xch90`

## Install

Extract this ZIP anywhere, open Windows PowerShell 5.1, then run:

```powershell
Set-ExecutionPolicy -Scope Process Bypass -Force
.\Install-RiftWorld-GoldServerHudFix.ps1
```

Optional explicit paths:

```powershell
.\Install-RiftWorld-GoldServerHudFix.ps1 `
  -BackendRoot 'E:\Ny mappe (65)\my-spacetime-app\spacetimedb' `
  -Game3DRoot 'E:\mmorpggo\testbeta1\Ny mappe (49)\samples\Game3D'
```

The installer is idempotent. Run it again safely; it will report if the initializer is already 1000.

## Publish the backend

After installation, run the separate publish script:

```powershell
.\Publish-RiftWorld-GoldServerHudFix.ps1
```

It explicitly builds the backend as .NET 10 WASI/WASM (`-f net10.0 -r wasi-wasm` and `RiftWorldBackendBuild=true`). This is important because the backend project does not automatically assign `wasi-wasm` for net10.0; omitting `-r wasi-wasm` can update only the managed DLL output and leave an older `.wasm` file behind. The script verifies the WASM timestamp and size, then asks you to type `MAIN` before it calls `spacetime publish`. The Spacetime CLI may then ask for its own confirmation; type `y` only after checking that the target is `maincloud` and `my-spacetime-app-xch90`.

## Verify the stored database value

Run:

```powershell
.\Inspect-RiftWorld-PlayerGold.ps1
```

This uses a read-only SQL query. If your database's SQL table identifier differs from `player_character`, the script prints the command to run after checking the table name with `spacetime describe my-spacetime-app-xch90 tables --server maincloud`.

## Test a genuinely new character

Use a profile name that has never been used on this Windows account:

```powershell
.\Start-RiftWorld-GoldTestPlayer.ps1 -Profile 'goldfix01'
```

The game will open in player mode. Enter a character name and press **ENTER THE WORLD**. That action invokes the server's `EnterWorld` reducer and creates the new row. The newly created row should then display 1,000 gold.

If `goldfix01` already has a token under `%APPDATA%\RiftWorld`, pick another unused profile name. A new profile only gives a fresh identity; the character row is created when you enter the world.

## Existing players

Existing character rows keep their current gold. This package does not silently grant or rewrite balances for existing players. If an existing player should receive a one-time grant, use the existing authorized admin-edit workflow in your project, or implement an explicit audited admin reducer after inspecting the live backend's admin authorization code.
