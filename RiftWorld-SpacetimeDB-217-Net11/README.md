# RiftWorld – SpacetimeDB 2.17.0 / .NET 11 experimental compatibility kit

**Target: SpacetimeDB v2.17.0 only.** This kit is not for v2.18 and does not modify the globally installed `spacetime` CLI. It prepares an isolated v2.17.0 source checkout, adds a separate .NET 11 C# module path, builds local preview runtime packages, builds a patched CLI, and adds a small C# 15 union probe to the RiftWorld module.

## Important: experimental and not yet proven

SpacetimeDB v2.17.0 officially supports C# module builds on .NET 8 and .NET 10. Its CLI, runtime package assets, and NativeAOT-LLVM targets are hard-coded for those frameworks. This kit adds the missing `.NET 11 / net11.0` build plumbing, but it cannot manufacture a compatible LLVM compiler package or prove a WASM ABI by editing source alone.

**The first gate is `Test-Net11LlvmPackages.ps1`.** It checks whether both .NET 11 NativeAOT-LLVM packages can be restored from Microsoft's `dotnet-experimental` NuGet feed. If either package is unavailable, stop. Do not bypass the check, reuse the .NET 10 compiler package for `net11.0`, or publish a module that was not built and tested on a local SpacetimeDB 2.17 host.

A regular Microsoft `Microsoft.DotNet.ILCompiler` 11.0.0 package is published on NuGet, but SpacetimeDB v2.17's WASM integration references the separate `Microsoft.DotNet.ILCompiler.LLVM` fork and its matching `runtime.*` package. They are not interchangeable. The preflight intentionally checks those exact `.LLVM` package IDs. Even a successful restore does not prove NativeAOT linking or host ABI compatibility; the actual WASM build and local-host smoke test are still required. See [Microsoft ILCompiler 11.0.0](https://www.nuget.org/packages/Microsoft.DotNet.ILCompiler/11.0.0) and the [SpacetimeDB .NET 11/WASI discussion](https://github.com/clockworklabs/SpacetimeDB/issues/4514).

The kit deliberately preserves SpacetimeDB v2.17's host ABI imports as `spacetime_10.0` through `spacetime_10.6`. Those are SpacetimeDB host ABI namespaces, not .NET target framework numbers. They must not be renamed to `spacetime_11.*` without a corresponding host/runtime ABI change.

The module's pre-existing `Microsoft.Net.Compilers.Toolset` reference is left untouched. The added `RiftWorldNet11CSharp15UnionProbe` is the real language-compiler test: it must compile as part of the net11 WASM build. If that compiler reports unsupported union syntax, stop and diagnose that compiler package separately rather than weakening/removing the union code.

## What the code patches

- `crates/cli/src/common_args.rs`: accepts `--dotnet-version 11`.
- `crates/cli/src/tasks/csharp.rs`: adds a `net11.0` NativeAOT-LLVM build path and output detection.
- `crates/cli/src/subcommands/init.rs`: scaffolds `net11.0` projects and pins their SDK to `11.0.100`.
- `crates/bindings-csharp/Runtime/Runtime.csproj`: builds and packages the net11 runtime assembly.
- `crates/bindings-csharp/Runtime/build/SpacetimeDB.Runtime.targets`: configures net11 AOT and WASI SDK selection while retaining the v2.17 host ABI.
- `crates/bindings-csharp/BSATN.Runtime/BSATN.Runtime.csproj`: adds the net11 target.
- `modules/Directory.Build.props` and the basic C# template: adds LLVM 11 package references for net11 WASM builds.
- RiftWorld module: targets `net11.0`, uses local preview packages, and adds `RiftWorldNet11/Net11UnionProbe.Module.cs`. Existing reducers and tables are not replaced.

## Prerequisites

- Windows x64 and Windows PowerShell 5.1.
- .NET SDK `11.0.100` installed.
- Git, Rust/Cargo, and the existing SpacetimeDB `2.17.0` installation.
- Access to NuGet.org and Microsoft's `dotnet-experimental` feed.
- The existing RiftWorld v2.17.0 module source.

## Recommended installation order

Extract the ZIP somewhere convenient, for example under `E:\mmorpggo\testbeta1`. The examples below use:

```powershell
$Kit = "E:\mmorpggo\testbeta1\RiftWorld-SpacetimeDB-217-Net11"
```

### 1. Obtain a separate SpacetimeDB v2.17.0 source checkout

```powershell
Set-ExecutionPolicy -Scope Process Bypass -Force
& "$Kit\scripts\Get-SpacetimeDB217Source.ps1" `
  -Destination "E:\SpacetimeDB-source-v2.17.0"
```

This is a separate source tree. It does not overwrite your installed CLI or your module directory.

### 2. Test availability of the .NET 11 LLVM packages

Run this from the RiftWorld server directory, where `dotnet --version` reports `11.0.100`:

```powershell
Set-Location "E:\Ny mappe (65)\my-spacetime-app\spacetimedb"
& "$Kit\scripts\Test-Net11LlvmPackages.ps1"
```

**If it reports `NOT AVAILABLE`, stop here.** The current source patch depends on the .NET 11 versions of `Microsoft.DotNet.ILCompiler.LLVM` and the matching `runtime.*` package. The kit intentionally refuses to fake compatibility by substituting the .NET 10 compiler.

### 3. Apply the patch to the isolated v2.17.0 source checkout

```powershell
& "$Kit\scripts\Apply-SpacetimeDB217-Net11Patch.ps1" `
  -SpacetimeDBSourceRoot "E:\SpacetimeDB-source-v2.17.0"
```

First run it with `-DryRun` to validate all source anchors without changing files; then run it again without `-DryRun` to apply. The script checks the exact Git tag and every expected source anchor before writing. It creates timestamped backups first. It does not touch your active backend project or Game3D.

### 4. Build the local preview runtime packages and patched CLI

Run from the RiftWorld server directory so the shell selects SDK 11:

```powershell
& "$Kit\scripts\Build-SpacetimeDB217-Net11.ps1" `
  -SpacetimeDBSourceRoot "E:\SpacetimeDB-source-v2.17.0" `
  -LocalNuGetFeed "E:\SpacetimeDB-Net11-local-feed"
```

This builds:

- `SpacetimeDB.BSATN.Runtime 2.17.0-net11.0-preview.1`
- `SpacetimeDB.Runtime 2.17.0-net11.0-preview.1`
- `target\release\spacetimedb-cli.exe` from the patched v2.17.0 source.

The script temporarily changes only the isolated source checkout's `global.json` while packing net11 assemblies, and restores the original v2.17 SDK pin in a `finally` block.

### 5. Configure RiftWorld for the preview runtime

```powershell
& "$Kit\scripts\Configure-RiftWorld-Net11.ps1" `
  -ServerRoot "E:\Ny mappe (65)\my-spacetime-app\spacetimedb" `
  -LocalNuGetFeed "E:\SpacetimeDB-Net11-local-feed"
```

This step backs up `StdbModule.csproj` and `NuGet.Config`, changes the target to `net11.0`, sets `LangVersion` to `15.0` if not already set, adds the local preview package source, updates the LLVM package versions, and adds one small union smoke-test reducer. It preserves the other reducers, tables, project references, C# compiler package references, and integration source files.

### 6. Check configuration, then build the module with the patched CLI

```powershell
& "$Kit\scripts\Test-RiftWorldNet11Readiness.ps1" `
  -ServerRoot "E:\Ny mappe (65)\my-spacetime-app\spacetimedb" `
  -SpacetimeDBSourceRoot "E:\SpacetimeDB-source-v2.17.0" `
  -LocalNuGetFeed "E:\SpacetimeDB-Net11-local-feed"

Set-Location "E:\Ny mappe (65)\my-spacetime-app\spacetimedb"
& "$Kit\scripts\Build-RiftWorld-Net11Wasm.ps1" `
  -SpacetimeDBSourceRoot "E:\SpacetimeDB-source-v2.17.0" `
  -ServerRoot "E:\Ny mappe (65)\my-spacetime-app\spacetimedb" `
  -LocalNuGetFeed "E:\SpacetimeDB-Net11-local-feed"
```

This invokes the patched local CLI to build a WASM file only. It never publishes.

### 7. Local host test before any cloud publish

Run the local SpacetimeDB 2.17.0 server, publish the freshly built WASM to a disposable local test database, and call `RiftWorldNet11CSharp15UnionProbe`. Verify that both allowed and denied variants log their respective messages. Also inspect the schema and exercise existing reducers before considering Maincloud.

Do not publish this experimental net11 module to `my-spacetime-app-xch90` until the .NET 11 LLVM package restore, CLI build, WASM build, local host load, reducer invocation, and schema compatibility checks all pass.

## Rollback

Restore the patched upstream SpacetimeDB source files:

```powershell
& "$Kit\scripts\Restore-SpacetimeDB217-Net11Patch.ps1" `
  -SpacetimeDBSourceRoot "E:\SpacetimeDB-source-v2.17.0"
```

Restore the RiftWorld module project and NuGet configuration:

```powershell
& "$Kit\scripts\Restore-RiftWorld-Net11.ps1" `
  -ServerRoot "E:\Ny mappe (65)\my-spacetime-app\spacetimedb" `
  -RemoveUnionProbe
```

These scripts restore only files created or changed by this kit. They do not clear any database data. No script in this package publishes or deletes data.

## Upstream v2.17.0 files used

- `crates/cli/src/common_args.rs`
- `crates/cli/src/tasks/csharp.rs`
- `crates/cli/src/subcommands/init.rs`
- `crates/bindings-csharp/Runtime/Runtime.csproj`
- `crates/bindings-csharp/Runtime/build/SpacetimeDB.Runtime.targets`
- `crates/bindings-csharp/BSATN.Runtime/BSATN.Runtime.csproj`
- `modules/Directory.Build.props`
- `templates/basic-cs/spacetimedb/StdbModule.csproj`

Upstream tag: [`v2.17.0`](https://github.com/clockworklabs/SpacetimeDB/tree/v2.17.0).
