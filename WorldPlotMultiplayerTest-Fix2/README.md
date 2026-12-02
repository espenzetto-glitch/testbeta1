# WorldPlot Multiplayer Test — Fix 2

This hotfix addresses the case where `WorldPlotMultiplayerProbe.cs` exists in `samples\Game3D`, but the compiler still reports `CS0103` from `Program.cs`.

It explicitly includes the probe source in `Game3D.csproj`. The project item first removes the SDK's implicit glob entry and then adds the source exactly once, so it works whether default compile globbing is enabled or disabled. The installer backs up `Game3D.csproj` before changing it. It does not edit `Program.cs`, existing C# integration files, generated SpacetimeDB bindings, tables, reducers, connections, or subscriptions.

## PowerShell 5.1

Extract this ZIP into `E:\mmorpggo\testbeta1`, then run:

```powershell
$RepoRoot = 'E:\mmorpggo\testbeta1'
$Zip = "$env:USERPROFILE\Downloads\WorldPlotMultiplayerTest-Fix2-beta1a.zip"

Expand-Archive -LiteralPath $Zip -DestinationPath $RepoRoot -Force

& "$RepoRoot\WorldPlotMultiplayerTest-Fix2\Install\FIX-ExplicitProbeCompile.ps1" -RepoRoot $RepoRoot

dotnet build "$RepoRoot\Ny mappe (49)\samples\Game3D\Game3D.csproj" -c Release -t:Rebuild
```

You can also pass `E:\mmorpggo\testbeta1\Ny mappe (49)` or the `samples\Game3D` folder as `-RepoRoot`.

`CS8602` in `Game3DWorldPlotCommandDispatcher.cs` is a separate nullable-reference warning and is not modified by this hotfix.
