# C# 15 WorldPlot per-plot scene integration (beta1a)

This is an **additive installer** for `espenzetto-glitch/testbeta1`, branch `beta1a`.
It builds on the repository's existing `RiftWorld.WorldPlots.WorldPlotCommand` C# 15 union and existing `WorldPlotCommandBridge<TCommand>` from the IntegrationKit. It does not declare a second union.

## What it changes

- Adds four cases to the existing `WorldPlotCommand` union in `WorldPlotSystem/Core` and, when present, `WorldPlotSystem-CSharp15/Core`: `CreatePlotParcel`, `AdminConfigurePlot`, `UpsertPlotObject`, and `OpenPlotScene`.
- Adds a Game3D dispatcher implementing the existing `IWorldPlotCommandDispatcher<WorldPlotCommand>` interface.
- Routes the Game3D plot UI's purchase, admin configuration, object save/delete, plot creation, and open-scene actions through `WorldPlotCommandBridge<WorldPlotCommand>`.
- New plot creation first creates a native SharpEngine scene file, gives it a free `WorldMap.json` cell using `WorldLayout.Ensure`, registers it as an enabled Build Settings scene, then submits the existing `CreateWorldPlot` reducer with that dedicated scene name as `WorldPlotParcel.SceneId`.
- Adds a public AdminEditor entry point that goes through the editor's existing unsaved-changes prompt.
- Uses the existing `RiftWorldAdminSession.Connection` and `NetClient.Current.Conn`; it creates no new SpacetimeDB connection.

## Install

Extract this ZIP anywhere. In PowerShell:

```powershell
Set-ExecutionPolicy -Scope Process Bypass -Force
Set-Location "E:\mmorpggo\testbeta1"
& ".\WorldPlotCSharp15PerPlotScenes\Install\INSTALL-WorldPlotCSharp15PerPlotScenes.ps1" -RepoRoot (Get-Location).Path
```

The installer detects either the repository root (`E:\mmorpggo\testbeta1`) or the `Ny mappe (49)` project root. It makes timestamped backups under `Ny mappe (49)\Backups\WorldPlotCSharp15PerPlotScenes-*` before editing. It uses exact anchors and refuses fuzzy replacements.

Then build:

```powershell
& ".\WorldPlotCSharp15PerPlotScenes\BUILD-AND-TEST.ps1" -RepoRoot (Get-Location).Path
```

Or directly:

```powershell
dotnet build ".\Ny mappe (49)\samples\Game3D\Game3D.csproj" -c Release
```

## In-game result

In the existing Player Plots panel, creating a new parcel now creates a separate scene named from **Plot Scene Name**. The scene is registered in the World Map and Build Settings, and that scene name is stored in the existing `WorldPlotParcel.SceneId` field. The selected plot gets an **OPEN PLOT SCENE IN SHARPENGINE EDITOR** action.

During Play, `WorldStreamer` uses its normal Build Settings / World Map candidate list at `Begin()`. A plot scene created while a streaming session is already active becomes part of the candidate list on the next WorldStreamer initialization (for example, stop and start Play); this patch deliberately does not reset live streamed chunks in the middle of a multiplayer session.

Existing database plot rows are not rewritten or migrated. They retain their current `SceneId`; new plots created after installation get their own scene automatically. To avoid data loss, no migration is attempted.

## Important notes

- SpacetimeDB's generated reducer boundary remains scalar: the existing generated reducers (`CreateWorldPlot`, `PurchaseWorldPlot`, `AdminSetWorldPlot`, `UpsertWorldPlotObject`, and `DeleteWorldPlotObject`) accept scalar parameters. The C# 15 union is the in-game command envelope and is dispatched to those generated reducers; it is not serialized as an arbitrary reducer argument.
- This patch does not publish a SpacetimeDB module, alter a schema, regenerate client bindings, or deploy to Maincloud.
- The current database's `PurchaseWorldPlot` logic must already perform the correct wallet debit on the server. This installer does not change wallet logic.
- The existing store-backed `WorldPlotCommandProcessor`, current multiplayer object synchronization, and other admin integrations are left untouched.
- The Game3D adapter explicitly reports unsupported union cases rather than silently ignoring them. UI paths patched here are implemented.
- The build has not been run in this packaging environment. Run the included build script on the Windows machine with the project's .NET 11 / C# 15 toolchain.
