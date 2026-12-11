# RiftWorld single-connection integration

Target repository: `espenzetto-glitch/testbeta1`, branch `beta1a`.

This is an **additive source integration bundle**, not a database deployment. It changes Game3D so `NetClient` owns the only SpacetimeDB `DbConnection`; the existing admin runtime, WorldPlots command routes, gate monitor, town economy, Async IDC, World3D and DiskShape consumers attach to that connection. It also routes the two server extension unions present in this repository through one C# 15 server union.

## What it preserves

- Existing player reducers and generated bindings.
- Existing admin reducers, `RiftWorldAdminSession` authorization and admin runtime.
- Existing `RiftWorldCommand` C# 15 client union and WorldPlot command bridge.
- Existing town-economy and Admin Studio reducers and their own domain unions.
- Existing per-profile player tokens. No token files are deleted.
- Existing DiskShape file/DB integration; its default location is now portable.

## Connection and identity behaviour

`NetClient` owns the only socket and runs the only `DbConnection.FrameTick()` call. `RiftWorldAdminGameHost` becomes an attachment to the exact same `DbConnection` and only pumps its admin runtime. `RiftWorldConnectionHub` coordinates attach, subscription-ready, reconnect, gate callbacks, DiskShape and disposal.

For the `default` profile, the token path is the existing `RIFTWORLD_ADMIN_TOKEN_PATH`, or `%LOCALAPPDATA%\RiftWorld\spacetime-client-token.txt` when that variable is absent. This preserves the identity previously used by the admin host. If that file is missing, the old `game-client-default.token` is used as a compatibility fallback. Non-default profiles keep their existing `game-client-{profile}.token` files under `%APPDATA%\RiftWorld`.

Set `RIFTWORLD_TOKEN_PATH` to explicitly select one token file for a deployment. Set `RIFTWORLD_DISKSHAPE_PATH` to override the portable default `%LOCALAPPDATA%\RiftWorld\DiskShapeJson`.

## Applying

Run `Apply-RiftWorldSingleConnection.ps1` from the repository root, or pass `-RepoRoot`. The script first creates timestamped copies under `_RiftWorldSingleConnectionBackups`, then verifies each exact source anchor before changing it. It refuses to continue on a source mismatch.

After applying, build Game3D:

```powershell
dotnet build ".\Ny mappe (49)\samples\Game3D\Game3D.csproj" -c Release -p:SharpTfm=net11.0
```

Do not publish the live database as part of this change. The repository contains the Admin Studio and Town Economy server partials, but not the complete deployed main SpacetimeDB module project. To compile the new `RiftWorldServerCommand.cs`, include it in the same main module compilation as both existing server partials, then build and inspect the module before any deployment.

## Gate response assumption that must be checked

The existing generated callback exposes the reducer transaction status (`committed` / `failed`). This bridge treats a committed `RequestWorldPlotGateEntry` reducer as approval and a failed reducer as denial. That is correct only if the live server reducer throws/rejects when the admission rules deny access. If the live server commits a separate allow/deny result row instead, the bridge must read that authoritative row and use its approval field rather than treating transaction commitment as approval. Verify this against the deployed backend before releasing the gate flow.

## Scope and remaining work

This integrates the existing client command union and the two server extension unions found in this repository. It does **not** replace the active legacy WorldPlot dispatcher with the newer `WorldPlotHost`; that migration needs the missing live main-module source and completed store methods. Existing WorldPlot runtime remains in place and is not removed.
