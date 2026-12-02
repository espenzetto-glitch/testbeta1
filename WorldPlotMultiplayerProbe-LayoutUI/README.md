# WorldPlot Multiplayer Diagnostics – Editable HUD (beta1a)

This additive update gives the existing F8 multiplayer diagnostics panel the same movable/scalable HUD behavior used by the physical WorldPlot debugger.

## Controls

- **F8** – open/close the multiplayer diagnostics panel (original behavior retained).
- **F9** – enter/leave layout-edit mode. This shares the existing F9 HUD edit hotkey.
- **Drag the panel header** – move the diagnostics panel while F9 edit mode is active.
- **Drag the bottom-right corner** – resize the panel while F9 edit mode is active.
- **C** – hide/show the diagnostics panel.

Position, scale, and visibility are saved per `RIFTWORLD_PROFILE` in `%APPDATA%\RiftWorld\multiplayer-probe-ui-<profile>.txt`.

## Installation

Extract the ZIP into `E:\mmorpggo\testbeta1`, then run from Windows PowerShell 5.1:

```powershell
$RepoRoot = "E:\mmorpggo\testbeta1"
& "$RepoRoot\WorldPlotMultiplayerProbe-LayoutUI\Install\INSTALL-WorldPlotMultiplayerProbe-LayoutUI.ps1" -RepoRoot $RepoRoot

dotnet build "$RepoRoot\Ny mappe (49)\samples\Game3D\Game3D.csproj" -c Release -t:Rebuild
```

The installer verifies that the currently installed probe is exactly the expected baseline, creates a `.cs.bak` backup, and then updates only `WorldPlotMultiplayerProbe.cs`. It fails safely without changing files if the existing probe differs. It does not alter `Program.cs`, the project file, SpacetimeDB tables, reducers, connections, or subscriptions.

The diagnostics probe remains read-only. It continues to compare the existing local per-profile snapshots; it does not publish database data or create server-side test records.
