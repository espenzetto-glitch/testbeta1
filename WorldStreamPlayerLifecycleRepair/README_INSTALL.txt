RIFTWORLD / SHARPENGINE PLAYER LIFECYCLE REPAIR

PowerShell 5.1 install:
  Set-Location -LiteralPath "E:\mmorpggo\testbeta1\WorldStreamPlayerLifecycleRepair"
  Set-ExecutionPolicy -Scope Process Bypass -Force
  .\Install-WorldStreamPlayerLifecycleRepair.ps1

Close all Game3D windows before installing. Backups are written to:
  E:\mmorpggo\testbeta1\Backups\WorldStreamPlayerLifecycleRepair\<timestamp>

The installer modifies only:
  Ny mappe (49)\samples\Game3D\WorldStreamMultiplayerBridge.cs
  Ny mappe (49)\samples\Game3D\Scripts\Player\PlayerController.cs

It does not replace NetClient, RPG character data, abilities/PvP, WorldScript, generated SpacetimeDB bindings, or existing shared-spawn code.

After installation, launch both test clients using the existing runner:
  Set-Location -LiteralPath "E:\mmorpggo\testbeta1\WorldStreamSharedSpawnFix"
  .\Start-TwoClients.ps1

Check startup script-compilation errors. Game3D.csproj excludes Scripts/** from MSBuild, so dynamic PlayerController compilation is a separate runtime check.
