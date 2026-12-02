# WorldPlot Physical Debugger – Fix 3

Repairs the four missing-color compile errors introduced by the movable/scalable plot debugger HUD.

The installer adds three private color aliases to the existing `WorldPlotPhysicalDebuggerOverlay.cs`:

- `CGold`
- `CGoldDim`
- `CGreen` (aliases the existing `OwnColor`)

It creates a timestamped backup before changing the source and verifies each declaration after writing. It does not replace the overlay, change the project file, or modify any database, reducer, connection, subscription, WorldStreamer, Marketplace, or multiplayer probe code.

## Install

Extract the ZIP into the repository root, then run:

```powershell
$RepoRoot = "E:\mmorpggo\testbeta1"
$Zip = "$env:USERPROFILE\Downloads\WorldPlotPhysicalDebugger-Fix3-beta1a.zip"

Expand-Archive -LiteralPath $Zip -DestinationPath $RepoRoot -Force

& "$RepoRoot\WorldPlotPhysicalDebugger-Fix3\Install\FIX-Add-Missing-PlotDebuggerColors.ps1" -RepoRoot $RepoRoot

dotnet build "$RepoRoot\Ny mappe (49)\samples\Game3D\Game3D.csproj" -c Release -t:Rebuild
```

## Controls after successful build

- F7: toggle the physical 3D parcel bounds.
- F9: edit the debugger HUD layout; drag its header to move and its bottom-right corner to resize.
- C: hide/show the debugger HUD and projected ownership labels.
- F8: multiplayer synchronization probe remains unchanged.
