# World Plots Runtime HUD — Game3D

Additive patch for `Ny mappe (49)/samples/Game3D/GameUi.cs`.

## What this adds

- Adds a `Plots` button to the existing in-game bottom menu, alongside Spells / Admin / Edit UI / Log out.
- Opens a draggable, resizable-compatible-style panel using the same Raylib drawing and input helpers as the existing MMORPG HUD.
- `ALL PLOTS` and `MY PLOTS` directory filters.
- Shows ownership, sale/lock status, scene ID, price, bounds, saved object count, revision and the current character's Gold.
- Uses the already-connected player `NetClient` and its existing `WorldPlotParcel` / `WorldPlotObject` subscription cache.
- Sends purchases through the existing generated `PurchaseWorldPlot(plotId)` reducer. The server remains authoritative.
- Offers `ENTER PLOT SCENE` only when the scene file exists locally and the scene is included in Build Settings. Locked plots are visitable only by their owner from this UI.

## Why this is the right runtime path

`Program.cs` already calls `ui.Frame(net)` from its existing `DrawHud(World)` callback. This patch extends that same `GameUi.Frame` path, so the button and panel are visible during editor Play Mode and standalone player gameplay. It does not depend on the editor toolbar or `RiftWorldAdminHud`.

## Install

Extract this ZIP into the repository root, then run in Windows PowerShell 5.1:

```powershell
$RepoRoot = "E:\mmorpggo\testbeta1"
Set-ExecutionPolicy -Scope Process Bypass -Force

& "$RepoRoot\WorldPlotRuntimeHud\Install\INSTALL-WorldPlotRuntimeHud.ps1" -RepoRoot $RepoRoot

dotnet build "$RepoRoot\Ny mappe (49)\samples\Game3D\Game3D.csproj" -c Release
```

## In-game use

1. Launch Game3D and enter a character into the world.
2. Find `Plots` in the existing bottom-left game menu.
3. Browse `ALL PLOTS` or `MY PLOTS`.
4. Select a plot to inspect its price, owner, scene, saved objects and bounds.
5. Select `BUY PLOT` for an available listing.
6. Select `ENTER PLOT SCENE` when the scene exists locally and is included in Build Settings.

## Notes and limitations

- This is a runtime marketplace / scene-entry UI, not a full in-game object placement editor. The existing editor Plot Marketplace and Physical Debugger remain intact.
- A plot scene must be present on the client and included in Build Settings before runtime scene entry is offered. A database SceneId alone does not transfer the scene JSON asset to other clients.
- Purchase success, server-side Gold deduction and replication must still be verified in-game. The UI displays a pending message after sending the reducer, not a false success confirmation.
- Existing GameUi source is backed up to `Ny mappe (49)\Backups\WorldPlotRuntimeHud-<timestamp>` before modification.
- The installer computes the complete patched source in memory and only writes after all unique anchors validate. If an anchor differs, it exits without changing `GameUi.cs`.
