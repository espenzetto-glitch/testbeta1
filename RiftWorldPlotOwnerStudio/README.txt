RIFTWORLD PLOT OWNER STUDIO

What this adds
- Detects newly-owned plots from the existing NetClient subscription.
- Opens a plot-scoped Owner Studio only after WorldPlotParcel confirms the signed-in identity owns the plot.
- F11 opens/closes the studio for plots the player already owns.
- Overview: owner, scene, bounds, object count and server-gated entry.
- Gate: ensure/enable/disable monitor, edit allow/deny rules, delete rules.
- Build: place/update and delete persisted plot objects through the existing WorldPlot C# 15 union and command bridge.
- Team: invite a collaborator with build permission.
- Expands the persistent player HUD to show name, class, level, health, total XP, gold and saved world X/Y.

Important security behavior
- This does not grant RiftWorldAdminSession.CanAdmin or global administrator rights.
- The UI checks ownership in the subscribed WorldPlotParcel table before showing the studio.
- Gate, building and collaboration writes still go through the existing command bus and server-side reducers.
- The client does not optimistically grant plot ownership or gate access.
- The owner entry button asks the existing gate-admission reducer; the scene opens only after the existing NetClient result queue confirms admission.

Install
1. Extract this folder somewhere accessible.
2. Run PowerShell from the repository root:
   Set-ExecutionPolicy -Scope Process Bypass -Force
   & ".\path\to\Install-RiftWorldPlotOwnerStudio.ps1" -RepoRoot "E:\mmorpggo\testbeta1"
   (Use the actual extracted path to the script.)
3. Build:
   dotnet build ".\Ny mappe (49)\samples\Game3D\Game3D.csproj" -c Release -p:SharpTfm=net11.0
4. Launch Game3D. Buy a test plot. Once WorldPlotParcel updates to Owned=true for the player's identity, the Owner Studio should open. F11 opens/closes it later.

No publish/deploy is performed by the installer.

Limitations to verify
- This package is a local client integration. It does not modify the separate live SpacetimeDB module source.
- It assumes the existing shared-connection setup and C# 15 WorldPlot bridge are installed and the current WorldPlotsGame3DIntegration.TickPlayerWorld (or editor Tick) registers the command bridge.
- The deployed server must already expose the owner reducers referenced by the existing RiftWorldCommandBus. The server remains authoritative for whether a player may manage a plot or enter its gate.
- The current PlayerCharacter schema has no XP-to-next-level value or stat progression formula. The HUD therefore displays total Experience without inventing a progress percentage.


Gate owner access is still server-authoritative
- The Owner Studio exposes the existing server-backed owner gate controls.
- The owner entry button does not skip the gate reducer or grant client-side approval.
- To guarantee that a plot owner is always admitted regardless of their own deny rules, the deployed RequestWorldPlotGateEntry reducer must explicitly approve ctx.Sender when that identity is the current WorldPlotParcel owner (after verifying that plot is owned). The live SpacetimeDB module source is not part of this client repository, so this package does not change that backend rule.
