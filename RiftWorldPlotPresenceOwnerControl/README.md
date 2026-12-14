# RiftWorld Plot Presence + Owner Control

Additive feature for the existing RiftWorld `beta1a` branch. It connects the existing `WorldStream.WorldPlayer` live position records to the existing plot gate/owner UI.

## What it adds

- A server-side `WorldPlotGateOccupant` table showing which identities are currently inside an owned plot.
- A per-player heartbeat reducer that reads the caller's own `WorldStream.WorldPlayer` row. The client cannot submit another player's identity or position to the presence reducer.
- Scene + XYZ bounds matching against the existing `WorldPlotParcel` rows.
- A 30-second presence lease so disconnected/crashed clients are removed automatically.
- An owner/manager panel inside the existing **World Plot Access & Roles** section showing player name, shortened identity and position.
- Per-plot **Block future entry** and **Unblock** actions. The existing gate access evaluator rejects blocked identities.
- Gate audit entries when a player is blocked or unblocked.

It reuses the existing NetClient connection, RiftWorldCommandBus, permission engine, WorldStream player presence and Game3D UI. It does not create a second connection or replace any existing integration.

## Prerequisites

1. The `RiftWorldPlotGatePermissionEngine` package must already be installed. In the backend project directory, `WorldPlotGatePermissions.Module.partial.cs` must exist.
2. The main SpacetimeDB module must include the existing `WorldStream.WorldPlayer` table and be deployed with its current all-table subscription schema.
3. The current Game3D files must include `RiftWorldCommandBus.cs`, `RiftWorldPlotPermissionGateAdmissionBridge.cs` and `WorldPlotGatePermissionAdmin.cs`.
4. The server SDK project should use normal SDK default compile items so the new `.cs` partial beside `StdbModule.csproj` is compiled.

## Install (Windows PowerShell 5.1)

Extract the ZIP so `RiftWorldPlotPresenceOwnerControl` sits under your repository root. Open PowerShell:

```powershell
Set-Location "E:\mmorpggo\testbeta1"
Set-ExecutionPolicy -Scope Process Bypass -Force

# First, validate every patch anchor. No files are changed.
& ".\RiftWorldPlotPresenceOwnerControl\Install-RiftWorldPlotPresenceOwnerControl.ps1" `
  -RepoRoot "E:\mmorpggo\testbeta1" `
  -Game3DRoot "E:\mmorpggo\testbeta1\Ny mappe (49)\samples\Game3D" `
  -SpacetimeDbRoot "E:\Ny mappe (65)\my-spacetime-app\spacetimedb" `
  -ServerProjectPath "E:\Ny mappe (65)\my-spacetime-app\spacetimedb\StdbModule.csproj" `
  -DryRun

# Apply only after the dry run passes.
& ".\RiftWorldPlotPresenceOwnerControl\Install-RiftWorldPlotPresenceOwnerControl.ps1" `
  -RepoRoot "E:\mmorpggo\testbeta1" `
  -Game3DRoot "E:\mmorpggo\testbeta1\Ny mappe (49)\samples\Game3D" `
  -SpacetimeDbRoot "E:\Ny mappe (65)\my-spacetime-app\spacetimedb" `
  -ServerProjectPath "E:\Ny mappe (65)\my-spacetime-app\spacetimedb\StdbModule.csproj"
```

If the real main module project is elsewhere, set `-ServerProjectPath` to that project's `StdbModule.csproj`. The installer refuses ambiguous/missing paths and refuses to overwrite a different file with the same new server-partial name.

The installer creates timestamped backups in `_RiftWorldPlotPresenceBackups`. External backend files are mirrored under that backup folder's `_external` path. It checks exact source anchors, is marker-idempotent, and rolls back original source files if a write fails. It does not publish a database or replace generated bindings.

## Build and deploy safely

1. Build the existing main `StdbModule.csproj` using the SDK/target settings already used by your backend. Resolve any module compile errors before proceeding.
2. Publish to a dedicated **test database**, not Maincloud production.
3. Regenerate the existing C# client bindings into the same `WorldStreamCSharpBindings` folder used by Game3D. The new reducers and public tables are `RefreshMyWorldPlotGatePresence`, `OwnerBlockWorldPlotGatePlayer`, `OwnerUnblockWorldPlotGatePlayer`, `WorldPlotGateOccupant` and `WorldPlotGateBlock`.
4. Keep the existing `module_bindings` and legacy folders untouched; do not generate into the excluded legacy directory.
5. Build Game3D with the existing target, for example:

   ```powershell
   dotnet build ".\Ny mappe (49)\samples\Game3D\Game3D.csproj" -c Release -p:SharpTfm=net11.0
   ```

6. Use two test identities. Enter an owned plot with the second identity and confirm that the owner sees the player in **PLAYERS CURRENTLY INSIDE**. Walk out and confirm the row disappears. Disconnect a test client and confirm its row expires. Block the second identity, try re-entering, then unblock and verify entry is possible again.

## Behaviour and limits

- A presence row is refreshed every 2.5 seconds while Game3D is connected. The owner UI considers rows current for 12 seconds; the server removes rows after a 30-second lease expires.
- A player is shown when the latest `WorldStream.WorldPlayer` row has a fresh timestamp, the scene matches an owned `WorldPlotParcel.SceneId`, and X/Y/Z are within the parcel bounds (inclusive).
- Blocking **prevents future admission**. It does not teleport or instantly eject a player who is already inside. A verified server-side movement/teleport reducer would be required for a true kick.
- The block check is inside `WorldPlotGateEvaluateAccess` and is also checked at the start of `RequireWorldPlotGatePermission`, before the legacy no-policy early return. It therefore affects admission and any existing build/use/storage write reducers that already call that helper.
- The WorldStream position record is read from the database on the server, but its precision still depends on the existing movement reducer's validation. This package does not invent server-side movement validation.
- Both new tables are `Public = true` to work with the existing all-table client subscription. Connected subscribers can inspect occupant and block rows; owner-only UI filtering does not make the underlying table private. Review that privacy choice before using real identities.
- Existing public policy, member roles, invitations, Gate Monitor rules, C# 15 command union, WorldStreamer scenes, Admin Studio, Async IDC and other integrations are preserved.

## Rollback

The installer saves every changed source file before patching it. To roll back, restore the matching files from the timestamped `_RiftWorldPlotPresenceBackups\<timestamp>` folder and remove `WorldPlotGatePresence.Module.partial.cs` only if it was created by this install. Do not remove the existing `WorldPlotGatePermissions.Module.partial.cs` or any prior integration files. If the new schema has already been deployed to a test database, leave its data alone until you deliberately decide to clean up that test database.
