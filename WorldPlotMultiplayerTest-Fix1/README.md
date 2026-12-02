# WorldPlot Multiplayer Test — Fix 1

This hotfix repairs `CS0103: The name 'WorldPlotMultiplayerProbe' does not exist in the current context` by placing the already-authored probe class in the Game3D project directory, where the SDK's default C# source glob compiles it.

It does **not** change `Program.cs`, the WorldPlot HUD, generated SpacetimeDB bindings, database schema, reducers, connections, or subscriptions. It backs up `Program.cs` and `Game3D.csproj` before adding the missing helper source.

## PowerShell 5.1

Extract this ZIP into `E:\mmorpggo\testbeta1`, then run:

```powershell
$RepoRoot = 'E:\mmorpggo\testbeta1'
Expand-Archive -LiteralPath "$env:USERPROFILE\Downloads\WorldPlotMultiplayerTest-Fix1-beta1a.zip" -DestinationPath $RepoRoot -Force
& "$RepoRoot\WorldPlotMultiplayerTest-Fix1\Install\FIX-MissingWorldPlotMultiplayerProbe.ps1" -RepoRoot $RepoRoot
dotnet build "$RepoRoot\Ny mappe (49)\samples\Game3D\Game3D.csproj" -c Release
```

The installer also accepts `E:\mmorpggo\testbeta1\Ny mappe (49)` as `-RepoRoot` if that is the directory you are currently working from.
