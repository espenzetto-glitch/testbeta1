# RiftWorld — Independent Gate Monitor for Every Plot

This is an additive completion package for the existing `beta1a` branch. It uses the existing `WorldPlotParcel`, `WorldPlotGateMonitor`, `WorldPlotGateRule`, `WorldPlotAdmin`, `RiftWorldCommandBus`, and Gate Monitor UI. It does not replace or remove existing integration code.

## What it does

- Every plot has its own `WorldPlotGateMonitor` row, keyed by `PlotId`.
- Gate rules use the composite key `PlotId + ":" + RuleId`; the same rule ID can be reused on another plot without collision.
- A plot owner can only initialize or manage their own plot's monitor. A RiftWorld administrator can migrate all plots.
- When the owner opens that plot's existing Gate Monitor panel, the existing UI sends `EnsureWorldPlotGateMonitorForOwner(plotId)`. The reducer creates a disabled monitor only when that plot does not already have one.
- `MigrateWorldPlotGateMonitors` backfills all existing plots. It is safe to run more than once and never resets existing monitor settings.
- New plots are initialized the first time their owner opens the Gate Monitor panel. Existing plots can be backfilled in one admin migration.

## Important safety behaviour

- Newly created monitor rows default to `Enabled = false`; owners explicitly turn the gate on.
- Existing monitors and rules are not overwritten by ensure or migration.
- The installer refuses to overwrite a different existing server partial.
- The installer does not edit `RiftWorldCommandBus.cs`, `WorldPlotGateMonitorGame3DIntegration.cs`, generated bindings, or any existing project files.
- The installer is additive; keep all timestamped backups and existing integrations.

## Install — Windows PowerShell 5.1

Extract the ZIP so `RiftWorld-PerPlot-Gates` is under `E:\mmorpggo\testbeta1`, then run:

```powershell
Set-Location "E:\mmorpggo\testbeta1"
Set-ExecutionPolicy -Scope Process Bypass -Force

& ".\RiftWorld-PerPlot-Gates\Install\Install-RiftWorldPerPlotGates.ps1" `
  -RepoRoot "E:\mmorpggo\testbeta1" `
  -Game3DRoot "E:\mmorpggo\testbeta1\Ny mappe (49)\samples\Game3D" `
  -SpacetimeDbRoot "E:\Ny mappe (65)\my-spacetime-app\spacetimedb" `
  -ServerProjectPath "E:\Ny mappe (65)\my-spacetime-app\spacetimedb\StdbModule.csproj" `
  -DryRun
```

If the dry run passes, repeat without `-DryRun`:

```powershell
& ".\RiftWorld-PerPlot-Gates\Install\Install-RiftWorldPerPlotGates.ps1" `
  -RepoRoot "E:\mmorpggo\testbeta1" `
  -Game3DRoot "E:\mmorpggo\testbeta1\Ny mappe (49)\samples\Game3D" `
  -SpacetimeDbRoot "E:\Ny mappe (65)\my-spacetime-app\spacetimedb" `
  -ServerProjectPath "E:\Ny mappe (65)\my-spacetime-app\spacetimedb\StdbModule.csproj"
```

The installer checks that the current Game3D command bus and Gate Monitor UI already contain the expected per-plot routes. If the backend already has an implementation, it stops rather than creating duplicate reducers.

## Build, deploy and migrate

Use the backend target already established in this project (`net10.0`, WASI). First build:

```powershell
Set-Location "E:\Ny mappe (65)\my-spacetime-app\spacetimedb"
dotnet publish .\StdbModule.csproj -c Release -f net10.0 -r wasi-wasm -p:RiftWorldBackendBuild=true
```

Publish the resulting WASM to a **test database first**:

```powershell
$Wasm = ".\bin\Release\net10.0\wasi-wasm\publish\StdbModule.wasm"
if (!(Test-Path $Wasm)) { throw "Fresh WASM not found: $Wasm" }
Get-Item $Wasm | Select-Object FullName, Length, LastWriteTime
spacetime publish YOUR_TEST_DATABASE --server maincloud --bin-path $Wasm
```

After deployment, regenerate the existing C# client bindings into the same `WorldStreamCSharpBindings` directory used by Game3D. Do not generate into the excluded legacy `module_bindings` folder. Confirm these reducers exist in the new schema:

- `EnsureWorldPlotGateMonitorForOwner`
- `OwnerConfigureWorldPlotGateMonitor`
- `OwnerUpsertWorldPlotGateRule`
- `OwnerDeleteWorldPlotGateRule`
- `MigrateWorldPlotGateMonitors`

Then build Game3D using the project's existing target:

```powershell
Set-Location "E:\mmorpggo\testbeta1\Ny mappe (49)\samples\Game3D"
dotnet build .\Game3D.csproj -c Release -p:SharpTfm=net11.0
```

### Backfill existing plots

Sign in with a RiftWorld administrator identity and run the migration once against the test database:

```powershell
spacetime call YOUR_TEST_DATABASE MigrateWorldPlotGateMonitors --server maincloud
```

The reducer creates a disabled monitor for each plot that is missing one. Re-running it is safe.

### New plots

When a plot owner opens the selected plot's existing Gate Monitor panel, the client sends the ensure request for that exact `PlotId`. The server verifies that the caller owns that plot (or is a RiftWorld admin), then creates only that plot's missing monitor row. The owner then enables/configures it from the existing panel.

## Test checklist

1. Create or identify three plots owned by three different identities.
2. Run the admin migration.
3. Verify each plot has one `WorldPlotGateMonitor` row with its own `PlotId`.
4. Log in as Owner A and open Plot A's Gate Monitor. Owner A should not be able to configure Plot B or Plot C.
5. Add rule ID `front-door` to Plot A and then add the same rule ID to Plot B. Both should coexist because their `RuleKey` values include their plot IDs.
6. Log in as Owner B. Owner B should manage only Plot B.
7. Confirm pre-existing gate settings/rules did not change.

## Scope and honest limitation

This package completes per-plot monitor provisioning and owner authorization using the existing Gate Monitor UI and command bus present in `beta1a`. It does not silently patch the main `CreateWorldPlot` reducer because that source is maintained in the separate local SpacetimeDB project and its exact current implementation is not in this repository branch. Instead, new plots are initialized automatically on first owner opening of the Gate Monitor, and the admin migration covers all existing plots. If you want creation-time provisioning as well, that should be added as a one-line call inside your actual `CreateWorldPlot` reducer after the new `WorldPlotParcel` row is inserted, using the same `RiftWorldOwnerGateEnsureMonitorRow(ctx, plotId)` helper.
