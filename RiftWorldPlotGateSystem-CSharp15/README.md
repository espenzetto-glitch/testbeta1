# RiftWorld Plot Gate System — C# 15 Union Integration

Package target: `espenzetto-glitch/testbeta1`, branch `beta1a` (source snapshot inspected at commit `6085a88c9e90a1f65ac0460636997d4c539ae292`).

## What this package does

This is a safe first fusion of the existing Game3D gate command routes. It creates one C# 15 `RiftWorldPlotGateCommand` union that groups the 15 existing gate commands:

- monitor ensure / migrate / configure / rule upsert / rule delete;
- legacy gate admission;
- access policy, members and invitations;
- policy admission;
- presence heartbeat and player block / unblock.

The existing `RiftWorldCommandBus` remains the single top-level command entry point. New callers can submit one `RiftWorldPlotGateOperationCommand`, while every existing caller using the old command records continues to compile and is forwarded into the same `DispatchPlotGate()` method.

## What it deliberately preserves

- Existing command record names and signatures.
- Existing `RiftWorldCommand` union and all unrelated command cases.
- Existing generated SpacetimeDB reducer methods and scalar arguments.
- Existing `NetClient` / `RiftWorldConnectionHub` shared connection.
- Existing admission bridge, owner studio, gate monitor UI and presence UI.
- Existing backend tables and reducers.
- Existing build target split: Game3D `net11.0`; SpacetimeDB backend `net10.0`.

This package does **not** add another connection, database, table schema, generated binding set, or publish operation. It does not change the live Maincloud database.

## Important scope limitation

This first ZIP unifies the **Game3D command model and routing**. It does not yet collapse the three backend partial files into one server implementation. The existing backend reducers remain the compatibility/wire boundary, and the server's admission evaluator remains the authority. That backend consolidation should be a separate phase after this command-routing step builds and is tested.

It also does not repair the physical gate scene placement. The current scene builder's entrance/return placement needs a separate coordinate-aware fix; this installer intentionally does not rewrite scene JSON or `WorldPlotGateSceneBuilder.cs`.

## Install

1. Download and extract this ZIP into your local `E:\mmorpggo\testbeta1` repository root. It should create:

   `E:\mmorpggo\testbeta1\RiftWorldPlotGateSystem-CSharp15\...`

2. Open Windows PowerShell 5.1:

   ```powershell
   Set-Location 'E:\mmorpggo\testbeta1'
   Set-ExecutionPolicy -Scope Process Bypass -Force
   ```

3. Run the dry run first:

   ```powershell
   & '.\RiftWorldPlotGateSystem-CSharp15\Install\Install-RiftWorldPlotGateSystem.ps1' `
     -RepoRoot 'E:\mmorpggo\testbeta1' `
     -Game3DRoot 'E:\mmorpggo\testbeta1\Ny mappe (49)\samples\Game3D' `
     -DryRun
   ```

4. When every anchor validates, apply it:

   ```powershell
   & '.\RiftWorldPlotGateSystem-CSharp15\Install\Install-RiftWorldPlotGateSystem.ps1' `
     -RepoRoot 'E:\mmorpggo\testbeta1' `
     -Game3DRoot 'E:\mmorpggo\testbeta1\Ny mappe (49)\samples\Game3D'
   ```

   Or use `-Build` to run the Game3D Release build after installation:

   ```powershell
   & '.\RiftWorldPlotGateSystem-CSharp15\Install\Install-RiftWorldPlotGateSystem.ps1' `
     -RepoRoot 'E:\mmorpggo\testbeta1' `
     -Game3DRoot 'E:\mmorpggo\testbeta1\Ny mappe (49)\samples\Game3D' `
     -Build
   ```

The installer creates a timestamped backup under `_RiftWorldPlotGateSystemBackups`. It validates all source anchors before writing, refuses to overwrite a different existing union file, and attempts to restore the original command bus if installation fails.

## Verify

```powershell
& '.\RiftWorldPlotGateSystem-CSharp15\Verification\Test-RiftWorldPlotGateSystem.ps1' `
  -RepoRoot 'E:\mmorpggo\testbeta1' `
  -Game3DRoot 'E:\mmorpggo\testbeta1\Ny mappe (49)\samples\Game3D'

Set-Location 'E:\mmorpggo\testbeta1\Ny mappe (49)\samples\Game3D'
dotnet build .\Game3D.csproj -c Release -p:SharpTfm=net11.0
```

## New command usage

Existing code still works:

```csharp
RiftWorldCommandBus.Dispatch(new WorldPlotGateEnsureCommand(plotId));
```

New code can use the aggregate union:

```csharp
RiftWorldCommandBus.Dispatch(
    new RiftWorldPlotGateOperationCommand(
        new WorldPlotGateEnsureCommand(plotId)));
```

For example, an owner policy update can be sent through the same aggregate route:

```csharp
RiftWorldCommandBus.Dispatch(
    new RiftWorldPlotGateOperationCommand(
        new WorldPlotGateSavePolicyCommand(
            plotId,
            enabled: true,
            accessMode: "members",
            minimumPlayerLevel: 1,
            allowVisitorsToBuild: false,
            allowVisitorsToUseStations: true,
            allowVisitorsToOpenStorage: false)));
```

The reducer call remains the existing generated reducer call (`OwnerSaveWorldPlotGatePolicy`) with scalar parameters. The union never crosses the SpacetimeDB network boundary.

## Required follow-up tests

Before publishing anything, test at least three owned plots belonging to three different identities:

1. Each owner can ensure/configure only their own monitor.
2. Owner A cannot configure plots B or C, including by dispatching a forged command.
3. The same rule ID can exist on two different plots without collision.
4. A blocked identity is denied future admission to that plot but is not silently teleported or ejected by this package.
5. Both the legacy Gate Monitor and policy admission result are still required by the current Game3D admission bridge.
6. Existing player HUD, gold, AI bot, admin and world-stream integrations still build and work.

Do not publish to `my-spacetime-app-xch90` as part of installing this package. This installer does not need a database publish or binding regeneration because it only adds an in-process command union and routes to already-existing reducers.
