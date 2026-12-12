# RiftWorld World Plot Gate Permission Engine

Additive access control for the existing RiftWorld WorldStreamer plots and ScenePortal gate flow. Prepared against `espenzetto-glitch/testbeta1` branch `beta1a`, inspected commit `420980c5f0e08ec00f014623a9e46a501675b3b1`.

## What this package adds

- A per-plot access policy: `public`, `members`, `invite-only`, or `private`.
- A minimum player-level requirement.
- Per-plot member roles: `visitor`, `builder`, and `manager`.
- Identity-based invitations with a configurable expiry (1 minute to 7 days).
- Visitor policy flags for building, using crafting/service stations, and opening storage.
- A public, short-lived admission-result row with an explicit `Approved` boolean and reason.
- A gate audit table containing allow/deny decisions.
- An owner-facing editor appended to the existing Gate Monitor panel.
- A ScenePortal bridge that requires both the existing Gate Monitor reducer and the new explicit plot-policy result to approve entry.

The package reuses `NetClient`, the shared `RiftWorldConnectionHub`, the existing client `RiftWorldCommand` union, `RiftWorldCommandBus`, `WorldPlotParcel`, and `WorldPlotAdmin`. It does not create a new connection, database, plot system, or authentication path. The old `RiftWorldGateAdmissionBridge.cs` remains in place; the connection hub is patched to instantiate the new bridge instead.

## Install with PowerShell 5.1

Extract the ZIP so the `RiftWorldPlotGatePermissionEngine` folder sits directly inside the repository root. For the paths in the current checkout:

```powershell
Set-Location "E:\mmorpggo\testbeta1"
Set-ExecutionPolicy -Scope Process Bypass -Force

# Validate the patch anchors first. This makes no changes.
& ".\RiftWorldPlotGatePermissionEngine\Install-RiftWorldPlotGatePermissionEngine.ps1" `
  -RepoRoot "E:\mmorpggo\testbeta1" `
  -Game3DRoot "E:\mmorpggo\testbeta1\Ny mappe (49)\samples\Game3D" `
  -SpacetimeDbRoot "E:\Ny mappe (65)\my-spacetime-app\spacetimedb" `
  -DryRun

# Apply after the dry run reports that all exact anchors were found.
& ".\RiftWorldPlotGatePermissionEngine\Install-RiftWorldPlotGatePermissionEngine.ps1" `
  -RepoRoot "E:\mmorpggo\testbeta1" `
  -Game3DRoot "E:\mmorpggo\testbeta1\Ny mappe (49)\samples\Game3D" `
  -SpacetimeDbRoot "E:\Ny mappe (65)\my-spacetime-app\spacetimedb"
```

If your SpacetimeDB project is not directly at the root of `SpacetimeDbRoot`, and more than one `StdbModule.csproj` is found, specify `-ServerProjectPath "E:\Ny mappe (65)\my-spacetime-app\spacetimedb\StdbModule.csproj"` to select the main module.

If `RIFTWORLD_SPACETIMEDB_ROOT` is set, the installer uses it when `-SpacetimeDbRoot` is omitted. It prefers a `StdbModule.csproj` directly inside that folder. If it must search recursively, it proceeds only when exactly one project is found; when there are several, pass `-ServerProjectPath` with the main module project to avoid modifying the wrong database module. The new server partial is placed beside that project file, where an SDK-style project with default compile items should include it.

The installer creates timestamped backups under `_RiftWorldGatePermissionBackups`, including a separate `_external` subtree when your SpacetimeDB project lives outside the engine repository. It uses exact, unique source anchors, refuses to overwrite different existing additive files, and attempts to restore patched files if an installation step fails. Re-running it is intended to be idempotent.

`-SkipServer` is only for a temporary client-source preview. Without the server partial and regenerated schema, the new reducers and tables do not exist and the gate feature will not work.

## Build and schema sequence

The installer does not publish a database, alter Maincloud, regenerate generated bindings, or deploy anything.

1. Build the existing `StdbModule.csproj` with the new server partial included. Fix any compile/API mismatch before deployment.
2. Publish to a dedicated test database first. Do not publish to the live database as part of installation.
3. Regenerate the existing C# client bindings into the same `WorldStreamCSharpBindings` location already used by Game3D. Do not generate into the excluded legacy `module_bindings` directory.
4. Build Game3D using the project's existing settings, for example:

   ```powershell
   dotnet build ".\Ny mappe (49)\samples\Game3D\Game3D.csproj" -c Release -p:SharpTfm=net11.0
   ```

5. Run the game, open the existing Gate Monitor for a plot you own, and configure the new **World Plot Access & Roles** section.

The new client calls use the existing reflection-based generated reducer invocation method, so Game3D source does not directly reference the new generated row structs. The new tables still need to be present in the generated schema/client cache for the panel and admission bridge to read them.

## Policy behaviour

| Mode | Admission |
|---|---|
| `public` | Any registered player character can enter (subject to the existing Gate Monitor rules and minimum level). |
| `members` | Only explicitly listed members can enter. |
| `invite-only` | Explicit members and players with an active invitation can enter. |
| `private` | Plot owner, managers, and RiftWorld administrators can enter. |

The owner and RiftWorld administrators bypass the plot access mode and minimum-level check. Assigned `manager` members and active `manager` invitations can manage the new plot-access policy, members and invitations. Manager access is accepted in every access mode, including `members`; managers cannot grant or invite other managers, and only the plot owner or a RiftWorld administrator can issue manager access. Managers see the new permission editor only; the legacy Gate Monitor rule editor remains visible only to the plot owner or a RiftWorld administrator, because its existing server reducers have not been extended to this new manager role. If the `PlayerCharacter` row does not expose a `Level`, `PlayerLevel` or `CharacterLevel` field, requirements above level 1 fail closed with an explanatory result; verify the field against the deployed module schema before enabling level restrictions. Roles are `visitor`, `builder`, or `manager`.

| Role | Building | Stations | Storage | Policy management |
|---|---|---|---|---|
| Visitor | Owner toggle | Owner toggle | Owner toggle | No |
| Builder | Allowed | Allowed | Denied | No |
| Manager | Allowed | Allowed | Allowed | Yes |

Owners and RiftWorld administrators retain all plot permissions. These permissions are enforced for gameplay actions only where the existing server mutation reducers call `RequireWorldPlotGatePermission` as described below.

No saved policy means existing plots stay open under the new policy layer. The old Gate Monitor continues to run alongside the new policy reducer. The new bridge waits for its legacy reducer callback **and** a row in `WorldPlotGateAdmissionResult`; it never treats a reducer's `committed` status alone as sufficient permission.

The legacy callback currently exposes only the old reducer transaction status. Its rules are treated as passed when that reducer commits and denied when it fails. Verify that the deployed `RequestWorldPlotGateEntry` reducer fails/rejects on a denied item/key/rule decision. If your live reducer instead commits a separate allow/deny row, the bridge must be extended to read that legacy result row too; do not ship until this behaviour is confirmed.

## Data visibility

The `WorldPlotGateMember`, `WorldPlotGateInvitation`, `WorldPlotGateAdmissionResult`, and `WorldPlotGateAudit` tables are currently declared `Public = true` so the existing all-table Game3D subscription can render the management and admission UI without a second connection. This means connected clients can see member identities, invitation targets, short-lived admission decisions and recent audit entries. The audit is pruned to the latest 200 entries per plot and 30 days. Review that visibility model before using the feature with real player identities; a later private-table/owner-view design would be needed to hide this metadata from other subscribers.

## Important action-enforcement boundary

The policy fields for visitor building, station use, and storage access are persisted and the server module exposes this enforcement helper:

```csharp
RequireWorldPlotGatePermission(ctx, plotId, "build");
RequireWorldPlotGatePermission(ctx, plotId, "use");
RequireWorldPlotGatePermission(ctx, plotId, "storage");
```

Those calls must be placed inside the existing server reducers that actually perform those writes/actions. A separate UI toggle or a client-side check is not a security boundary. These new policy tables are public in this initial package, so connected clients can inspect member and invitation rows; see the Data visibility note above. The current beta1a repository contains the Game3D/editor integrations but not the complete main WorldPlot server operation source, so this installer deliberately does not guess at or rewrite those reducers. Until the helper is wired into each relevant write reducer, treat those three action flags as configuration data rather than fully enforced permissions.

`friends` and `guild` access modes are not included in this first package because the branch's exposed schema does not provide a verified friend/social membership or guild membership source. `members` and invitations are implemented without inventing those integrations.

## Test plan

Use two test accounts and a non-production database.

1. Create/own a test plot. Save `public`, minimum level `1`, visitor build/use/storage disabled. A registered second player should be able to enter, but existing server-side action reducers should reject restricted actions only after the helper has been wired into them.
2. Change the mode to `private`. The second player should be denied; the owner and an authorized RiftWorld administrator should be allowed.
3. Change to `members`, add the second identity as `visitor`, and confirm entry succeeds. Change to `builder` and confirm the server helper permits `build` but not `storage`.
4. Change to `invite-only`, remove the member, create an invitation for the second player's exact SpacetimeDB identity, and confirm entry succeeds while the invitation is active. Revoke it and confirm entry is denied.
5. Add an existing Gate Monitor item/key restriction. Confirm the new bridge still requires that older reducer to approve as well as the new policy result.
6. Confirm expired/revoked invitations fail and the `WorldPlotGateAudit` table records the result.

Do not use the package on the live database until the backend build, generated bindings, Game3D build, and two-account admission tests all pass.
