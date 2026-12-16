# SpacetimeDB module composition research (for RiftWorld — C# 15 host profile)

Research checked against the official SpacetimeDB documentation and release notes on 2026-12-15. The latest release listed on that date is v2.18.0; the user project CLI/runtime is v2.17.0.

## Native C# submodules

Official documentation: https://spacetimedb.com/docs/submodules/

The current documentation describes a submodule as a regular SpacetimeDB module assembly that can be mounted in another module's database under a chosen namespace. In C#, the consumer adds a `ProjectReference`, and an assembly-level attribute identifies the dependency and the namespace accessor:

```csharp
[assembly: SpacetimeDB.Namespace(
    typeof(RiftWorld.PlotPresenceAutomation.Marker),
    Accessor = "PlotPresenceAutomation",
    Name = "plot_presence_automation")]
```

The root module can access submodule tables through `ctx.Db.PlotPresenceAutomation.*` and pass the scoped context to helper methods through `ctx.As.PlotPresenceAutomation`. The documentation describes these calls as sharing the parent's reducer transaction.

The docs specify .NET 10 and C# 14 for both C# submodule and consuming projects, and show the submodule as a normal C# module project with `SpacetimeDB.Runtime`. The included library targets `net10.0`, sets `LangVersion` to `14.0`, and pins runtime package version `2.17.0`. The current RiftWorld root project uses `LangVersion 15.0` and `Microsoft.Net.Compilers.Toolset` 5.12.0 to preserve its existing C# 15 union code. The installer verifies and leaves those root settings untouched. The package therefore tests a mixed profile (C# 15 root + C# 14 submodule); this is not documented as a supported combination by SpacetimeDB and must be validated by the actual WASM build. The v2.18.0 release notes do not announce C# 15 submodule support. Do not downgrade the root project to C# 14 as a shortcut, because that could break the existing union integration. If the combined build fails, keep the root integration in the C# 15 main assembly and defer native C# 15 submodule compilation until official support exists.

## Async inter-database communication is different

Official documentation: https://spacetimedb.com/docs/databases/inter-database-communication/

Async IDC sends durable reducer calls from one database to another through outbox tables. It is suitable when a receiver must be deployed and scaled independently. It does not make both databases commit atomically; the receiver runs later in its own transaction.

The existing RiftWorld Dungeons, World3D and Async IDC receiver arrangement is therefore kept unchanged. The new presence automation logic is mounted as a same-database submodule because it writes presence events and automation intents alongside the main plot-presence transaction.

## Version context

SpacetimeDB 2.17.0 release notes dated 2026-12-02: https://spacetimedb.com/changelog/v2.17.0

The release notes confirm Async IDC support for C# and C++ modules in 2.17.0. Native C# submodule support was introduced earlier and remains described by the current submodule documentation.

## C# 15 compatibility conclusion

As of 2026-12-15, the official submodule guide still specifies C# 14 for both the consumer and submodule projects. A regular C# 15 root project may compile successfully in a particular toolchain, but that does not establish official support for composing a C# 14 submodule into it. The package's build script validates this exact configuration and intentionally never forces `LangVersion` globally.

Latest release page: https://github.com/clockworklabs/SpacetimeDB/releases/tag/v2.18.0
