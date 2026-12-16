# RiftWorld Plot Presence + Automation Submodule v1.1 — C# 15 Host Compatible

This is an additive package for the existing RiftWorld `beta1a` Game3D + SpacetimeDB codebase.

It does **not** replace the existing owner workspace, Gate Monitor, plot permissions, admission bridge, WorldStreamer, Admin Studio, Async IDC receivers, Dungeons, or World3D integrations.

## What it changes

### Owner-visible presence roster

The current `LIVE VISITORS` page reads `WorldStream.WorldPlayer` by scene and explicitly filters out the plot owner. That has two shortcomings: the owner is not displayed, and players elsewhere in the same scene can appear as visitors even when they are outside the plot bounds.

This package changes the page to use the server-calculated `WorldPlotGateOccupant` table, filtered by the exact `PlotId` and fresh presence lease. The owner is pinned as a roster row at the top:

- `INSIDE THIS PLOT` when the owner's own heartbeat places them inside the plot bounds.
- `NOT INSIDE THIS PLOT` otherwise.
- The owner never receives Block/Unblock controls for themselves.
- Other active occupants remain listed as visitors with role, grant, block, and unblock controls.
- Blocking uses the dedicated `WorldPlotGateBlock` reducers, rather than only changing a legacy member-role field. The old blocked-member record is also removed on unblock when present.

The backend presence reducer already writes an occupant row for the owner when the owner's own WorldStream position is inside that plot. The UI previously excluded it; this package displays it.

### Native SpacetimeDB C# submodule

Adds a reusable C# submodule assembly mounted inside the existing Main RiftWorld database under the fixed namespace:

`plot_presence_automation`

Its namespaced tables are:

- `plot_presence_automation.presence_sessions` (private server-side session cache)
- `plot_presence_automation.presence_events` (public event history for the current owner UI)
- `plot_presence_automation.automation_rules` (public rule configuration for the current owner UI)
- `plot_presence_automation.automation_intents` (public pending-action list for the current owner UI)

The submodule records owner/visitor `entered` and `left` events, maintains a session snapshot, stores per-plot automation rules, and creates durable pending action intents for matching rules.

The owner workspace gets an `AUTOMATION` page with buttons to create rules for:

- Owner entered
- Owner left
- Visitor entered
- Visitor left

The first UI action type is `log_event`. The submodule also accepts `owner_notice`, `npc_reaction`, and `gate_profile` action types for future consumers.

**Important:** an `AutomationIntent` row with `Status = "pending"` is a queued intent, not proof that an NPC, gate, notification, or other world action has already executed. A later game/AI/gate consumer can subscribe to and process these intents. This package establishes the event and intent contract without pretending those future consumers already exist.

## SpacetimeDB submodule vs Async IDC

SpacetimeDB now has two distinct composition features:

1. **C# submodules** mount a module assembly inside the same database under a namespace. The submodule's tables and functions participate in the root database's schema. Calls made through a scoped `ctx.As.<Namespace>` share the same reducer transaction.
2. **Async inter-database communication (IDC)** sends durable asynchronous reducer calls between separate databases through outbox tables.

This package uses a true C# submodule for presence automation because its data and rule writes belong transactionally with the existing main RiftWorld module. It does not remove or replace the existing Async IDC receiver databases used for Dungeons, World3D, or other independent services. In the same-database submodule, helper calls through `ctx.As.PlotPresenceAutomation` share the root reducer transaction; Async IDC delivers to a different database after the sending transaction commits, in a separate receiver transaction.

Official docs:

- Submodules: https://spacetimedb.com/docs/submodules/
- Inter-database communication: https://spacetimedb.com/docs/databases/inter-database-communication/
- SpacetimeDB 2.17.0 release notes: https://spacetimedb.com/changelog/v2.17.0

### C# 15 host compatibility profile (important)

This revision is prepared for your existing RiftWorld backend's split build profile:

| Project | Target | Language version | Purpose |
|---|---|---|---|
| Main `StdbModule.csproj` | `net10.0` | **C# 15.0** | Existing RiftWorld root module and C# 15 union integration |
| `RiftWorldPlotPresenceAutomation.csproj` | `net10.0` | **C# 14.0** | Native SpacetimeDB submodule assembly |
| Game3D | `net11.0` | Existing C# 15 / preview toolchain | Client and UI integration |

The main backend's existing `Microsoft.Net.Compilers.Toolset` 5.12.0 reference is retained and checked by the installer/build script. The installer does not edit the main backend's `LangVersion`, SDK selection, compiler package, project references, or existing union code. The root integration partial is compiled as part of that C# 15 main project.

**Why the submodule assembly remains C# 14:** the current official SpacetimeDB submodule guide says both the consumer and submodule projects should target .NET 10 and use C# 14. SpacetimeDB 2.18.0 release notes (the latest release as of 2026-12-15) do not announce C# 15 submodule-language support. Therefore this package does not falsely set the submodule assembly itself to C# 15. It keeps the native submodule on the documented C# 14 boundary while preserving your existing C# 15 root project. This mixed-language profile is an explicit compatibility test for your existing setup, not an official SpacetimeDB guarantee. The build script tests the real combined WASM composition and stops on any compiler error.

**Do not pass `-p:LangVersion=15.0` on the command line.** MSBuild treats that as a global property and can override the submodule project's own C# 14 setting. The main root project already declares `LangVersion 15.0`; the referenced submodule project separately declares `LangVersion 14.0`.

Official docs and version references:

- C# submodule requirements: https://spacetimedb.com/docs/submodules/
- SpacetimeDB 2.18.0 release notes: https://github.com/clockworklabs/SpacetimeDB/releases/tag/v2.18.0
- SpacetimeDB 2.17.0 release notes (the installed CLI/runtime in this project): https://spacetimedb.com/changelog/v2.17.0

Use `Build-CSharp15-Compatible.ps1` after installation. It verifies both project language versions, builds the backend WASM with your existing `RiftWorldBackendBuild=true` switch, backs up and regenerates the active bindings from that WASM, verifies the new APIs, and builds Game3D. It does not publish remotely.

## Install (Windows PowerShell 5.1)

Extract the ZIP so `RiftWorld-Plot-Presence-Automation-Submodule-v1` is under your repository root, for example:

`E:\mmorpggo\testbeta1\RiftWorld-Plot-Presence-Automation-Submodule-v1`

Open PowerShell and run the dry-run first:

```powershell
Set-Location "E:\mmorpggo\testbeta1"
Set-ExecutionPolicy -Scope Process Bypass -Force

& ".\RiftWorld-Plot-Presence-Automation-Submodule-v1\Install-RiftWorldPlotPresenceAutomation.ps1" `
  -RepoRoot "E:\mmorpggo\testbeta1" `
  -Game3DRoot "E:\mmorpggo\testbeta1\Ny mappe (49)\samples\Game3D" `
  -SpacetimeDbRoot "E:\Ny mappe (65)\my-spacetime-app\spacetimedb" `
  -DryRun
```

Only after the dry run passes, apply:

```powershell
& ".\RiftWorld-Plot-Presence-Automation-Submodule-v1\Install-RiftWorldPlotPresenceAutomation.ps1" `
  -RepoRoot "E:\mmorpggo\testbeta1" `
  -Game3DRoot "E:\mmorpggo\testbeta1\Ny mappe (49)\samples\Game3D" `
  -SpacetimeDbRoot "E:\Ny mappe (65)\my-spacetime-app\spacetimedb"
```

The installer validates exact patch anchors before writing, creates a timestamped backup under:

`Game3D\Backups\RiftWorldPlotPresenceAutomation\<timestamp>`

It installs the submodule under `spacetimedb\libraries\RiftWorldPlotPresenceAutomation`, adds a normal ProjectReference, adds an assembly-level namespace declaration, adds owner-checked root reducers, wires presence enter/exit into the submodule, and patches the owner UI and command bus additively. It refuses to overwrite unrelated files with the same add-on names.

## Build and generate bindings

### Recommended: verified C# 15-compatible build script

After the installer has completed successfully, run this from Windows PowerShell 5.1:

```powershell
Set-Location "E:\mmorpggo\testbeta1"
& ".\RiftWorld-Plot-Presence-Automation-Submodule-v1\Build-CSharp15-Compatible.ps1"
```

The script verifies that the root backend is `net10.0` / `LangVersion 15.0`, and that the submodule assembly is `net10.0` / `LangVersion 14.0`. It then compiles the WASM using `-p:RiftWorldBackendBuild=true`, makes a timestamped backup of `WorldStreamCSharpBindings`, generates directly from `StdbModule.wasm` (no generator rebuild), verifies the heartbeat, tables and automation reducers, and builds Game3D. It never publishes to Maincloud.

If the mixed C# 15 root + C# 14 submodule build is rejected by the installed SpacetimeDB compiler, stop there. Do not downgrade the main root module. The safe fallback is to keep the automation helper methods in a root-module partial compiled with your current C# 15 toolchain until SpacetimeDB documents and supports C# 15 submodule assemblies.

### Manual build sequence

Use the same backend-mode property that already worked for your current project. Run this from PowerShell 5.1:

```powershell
$ErrorActionPreference = "Stop"
$Backend = "E:\Ny mappe (65)\my-spacetime-app\spacetimedb"
$Game = "E:\mmorpggo\testbeta1\Ny mappe (49)\samples\Game3D"
$Bindings = Join-Path $Game "WorldStreamCSharpBindings"
$Wasm = Join-Path $Backend "bin\Release\net10.0\wasi-wasm\publish\StdbModule.wasm"

Set-Location $Backend

dotnet publish .\StdbModule.csproj `
  -c Release `
  -f net10.0 `
  -r wasi-wasm `
  -p:TargetFramework=net10.0 `
  -p:RiftWorldBackendBuild=true

if ($LASTEXITCODE -ne 0) { throw "Backend WASM build failed." }
if (-not (Test-Path -LiteralPath $Wasm)) { throw "StdbModule.wasm was not produced." }

# SpacetimeDB 2.17.0: generate directly from the compiled module.
# Do not combine --bin-path with --dotnet-version.
spacetime generate --no-config --lang csharp --bin-path $Wasm --out-dir $Bindings
if ($LASTEXITCODE -ne 0) { throw "C# binding generation failed." }

# Verify the new root reducers and namespaced submodule tables.
$Files = Get-ChildItem -LiteralPath $Bindings -Filter "*.cs" -File -Recurse
$Required = @(
  "OwnerUpsertWorldPlotPresenceAutomationRule",
  "OwnerDeleteWorldPlotPresenceAutomationRule",
  "PresenceEvent",
  "AutomationRule",
  "AutomationIntent"
)
foreach ($Name in $Required) {
  $Hits = @($Files | Select-String -SimpleMatch $Name)
  if ($Hits.Count -eq 0) { throw "Generated bindings are missing: $Name" }
  Write-Host "$Name : FOUND"
}

Set-Location $Game
dotnet build .\Game3D.csproj -c Release -f net11.0 -p:SharpTfm=net11.0
if ($LASTEXITCODE -ne 0) { throw "Game3D build failed." }
```

The new generated C# client namespace should expose the public submodule data as:

`connection.Db.PlotPresenceAutomation.PresenceEvent`

`connection.Db.PlotPresenceAutomation.AutomationRule`

`connection.Db.PlotPresenceAutomation.AutomationIntent`

The owner workspace uses those generated accessors on the `AUTOMATION` page.

## Publish

Do not publish until the WASM build, binding verification, and Game3D build all pass. Your CLI 2.17.0 accepts `--delete-data=never` (with the equals sign):

```powershell
Set-Location $Backend
spacetime publish my-spacetime-app-xch90 `
  --server https://maincloud.spacetimedb.com `
  --bin-path $Wasm `
  --delete-data=never `
  --no-config
```

Do not use `--yes=all`. Review any migration or breaking-client prompt. `--delete-data=never` explicitly prevents the CLI from deliberately clearing the module's database data, but a schema migration can still fail if the server rejects an incompatible schema change; do not approve an unexpected destructive prompt.

## Test with two player identities

1. Start the owner client, enter the owned plot and open `F6` → `LIVE VISITORS`. The owner row should say `INSIDE THIS PLOT`.
2. Start a second identity and enter the same plot. The owner should remain pinned and the visitor should appear below.
3. Move the visitor outside the plot bounds. Their row should disappear after the next presence update.
4. Re-enter, press `BLOCK` beside the visitor, then attempt a fresh gate admission with that identity. The server should reject it.
5. Press `UNBLOCK` and verify a subsequent admission can succeed when the other gate policy/monitor rules allow it.
6. Open `F6` → `AUTOMATION`, add an owner-entered or visitor-entered rule, then leave and re-enter to produce a new event. The page should show event history and pending intents.

The current presence reducer refreshes approximately every 2.5 seconds. The root occupant lease is 30 seconds; the UI freshness check is 45 seconds. A block denies future admission; it does not kick or teleport a player who is already inside.

## Privacy note

The existing `WorldPlotGateOccupant` and `WorldPlotGateBlock` tables are public. The submodule keeps `presence_sessions` private to the server, but marks `presence_events`, `automation_rules` and `automation_intents` public so the current all-table client subscription can populate the owner UI. That means connected clients with access to those public tables can read event/rule/intent rows. The UI filters by plot, but UI filtering is not database authorization. Before inviting real users, review whether you want owner-filtered views/row-level access and whether player identities/event history should be visible to every subscriber.

## Rollback

The install backup contains copies of the four modified original files and any pre-existing add-on files. Restore those files from the timestamped backup. Remove the newly created `libraries\RiftWorldPlotPresenceAutomation` folder and the two new root integration files only if this package created them. Do not remove the existing `WorldPlotGatePresence.Module.partial.cs`, `WorldPlotGatePermissions.Module.partial.cs`, generated `WorldStreamCSharpBindings`, or any other RiftWorld integrations.
