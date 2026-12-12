# Game3D connection point

The C# 15 union is the engine-side command envelope. Your existing `RiftWorldCommandBus`,
`NetClient`, generated SpacetimeDB bindings, `ScenePortal`, Admin Studio, Plot Owner Studio,
and HUD remain in place.

Do not replace `RiftWorldCommandBus` or create another database connection. The next
integration step is to add an adapter from the existing command bus / generated reducers
to `RiftWorld.Unified.RiftWorldCommand`. Existing generated reducer methods remain the
wire protocol; the union is not sent as a SpacetimeDB reducer parameter.

This source package intentionally does not guess method signatures from your locally
modified `RiftWorldCommandBus.cs`. The adapter must be compiled against that exact file.
