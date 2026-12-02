# WorldPlot Physical Debugger Fix 1 — additive source collision repair

The first physical debugger installer stopped safely because `samples/Game3D/WorldPlotPhysicalDebugger.cs` already existed with different contents. This package deliberately does **not** overwrite or modify that file.

Instead it adds a uniquely named type and source file:

- `WorldPlotPhysicalDebuggerOverlay.cs`
- `WorldPlotPhysicalDebuggerOverlay`

It adds a `World.Render3D` callback using the existing `NetClient` and adds the 2D projected-label overlay to the existing `Program.cs` HUD after the multiplayer probe call. It uses the existing `WorldPlotParcel` table cache and `WorldLayout` / `WorldStreamer` scene positions.

F7 toggles the 3D bounds/owner labels. F8 remains the multiplayer synchronization probe.

## Install (PowerShell 5.1)

Extract this ZIP into the repository root, then run:

```powershell
$RepoRoot = 'E:\mmorpggo\testbeta1'
Set-ExecutionPolicy -Scope Process Bypass -Force
& "$RepoRoot\WorldPlotPhysicalDebugger-Fix1\Install\INSTALL-WorldPlotPhysicalDebugger-Fix1.ps1" -RepoRoot $RepoRoot

dotnet build "$RepoRoot\Ny mappe (49)\samples\Game3D\Game3D.csproj" -c Release -t:Rebuild
```

The installer backs up `Program.cs` before patching. It never changes the existing `WorldPlotPhysicalDebugger.cs`, `Game3D.csproj`, or any WorldPlot source. It fails before writing if the expected probe hook or unique source conditions are not met.

This is a code patch package; the C# compilation still must be verified by building on the user's Windows project.
