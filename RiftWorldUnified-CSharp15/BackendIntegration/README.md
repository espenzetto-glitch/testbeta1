# SpacetimeDB backend connection point

`RiftWorldCommandService` contains the common authoritative rules, but it does not define
new SpacetimeDB tables or replace your existing reducers. Implement `IRiftWorldStore` and
`IRiftWorldTransaction` with the `ReducerContext` and your existing rows.

Required mapping:

- `FindPlot` / `SavePlot`: existing `WorldPlotParcel` data.
- `FindPlayer` / `SavePlayer`: existing `PlayerCharacter` data and the server-side
  inventory source used by gate item rules.
- Collaborator methods: the existing plot collaborator/permission table.
- Gate methods: existing `WorldPlotGateMonitor` and `WorldPlotGateRule` tables.
- Object methods: the existing plot object table.
- Processed-operation methods: a persistent actor + operation-ID idempotency record.

Security requirements:

1. Construct the adapter inside each reducer invocation.
2. Derive `ActorIdentity` from `ReducerContext.Sender`; never accept it as a reducer
   parameter.
3. Derive `IsWorldAdmin` from the existing server-side `WorldPlotAdmin` authorization.
4. Run the service synchronously inside the same SpacetimeDB reducer transaction. Do not
   open a nested transaction.
5. Keep the current reducer names and signatures. Existing reducers should call this
   service internally after their existing argument validation / compatibility routing,
   or new typed reducers can be added additively.
6. Do not serialize `RiftWorldCommand` as a table field or reducer parameter. Keep
   SpacetimeDB calls as individual strongly typed reducer calls and use the union inside
   the C# application layer.

The user's live `WorldPlots.cs`, `Mmo.cs`, and backend source archive were not included in
the uploaded PowerShell log. Consequently a concrete `ReducerContext` adapter cannot be
safely generated here without guessing the real table accessors and row members. The core
project reference only makes the shared command/business layer available to both projects;
it does not silently change the existing live reducers.
