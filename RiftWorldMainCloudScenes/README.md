# RiftWorld Maincloud Plot Scenes — additive beta1a package

This package moves complete SharpEngine plot scene JSON into the **existing main RiftWorld SpacetimeDB database**. It does not create another database, replace WorldPlot ownership, replace the existing Gate Monitor, or remove the old World3D / Async IDC implementation.

The target is the existing Maincloud project and database you have been using:

- Server project: `E:\Ny mappe (65)\my-spacetime-app\spacetimedb\StdbModule.csproj`
- Game client: `E:\mmorpggo\testbeta1\Ny mappe (49)\samples\Game3D`
- Engine source: `E:\mmorpggo\testbeta1\Ny mappe (49)\src\SharpEngine.Graphics3D`
- Existing database: `my-spacetime-app-xch90` on `maincloud`

The package is designed against the `beta1a` branch inspected for this work (commit `35c551b`, December 18, 2026). It is **not published to Maincloud by creating this ZIP**. Installation, build, client-binding generation and publishing are separate steps below.

## What changes

### One source of truth for scene content

- A complete plot scene is uploaded as Base64 UTF-8 chunks into private tables in the existing main module.
- A scene revision is committed atomically after every chunk arrives and the full SHA-256 checksum matches.
- When a new plot row appears in the existing `WorldPlotParcel` subscription, Game3D detects its missing cloud revision and automatically uploads the local scene through the same connection. This avoids racing the `CreateWorldPlot` transaction.
- The F6 plot page adds **SAVE CURRENT PLOT SCENE TO MAIN CLOUD**, a safe automatic missing-scene migration, and an explicitly destructive admin **OVERWRITE CLOUD FROM ALL LOCAL PLOT SCENES** action for deliberate bulk replacement.
- The F8 Admin Studio's World3D page gains a Maincloud upload action too.
- The old Async IDC uploader remains in the code and is only enabled when `RIFTWORLD_ENABLE_ASYNC_IDC_SCENE_UPLOAD=1`.

### Private scene geometry, public safe preview

The public layout table contains only:

- Plot/scene ID and world-map cell position.
- Scene width/depth.
- Revision and SHA-256 checksum.
- A server-generated public preview containing the main camera, `Ground`, objects under `WorldPlots/Public`, and physical gate-builder marker objects.

Complete scene chunks, upload sessions, admission tickets and per-player access rows are private tables. A public sender-scoped SpacetimeDB View returns complete chunks only to a player with a valid server-issued plot scene access row. Other clients receive only the safe preview, so a normal `SubscribeToAllTables` subscription does not broadcast every private plot interior.

The view checks the current scene revision, Gate Monitor revision, plot policy stamp, owner/collaborator state and block row. Visitor access requires a short-lived ticket created only by the successful path of the existing legacy Gate Monitor reducer. A separate reducer re-checks the current V2 plot policy before granting the private scene view.

### Same SharpEngine scene API

The package adds a cloud JSON provider to the existing `SceneManager` and changes `WorldStreamer` to consume that provider. Local `Scenes/*.json` files remain as a fallback for plots that have not yet been uploaded and as local editor working copies. Once a cloud layout row exists, the cloud content takes precedence over a stale local file.

The public cloud layout also synchronizes `WorldMap.json` cell positions and dimensions into each Game3D client's local streaming index. The complete geometry remains in Maincloud; `WorldMap.json` is only a local cache/index.

## Install — Windows PowerShell 5.1

1. Extract this ZIP somewhere under the repository, for example:

   `E:\mmorpggo\testbeta1\RiftWorldMainCloudScenes`

2. Run a dry-run first:

```powershell
Set-Location "E:\mmorpggo\testbeta1"
Set-ExecutionPolicy -Scope Process Bypass -Force

& ".\RiftWorldMainCloudScenes\Install\Install-RiftWorldMainCloudScenes.ps1" `
  -RepoRoot "E:\mmorpggo\testbeta1" `
  -Game3DRoot "E:\mmorpggo\testbeta1\Ny mappe (49)\samples\Game3D" `
  -Graphics3DRoot "E:\mmorpggo\testbeta1\Ny mappe (49)\src\SharpEngine.Graphics3D" `
  -SpacetimeDbRoot "E:\Ny mappe (65)\my-spacetime-app\spacetimedb" `
  -ServerProjectPath "E:\Ny mappe (65)\my-spacetime-app\spacetimedb\StdbModule.csproj" `
  -DryRun
```

3. If the dry run passes, repeat without `-DryRun`.

The installer creates timestamped backups under:

`E:\mmorpggo\testbeta1\Backups\RiftWorldMainCloudScenes\<timestamp>`

It refuses to overwrite a different pre-existing additive file and only patches known beta1a source anchors. If one source file differs from the inspected branch, it stops instead of fuzzy-editing or deleting existing code.

4. **Required one-line hook:** open the existing main server source file containing `RequestWorldPlotGateEntry(ReducerContext ctx, string plotId)`. Follow `Patches\LegacyGateApprovalHook.cs.txt`. Insert:

```csharp
RiftWorldCloudRecordLegacyGateApproval(ctx, plotId);
```

Place it after the existing legacy Gate Monitor rules have all passed, on the successful path only. Do not add a duplicate reducer. This hook is necessary because the full legacy reducer body is in your separate local server project rather than in the inspected GitHub branch. The cloud-access reducer fails closed for visitors unless that existing check records the private ticket.

5. **Required access-revocation hooks:** add the helper calls described in `Patches\PermissionRevocationHooks.cs.txt` to the existing owner member/invitation reducers and plot-collaborator reducers. These keep a revoked builder/manager from retaining an active scene lease. The client also rechecks policy and prunes grants roughly every 1.5 seconds, while each private lease expires automatically if a client disconnects.

## Build and publish to your existing Maincloud database

Run the build/generation script first. It compiles the existing `StdbModule.csproj` as a
net10.0 WASI module, generates bindings from that exact fresh WASM into a staging folder,
checks for the new public layout/view/reducer symbols, installs the new binding set with a
backup of the old one, and builds Game3D using the existing net11 target. It does **not**
publish to any database:

```powershell
Set-Location "E:\mmorpggo\testbeta1"
& ".\RiftWorldMainCloudScenes\Build\Build-Generate-And-Test.ps1"
```

After that completes successfully, inspect the fresh WASM and publish only to your existing
Maincloud database. The publish script prints the exact target and requires you to type
`MAIN` before it invokes the CLI:

```powershell
& ".\RiftWorldMainCloudScenes\Build\Publish-To-Maincloud.ps1"
```

The defaults are the existing `my-spacetime-app-xch90` database on `maincloud`. Do not publish
to a new database. If the CLI asks to delete data or perform a destructive migration, cancel
the publish and inspect the migration before proceeding. The script intentionally does not
pass a data-deletion flag.

## First run / migration of existing plot scenes

1. Start the normal Game3D admin/editor client with the same Maincloud identity and database as before.
2. Open F6 → World Plots.
3. Run **CREATE / VERIFY PHYSICAL GATES IN ALL PLOT SCENES** if existing plots still need their physical gate scene objects.
4. The client automatically queues one missing local plot scene at a time for upload when the connected identity is allowed to edit that plot. This safe automatic migration never overwrites an existing Maincloud revision. An administrator can deliberately use **OVERWRITE CLOUD FROM ALL LOCAL PLOT SCENES**, but that force-uploads every local plot file and can replace newer cloud revisions with stale local files. Only use it after confirming every local file is the version you want to publish. For normal editing, open the authorized plot scene and use **SAVE CURRENT PLOT SCENE TO MAIN CLOUD**.
5. Verify a new `RiftWorldCloudPlotSceneLayout` revision appears for each uploaded plot. Only then test the normal player client.
6. Connect with a second player identity. Have the plot owner configure the Gate Monitor and policy as desired. A permitted entrant should wait for the sender-scoped scene chunks to arrive before the existing ScenePortal transition completes.

The upload action queues reducer calls through the existing socket; it does not pretend the transaction committed immediately. The UI status changes to a waiting state and the public layout revision is the confirmation signal.

## Verification checklist

- [ ] Backend build succeeds with the new partial included in the existing `StdbModule.csproj`.
- [ ] Maincloud publish completed without a data reset.
- [ ] Generated `WorldStreamCSharpBindings` includes the new reducer names and `RiftWorldCloudMyPlotSceneChunks` view.
- [ ] Game3D build succeeds for `net11.0`.
- [ ] Upload a small test plot scene; confirm its SHA-256 and layout revision update.
- [ ] Check the public preview contains only ground/public/gate objects, not private plot builds.
- [ ] Check the private scene view is empty for a second player before gate approval.
- [ ] Confirm a denied legacy Gate Monitor rule does not mint an admission ticket and does not expose the private scene.
- [ ] Confirm a permitted visitor gets the full cloud scene after the legacy gate and V2 plot policy both approve.
- [ ] Change the Gate Monitor rule or plot policy and verify the old access row no longer returns chunks.
- [ ] Revoke a builder/manager membership, invitation or collaborator permission with the required revocation helper call, then verify the view stops returning that plot's chunks.
- [ ] Block a visitor and verify the view stops returning that plot's chunks.
- [ ] Edit the same plot with another client and confirm the latest committed revision is used instead of a stale local scene file.

## Operational notes and limitations

- The package code was authored against the beta1a branch and the SpacetimeDB 2.17-era C# API documentation. The build and live Maincloud publish must still be run in your Windows project; this work environment does not have your local .NET/SpacetimeDB project or a .NET SDK, so this ZIP has not been compiled or deployed here.
- The branch does not contain the full legacy `RequestWorldPlotGateEntry` reducer body, so its success-path hook is intentionally a manual, exact one-line integration. Without it, visitors fail closed for cloud scene access; owners/admins/builders can still upload and read scenes to which their server-side role grants access.
- Players can keep a copy of geometry that they were legitimately allowed to download. Server-side revocation prevents future scene-view delivery; it cannot erase data already downloaded or objects already resident in a running client. The Game3D integration clears its cached full-scene JSON when the sender-scoped view stops returning that plot.
- **Migration boundary:** a plot is protected by Maincloud scene access only after its `RiftWorldCloudPlotSceneLayout` row exists and its complete scene revision has been uploaded. Until then, beta1a keeps the original local-scene fallback for compatibility. Do not treat the game as fully Maincloud-only until every plot has a verified cloud layout revision and you have tested with a second identity.
- Local scene files remain useful editor working copies and fallback for scenes not migrated. Cloud-backed plot scenes take precedence when a cloud layout row exists.
- The public preview is deliberately small and sanitized on the server at commit time. Do not put private construction under `WorldPlots/Public` or name private objects with the gate-builder marker.
- The old Async IDC uploader remains in source. To re-enable it for an explicit diagnostic session, set `RIFTWORLD_ENABLE_ASYNC_IDC_SCENE_UPLOAD=1`; otherwise the F6/F8 UI directs scene uploads to the main database.

## Rollback

Use the backup folder printed by the installer:

```powershell
& ".\RiftWorldMainCloudScenes\Install\Undo-RiftWorldMainCloudScenes.ps1" `
  -BackupFolder "E:\mmorpggo\testbeta1\Backups\RiftWorldMainCloudScenes\<timestamp>"
```

Rollback restores patched source files and removes only the two package-created source files bearing the package marker. It does not delete cloud rows. If you need to stop serving cloud scenes, first restore the client/engine sources and then handle database-table removal separately; do not delete scene data as part of a code rollback.

## Technical references

- [SpacetimeDB C# views](https://spacetimedb.com/docs/functions/views/) — sender-scoped `ViewContext`, indexed lookups and subscribable views.
- [SpacetimeDB table access permissions](https://spacetimedb.com/docs/tables/access-permissions/) — public/private table visibility.
- [SpacetimeDB CLI generate](https://spacetimedb.com/docs/cli-reference/) — C# client binding generation.
