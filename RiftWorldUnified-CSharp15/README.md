# RiftWorld Unified C# 15 Core

This is an additive, schema-neutral application layer for the RiftWorld systems. It
provides one C# 15 union command envelope and one authoritative set of plot purchase,
gate, collaborator, and plot-object rules. The core targets both `net10.0` and `net11.0`:

- `net10.0` is intended for the current SpacetimeDB module target. It uses the C# 15
  union polyfill because the backend target may not have the .NET 11 runtime contract.
- `net11.0` is intended for Game3D.

## Important wire-protocol boundary

A C# union is an in-process application contract, not a new SpacetimeDB wire type. The
Game3D command bus and backend reducers should map their existing typed reducer calls to
this union. Keep existing reducer names, generated bindings, `NetClient` connection,
ScenePortal admission bridge, owner/admin UI, and HUD. Do not add a second connection.

## Install

Extract the ZIP somewhere outside `E:\mmorpggo\testbeta1` (for example, your Desktop), then open PowerShell and run:

```powershell
Set-ExecutionPolicy -Scope Process Bypass -Force
.\RiftWorldUnified-CSharp15\tools\Install-RiftWorldUnified.ps1 `
  -RepoRoot 'E:\mmorpggo\testbeta1' `
  -BackendRoot 'E:\Ny mappe (65)\my-spacetime-app\spacetimedb'
```

The installer copies the package to a new folder and adds project references to the
existing Game3D and backend projects. It backs up both project files first, refuses to
overwrite an existing install folder, and does not modify existing `.cs` source files.

## Build and smoke test

From the extracted package folder:

```powershell
dotnet run --project .\tests\RiftWorld.Unified.SmokeTests\RiftWorld.Unified.SmokeTests.csproj -c Release
```

Then build the two existing projects:

```powershell
dotnet build 'E:\mmorpggo\testbeta1\Ny mappe (49)\samples\Game3D\Game3D.csproj' -c Release -p:SharpTfm=net11.0
dotnet build 'E:\Ny mappe (65)\my-spacetime-app\spacetimedb\StdbModule.csproj' -c Release
```

Do not publish the maincloud database yet. The included `InMemoryRiftWorldStore` is for
smoke tests only. The production `IRiftWorldStore` adapter must map to the exact existing
SpacetimeDB table accessors and derive identity/admin status from `ReducerContext`. See
`BackendIntegration/README.md`.

## Included authoritative rules

- Purchase debits gold and assigns ownership in the same transaction.
- Duplicate operation IDs are ignored per authenticated player.
- Plot owner and server administrator always bypass gate admission rules.
- Collaborators can receive explicit Enter, Build, and Manage permissions.
- Build implies entry; Manage implies build and entry.
- Gate deny rules take precedence over allow rules.
- Supported gate subjects: `identity`, `item`, `class`, `level`.
- Only owner/admin can invite, change, or remove collaborators.
- Only owner, manager, or server administrator can configure gate rules.
- Plot objects are validated and protected by server-side Build permission.

This package is the complete shared C# 15 core and test harness. It is not a claim that
those rules are already connected to the live database: the actual backend row mapper and
Game3D bus adapter must be integrated against the current local source. Those sources were
not included in the uploaded PowerShell log, so their concrete API names were deliberately
not guessed.
