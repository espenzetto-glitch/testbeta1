# WorldPlot Physical Debugger – Fix 2 (beta1a)

## Cause
The Game3D SDK-style project was compiling the active `WorldPlotPhysicalDebuggerOverlay.cs` and a timestamped copy under `samples/Game3D/Backups/`. Both copies declared the same class, causing duplicate type/member errors.

## Repair
`Install/FIX-Exclude-Backup-Sources.ps1` adds this item to `Game3D.csproj`:

```xml
<Compile Remove="Backups/**/*.cs" />
```

This keeps all backups on disk and prevents their `.cs` copies from being compiled. The installer backs up `Game3D.csproj`, uses an exact single-anchor patch, and stops safely if the anchor is ambiguous.

## Install
Extract this ZIP into `E:\mmorpggo\testbeta1`, then run:

```powershell
$RepoRoot = "E:\mmorpggo\testbeta1"
& "$RepoRoot\WorldPlotPhysicalDebugger-Fix2\Install\FIX-Exclude-Backup-Sources.ps1" -RepoRoot $RepoRoot
dotnet build "$RepoRoot\Ny mappe (49)\samples\Game3D\Game3D.csproj" -c Release -t:Rebuild
```

This package does not alter `Program.cs`, `GameUi.cs`, the live debugger implementation, the physical boundary drawing, WorldPlot tables/reducers, or database connections.
