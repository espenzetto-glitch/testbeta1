# RiftWorld Admin Studio — Async IDC integration

This is an **additive** package for the `beta1a` RiftWorld / SharpEngine branch. It adds a play-mode Admin Studio page to the existing movable/resizable F8 HUD and a small server-side manifest module that stores module metadata in the existing SpacetimeDB database.

It deliberately reuses:

- `RiftWorldAdminGameHost` and its existing shared administrator `DbConnection` / `SubscribeToAllTables` subscription.
- `RiftWorldCommandBus` and its existing C# 15 `RiftWorldCommand` union.
- `RiftWorldAsyncIdcClient.Publish` and the existing Async IDC outbox/receiver configuration. The generic outbox/failure rows remain server-private in the current generated client schema.
- The existing WorldPlot, Gate Monitor, Town Economy, WorldStream, DiskShape, and World3D scene-sync integrations.
- The existing `RiftWorldAdminHud` frame, GUI input, F8 visibility, window movement, resizing, and layout persistence.

It does **not** create a second database connection, replace an existing command bus, create another plot system, hand-edit generated bindings, or execute remotely supplied code.

## What appears in play mode

Open the existing Admin HUD with **F8**, then choose **Admin Studio** in the left navigation. It exposes the following views:

- Overview and live service counters
- Players
- World Rules
- Abilities
- World Plots
- Gate System
- Town Economy / auction service controls
- WorldStream
- DiskShape
- World3D Cloud scene upload
- Async IDC event publishing and public World3D upload-session status
- Activity log
- Module Manager

The server manifest controls title, description, view selection, ordering, and enabled state. A `ViewId` is resolved only against a compiled local allow-list. A row in SpacetimeDB cannot download or execute C#, JavaScript, an assembly, or an arbitrary remote UI component. A custom manifest entry can select one of the locally installed views; a view that has no local renderer is shown as not installed.

## Install

Extract the package beside the repository's `Ny mappe (49)` folder, then run PowerShell 5.1:

```powershell
Set-Location "E:\mmorpggo\testbeta1"
Set-ExecutionPolicy -Scope Process Bypass -Force
& ".\RiftWorldAdminStudioAsyncIDC\Install\Install-RiftWorldAdminStudioAsyncIDC.ps1" `
  -SpacetimeDbRoot "E:\Ny mappe (65)\my-spacetime-app\spacetimedb" `
  -Game3DRoot "E:\mmorpggo\testbeta1\Ny mappe (49)\samples\Game3D"
```

Adjust `-Game3DRoot` to the actual checkout path. The installer checks for the existing RiftWorld module and `WorldPlotAdmin` table before copying the new server partial.

### Installer safety

The installer is designed to be repeatable. It:

1. Adds two new source files.
2. Backs up each existing source file before applying a unique, exact-anchor patch.
3. Adds three Admin Studio commands to the existing C# 15 union and routes them through `WithAdmin` / `InvokeGeneratedReducer`.
4. Adds one new `Admin Studio` page to the existing runtime HUD.
5. Exposes the existing World3D scene uploader through a public wrapper; its current serialization, chunking, and Async IDC delivery implementation is reused.

It refuses to overwrite an unrelated file or patch an unexpected source layout. It does not remove, rename, replace, or delete previous integration code or generated bindings.

## Build and publish order

The package installer intentionally does **not** publish anything to Maincloud.

1. Build the existing SpacetimeDB module with `RiftWorldAdminStudio.Module.partial.cs` included. The partial depends on the already-existing `Module.WorldPlotAdmin` table and the `WorldPlotAdmin.Identity` admin identity list.
2. Publish the module to the intended database only after reviewing a successful build and confirming the target database.
3. Regenerate the existing C# client bindings into the same `WorldStreamCSharpBindings` folder used by `Game3D`. Use the repository's established `spacetime generate` command and output options; do not generate into `module_bindings` or another duplicate folder.
4. Build the existing `Game3D.csproj` with the repository's .NET 11 / C# 15 settings.
5. Run the game/player build, press F8, and open Admin Studio.

The three new client calls use the same reflection-based generated-reducer invocation approach already used by the existing Gate and World3D integration. They become available once the active C# generated bindings have been regenerated from the published schema.

## Scope of this first runtime pass

The new F8 page puts the systems into one in-game navigation surface and provides runtime controls for world rules, abilities, gate policy, Town Economy service actions, World3D scene upload and Async IDC publishing. Players, plots, WorldStream, DiskShape and activity are surfaced as live data views. The full legacy WorldPlot object-placement editor and DiskShape JSON CRUD editor still remain available in the existing editor workspace; their editor-only `PanelBuilder` forms have not been silently replaced with incomplete versions. The separate F6 Town Auction player HUD also remains intact.

## Security and operational notes

- All manifest writes are sent through the shared admin connection and are independently checked against the existing server-side `WorldPlotAdmin` table.
- Gate edits continue to use the existing Gate reducers and command bus. **The physical SharpEngine gate collision/entry trigger is not added by this package.** The Gate page states this explicitly; the server-side admission reducer should still be called by an authoritative entry/transition path before treating the gate as enforcement.
- A command being queued is not the same as a confirmed server commit. The status text makes this distinction; confirm the subscribed table state or reducer result.
- `admin.studio.snapshot` and `admin.studio.module.*` use the already-installed Async IDC event publisher. Generic outbox/failure rows are private in the current client schema, so confirm final delivery through the existing receiver/private document rather than relying on a client-side count. Events will only be delivered when the existing Async IDC target and receiver are correctly configured.
- No database rows are seeded automatically. Built-in views appear locally even when the manifest table is empty; administrators can save manifest entries from Module Manager.

## Files added

- `Server/RiftWorldAdminStudio.Module.partial.cs` — additive SpacetimeDB manifest table and admin-authorized reducers.
- `Source/RiftWorldAdminStudioRuntime.cs` — SharpEngine in-play-mode module renderer.
- `Install/Install-RiftWorldAdminStudioAsyncIDC.ps1` — guarded additive installer.
