# World Plots Runtime HUD Fix 1

Fixes the Raylib-cs `DrawText` overload error in `GameUi.cs`.

The runtime marketplace used a `float` X coordinate in the plot status row. Raylib-cs 7's managed `DrawText` API requires integer coordinates; the compiler then reported two argument-conversion errors. The installer wraps the X expression in `(int)(...)`.

## Install

```powershell
$RepoRoot = "E:\mmorpggo\testbeta1"
$Zip = "$env:USERPROFILE\Downloads\WorldPlotRuntimeHud-Fix1-beta1a.zip"
Expand-Archive -LiteralPath $Zip -DestinationPath $RepoRoot -Force
& "$RepoRoot\WorldPlotRuntimeHud-Fix1\Install\FIX-PlotHudRaylibTextOverload.ps1" -RepoRoot $RepoRoot
dotnet build "$RepoRoot\Ny mappe (49)\samples\Game3D\Game3D.csproj" -c Release
```

The script makes a timestamped full-file backup before editing, refuses ambiguous source matches, and does not change unrelated integration code.

The separate existing nullable warning in `Game3DWorldPlotCommandDispatcher.cs` is not hidden or modified by this hotfix. Its exact source line must be inspected before changing it.
