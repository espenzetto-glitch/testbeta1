# WorldPlot Physical 3D Debugger — beta1a

Adds an actual 3D render-pass debugger for WorldPlot parcels. It reads the existing player's `WorldPlotParcel` table cache and draws wireframe bounds only for scenes currently loaded by the anchor/current/WorldStreamer scene set.

- Green: this client owns the plot.
- Blue: another identity owns it.
- Gold: unowned and for sale.
- Red: locked.
- Draws lower and upper parcel perimeters, four vertical corner posts, a center beacon, and a screen-projected label above the plot.
- **F7** toggles the physical 3D overlay.
- **F8** remains the existing multiplayer snapshot/sync panel.

No reducer, table, subscription, connection, ownership, or purchase logic is added or changed. The debugger does not create or publish scenes; it visualizes the bounds and owner data already present in `WorldPlotParcel` and only for currently loaded scenes.

## Install (PowerShell 5.1)

Extract this ZIP into `E:\mmorpggo\testbeta1`, then run:

```powershell
$RepoRoot = 'E:\mmorpggo\testbeta1'
Set-ExecutionPolicy -Scope Process Bypass -Force
& "$RepoRoot\WorldPlotPhysicalDebugger\Install\INSTALL-WorldPlotPhysicalDebugger.ps1" -RepoRoot $RepoRoot

dotnet build "$RepoRoot\Ny mappe (49)\samples\Game3D\Game3D.csproj" -c Release -t:Rebuild
```

The installer backs up `Program.cs`, creates `WorldPlotPhysicalDebugger.cs`, and adds a `World.Render3D` callback plus a 2D owner-label overlay call. It is additive and idempotent. It fails before writing if the expected integration anchor is missing or ambiguous, or if a different debugger source file already exists.

## Runtime

Run the game as before. The physical bounds debugger is enabled by default. Press **F7** to toggle it. Press **F8** for the local two-client snapshot comparison panel.
