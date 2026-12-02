# World Plot Marketplace + Physical Debugger

This is an additive follow-up for the already-installed `WorldPlotCSharp15PerPlotScenes` integration.

## Adds

- A first-class `Plots` toolbar button in the existing Game3D RiftWorld manager.
- Explicit manager navigation pages for `PLOT MARKETPLACE` and `PHYSICAL DEBUGGER`.
- Reuses the existing plot directory / purchase / create / configure / build / delete UI and its C# 15 `WorldPlotCommandBridge` dispatch path.
- A physical 3D plot debugger showing the selected plot's native scene, WorldMap cell, WorldStreamer state, bounds, object count, database revision and saved object coordinates.
- Toggleable 3D boundary box geometry and database-object markers in the selected loaded scene.
- Debug geometry is tagged runtime-only using the same `GameObject.Chunk` convention as the existing DB-backed plot-object synchronizer.
- Timestamped source backups.

## Install

Extract the ZIP into the repository root, then run in Windows PowerShell 5.1:

```powershell
$RepoRoot = "E:\mmorpggo\testbeta1"
Set-ExecutionPolicy -Scope Process Bypass -Force

& "$RepoRoot\WorldPlotMarketplacePhysicalDebugger\Install\INSTALL-WorldPlotMarketplacePhysicalDebugger.ps1" -RepoRoot $RepoRoot

dotnet build "$RepoRoot\Ny mappe (49)\samples\Game3D\Game3D.csproj" -c Release
```

The installer expects the previous C# 15 per-plot scene integration, including `Game3DWorldPlotCommandDispatcher.cs` and the `OpenPlotScene` union case.

## Where to find it

Open the Game3D editor and use the new `Plots` toolbar button, or open the existing RiftWorld manager and choose `PLOT MARKETPLACE` / `PHYSICAL DEBUGGER`.

To see physical boundary geometry, select a plot and open its native plot scene. Then use `SHOW 3D PLOT BOUNDARY`. The object marker toggle places small orange runtime-only cubes at persisted database object coordinates.

## Scope and validation

This is editor tooling, not a separate in-game player HUD. The marketplace purchase button uses the existing C# 15 command bridge. Purchase execution and wallet deduction still depend on the server reducer implementation and require runtime verification. The debugger only visualizes data already present in `WorldPlotParcel` and `WorldPlotObject`; it does not add DB tables or publish schema changes.

Build/runtime validation must be run in the user's Windows/.NET environment. Existing code is preserved; timestamped backups are created before writes.
