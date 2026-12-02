# WorldPlot Multiplayer Sync Test — beta1a

This is an additive, read-only multiplayer verification layer for the existing Game3D WorldPlot integration.

## What it adds

- Press **F8** in-game to open or close **WORLD PLOTS / MULTIPLAYER SYNC TEST**.
- Shows the current client profile, identity, SpacetimeDB connection/subscription state, player-row count and WorldStream remote-player count.
- Reads the existing `WorldPlotParcel` and `WorldPlotObject` cache and calculates a deterministic signature containing ownership, sale/lock state, scene IDs, parcel bounds, revisions and saved object transforms/data.
- Each client profile writes a small snapshot under `%AppData%\RiftWorld\MultiplayerProbe`.
- If two client processes run on the same Windows machine with different `--client` profiles, the panel compares their snapshots and reports MATCH, MISMATCH or STALE.
- Displays parcel ownership so the result can be checked after one client purchases a plot.

## Install

Extract the ZIP into `E:\mmorpggo\testbeta1`, then run in Windows PowerShell 5.1:

```powershell
$RepoRoot = 'E:\mmorpggo\testbeta1'
Set-ExecutionPolicy -Scope Process Bypass -Force
& "$RepoRoot\WorldPlotMultiplayerTest\Install\INSTALL-WorldPlotMultiplayerTest.ps1" -RepoRoot $RepoRoot

dotnet build "$RepoRoot\Ny mappe (49)\samples\Game3D\Game3D.csproj" -c Release
```

The installer makes a timestamped backup of `Program.cs` before changing it. It adds one call to the existing HUD frame and adds one new source file. It fails safely if the insertion point is missing or ambiguous, and it will not overwrite a different file with the same helper filename.

## Run two local clients

After installation, run:

```powershell
$RepoRoot = 'E:\mmorpggo\testbeta1'
& "$RepoRoot\WorldPlotMultiplayerTest\Install\RUN-TWO-CLIENTS.ps1" -RepoRoot $RepoRoot
```

The launcher builds once, then opens two standalone player processes with independent profiles `mp-a` and `mp-b`. Each profile gets its own token file. The first time a profile is used, it may need to log in or create/enter a character.

## Test sequence

1. Wait until both clients have connected and entered the world.
2. Press **F8** in both clients. Confirm both show a ready subscription and the two profile identities are different.
3. Confirm the player-row count includes both players. Check the WorldStream remote-player count and confirm the other player is visible in the world.
4. Create or select a plot using the existing admin/editor tools. Wait for both clients to show **MATCH - PLOT CACHE IDENTICAL**.
5. From client A, purchase an available test plot. Wait for the authoritative table update. Both clients should show the same owner identity, ownership state and plot revision, and their signatures should return to MATCH.
6. Save or move a build object on that plot. Both clients should show identical saved-object counts and return to MATCH. Reopen the plot in client B to check that its scene displays the replicated object.

## Scope and important limits

- This probe is **read-only**. It does not invoke `PurchaseWorldPlot`, modify gold, add tables/reducers, change the SpacetimeDB schema, publish the database, or create another database connection.
- Snapshot comparison is automatic only for client processes on the **same Windows machine**, because the snapshot files are local. For clients on different computers, this panel still shows each local client's live counts and ownership, but the files are not shared; a server-side test/session table would be needed for automatic cross-machine comparison.
- `MATCH` means the two client caches currently contain identical plot and saved-object records. It does not by itself prove that server-side wallet deduction is correct or that a purchase was authorized correctly. Those need a separate server-side transaction test.
- The WorldStream count is a runtime observation. Check actual player visibility in the 3D world as well.
- Existing integrations and generated bindings are preserved. No Maincloud publication is performed.
