# WorldPlot Multiplayer Test — Fix 3

The user's evaluated MSBuild `Compile` list confirms `WorldPlotMultiplayerProbe.cs` is included, and the file declares `public static class WorldPlotMultiplayerProbe` in `namespace Game3D;`. This repair leaves that source file and `Game3D.csproj` untouched, and changes only the call in `Program.cs` to an explicit global-qualified type reference:

```csharp
global::Game3D.WorldPlotMultiplayerProbe.Draw(net);
```

The installer backs up `Program.cs`, preserves UTF-8 BOMs, and validates the exact source declaration and call before editing. No database tables, reducers, connections, subscriptions, or other source files are changed.

## PowerShell 5.1

Extract this ZIP into `E:\mmorpggo\testbeta1`, then run:

```powershell
$RepoRoot = 'E:\mmorpggo\testbeta1'
$Zip = "$env:USERPROFILE\Downloads\WorldPlotMultiplayerTest-Fix3-beta1a.zip"

Expand-Archive -LiteralPath $Zip -DestinationPath $RepoRoot -Force

& "$RepoRoot\WorldPlotMultiplayerTest-Fix3\Install\FIX-ProbeNamespaceResolution.ps1" -RepoRoot $RepoRoot

dotnet build "$RepoRoot\Ny mappe (49)\samples\Game3D\Game3D.csproj" -c Release -t:Rebuild
```

The `CS1591` documentation warnings and the separate `CS8602` nullability warning are unrelated and are not changed by this fix.
