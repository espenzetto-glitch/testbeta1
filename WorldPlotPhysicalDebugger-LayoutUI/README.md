# WorldPlot Physical Debugger — Movable / Scalable UI

Additive patch for the already installed `WorldPlotPhysicalDebuggerOverlay.cs`.

## Controls

- **F9**: enter/leave the same layout-edit hotkey used by the game HUD.
- **Drag the header** while editing: move the plot debugger panel.
- **Drag the bottom-right corner** while editing: resize the panel.
- **C**: hide/show the plot debugger HUD and the projected owner labels.
- **F7**: independently toggle the physical 3D parcel boundary lines.

The panel position, scale, and visibility are saved per client profile in `%APPDATA%\RiftWorld`.

## Install

Extract this ZIP into the repository root, then run in PowerShell 5.1:

```powershell
$RepoRoot = "E:\mmorpggo\testbeta1"
& "$RepoRoot\WorldPlotPhysicalDebugger-LayoutUI\Install\INSTALL-WorldPlotPhysicalDebugger-LayoutUI.ps1" -RepoRoot $RepoRoot

dotnet build "$RepoRoot\Ny mappe (49)\samples\Game3D\Game3D.csproj" -c Release -t:Rebuild
```

The installer requires the existing `samples\Game3D\WorldPlotPhysicalDebuggerOverlay.cs` installed by the previous Fix 1 package. It uses exact anchors, stops without changing files if the source layout does not match, and creates a timestamped backup before writing.

This changes only that debugger overlay source. It does not edit `GameUi.cs`, `Program.cs`, `Game3D.csproj`, your existing `WorldPlotPhysicalDebugger.cs`, or any SpacetimeDB code.
