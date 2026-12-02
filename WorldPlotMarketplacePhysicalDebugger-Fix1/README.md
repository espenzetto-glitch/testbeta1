# WorldPlot Marketplace / Physical Debugger — Fix 1

Fixes the compile error caused by constructing `OpenPlotScene` with only one argument.

The union case requires `(PlotId, SceneId)`. This hotfix changes the debugger callback to carry both strings and dispatches:

`new OpenPlotScene(plotId, sceneId)`

It modifies only:
- `samples/Game3D/WorldPlotsGame3DIntegration.cs`
- `samples/Game3D/WorldPlotPhysicalDebugger.cs`

It creates timestamped backups before writing and does not change reducers, generated bindings, schema, connection lifecycle, or existing integration code.

Run in Windows PowerShell 5.1:

```powershell
$RepoRoot = "E:\mmorpggo\testbeta1"
Set-ExecutionPolicy -Scope Process Bypass -Force
& "$RepoRoot\WorldPlotMarketplacePhysicalDebugger-Fix1\FIX-OpenPlotScene-Constructor.ps1" -RepoRoot $RepoRoot

dotnet build "$RepoRoot\Ny mappe (49)\samples\Game3D\Game3D.csproj" -c Release
```

The existing nullable warning in `Game3DWorldPlotCommandDispatcher.cs` is a separate issue and is not modified by this targeted constructor fix. Inspect lines around the warning before changing it; do not blindly suppress nullable analysis.
