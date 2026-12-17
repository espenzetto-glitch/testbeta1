# Architecture and migration boundary

## Current-to-unified routing

```text
Old call sites (kept intact)              New call sites
WorldPlotGateEnsureCommand                RiftWorldPlotGateOperationCommand
WorldPlotGateSavePolicyCommand                       |
WorldPlotGatePresenceHeartbeatCommand                v
          |                                RiftWorldPlotGateCommand union
          |                                             |
          +--------------------+------------------------+
                               v
                RiftWorldCommandBus.Dispatch()
                               |
                               v
                    DispatchPlotGate()
                               |
                 Existing typed reducers
                               |
                               v
               Existing SpacetimeDB tables
```

## Why compatibility shims stay

Old UI files, bot runtime and admission bridge already construct the existing command records. Removing or renaming those types would create unnecessary edits across unrelated integrations. They now act as compatibility façades: the only place that selects a gate reducer is `DispatchPlotGate()`.

## Why backend files are not merged in this package

The active SpacetimeDB project is outside the engine repository in the developer's local checkout. The branch has the server partials as separate packages, and their reducers are part of the existing database schema contract. Rewriting/relocating those reducers in the same operation would risk generated binding and deployment drift. The next backend phase should add one server-side C# 15 aggregate command/service and make existing reducers call it internally, preserving every reducer name and signature.

## Physical gate follow-up

The entrance should be placed in the shared world using the plot's registered world/map coordinates, with `GatePlotId` set to the owning plot. The return portal belongs inside the destination plot scene and should be unguarded. This package does not guess the engine's scene-cell/world-coordinate transformation.
