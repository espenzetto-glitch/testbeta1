# RiftWorld Player Plot Integration Kit (additive)

This kit adds a reusable transaction/policy layer, chunk lifecycle bridge, admin-panel registration contract and local smoke tests. It deliberately preserves the existing `WorldPlotCommand` C# 15 union by accepting it as a generic `TCommand`; this kit does not declare a second union.

## What is implemented here

- Paid plot purchase logic that calls an injected `TryDebitGold` operation and updates ownership in the same transaction adapter.
- Server-side placement, move and delete validation: owner/collaborator/admin authorization, plot bounds, allow-listed archetypes, finite transforms and payload size cap.
- Collaborator grant/removal policy.
- Admin lock, price and bounds operations.
- `WorldStreamerPlotBridge` to attach to existing chunk-loaded/chunk-unloading events and apply replicated native objects through a SharpEngine-specific adapter.
- Blueprint save/load and administrator revision rollback policy services.
- An admin-editor registration contract that can be attached to the existing `RiftWorldAdminEditorScript`.
- A typed client reducer port that the generated bindings adapter can implement.
- Offline smoke tests using an in-memory transaction adapter.

## What still requires your actual project source

The SpacetimeDB adapter must map `IPlotTransaction` to your real tables, especially the existing wallet/gold table. The `SpacetimeDB` folder contains additive table templates, not a replacement `Lib.cs` or a finished adapter. The native adapter must map `IPlotNativeObjectAdapter` to actual SharpEngine scene/object APIs. The `IPlotReplicationSource` must read and subscribe to the actual generated module bindings. Those names and generated members are project-specific; guessing them would risk duplicating wallet state or breaking current multiplayer synchronization.

See `SpacetimeDB/README.md` for the exact server adapter boundary. No module publish, Maincloud deployment, schema migration or currency deduction has been performed by this package.

## Local tests

```powershell
Set-Location "<GameRoot>\WorldPlotSystem\IntegrationKit"
dotnet run --project ".\tests\WorldPlotIntegration.SmokeTests\WorldPlotIntegration.SmokeTests.csproj" -c Release
```

Expected: `WorldPlot integration smoke tests: 14/14 passed.`

## Integration points

- In existing WorldStreamer chunk load callback: `plotBridge.OnChunkLoaded(new PlotChunkKey(chunkX, chunkZ));`
- In existing WorldStreamer chunk unload callback: `plotBridge.OnChunkUnloading(new PlotChunkKey(chunkX, chunkZ));`
- For replication, implement `IPlotReplicationSource` using existing generated SpacetimeDB bindings; subscribe to object insert/update/delete callbacks and return chunk-owned rows from `ReadObjectsForChunk`.
- For native rendering, implement `IPlotNativeObjectAdapter` around existing SharpEngine native object/component functions. Use `stableObjectId` as the persistent mapping key, and retain `PlotId`/`ObjectId` metadata on scene objects.
- For C# 15 command dispatch, use `WorldPlotCommandBridge<WorldPlotCommand>` with the project's already-tested union type.
