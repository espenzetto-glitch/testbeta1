# SpacetimeDB module integration — required host adapter

This directory intentionally does **not** add a second wallet table or pretend to know the names of the existing RiftWorld wallet/player tables. The 472-file audit ZIP has not been attached to this conversation, so the exact module source and wallet schema are not available here.

The suggested additive table definitions are in `WorldPlotTables.template.cs.txt`; merge them into the existing partial `Module` only after checking for accessor/name collisions. The runtime library's `IPlotTransaction` is the seam to implement inside the existing SpacetimeDB module. Implement each method against the module's existing tables, using the same `ReducerContext` for the whole reducer call:

- `FindPlot` / `UpdatePlot`: the new plot table rows.
- `TryDebitGold`: debit the existing player wallet/gold table. This is mandatory before enabling paid sales.
- `GetPermission`: owner + collaborator table.
- object methods: plot-object table, keyed by `(PlotId, ObjectId)`.
- audit: plot audit table.

Then add thin `[SpacetimeDB.Reducer]` wrappers to the existing `public static partial class Module`; do not create another Module class and do not replace the current `Lib.cs`. A reducer wrapper should:

1. Construct an `IPlotTransaction` adapter using its `ReducerContext`.
2. Call `PlotPurchaseService.Purchase(adapter, ctx.Sender.ToString(), plotId, ctx.Timestamp.ToString().GetHashCode())` (replace the timestamp expression with your module's stable UTC timestamp conversion).
3. Throw on a failed `PlotResult`, so SpacetimeDB rolls the entire reducer transaction back.

SpacetimeDB reducers are transactional: writes in the reducer commit together or roll back together. See the official C# module examples and reducer transaction model:

- https://spacetimedb.com/docs/quickstarts/c-sharp/
- https://spacetimedb.com/docs/clients/c-sharp/

Do not publish until this adapter is implemented and the module builds. Client bindings must be regenerated from the **existing module path** after the module change, not manually edited.
