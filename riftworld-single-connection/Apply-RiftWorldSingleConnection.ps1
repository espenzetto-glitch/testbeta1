[CmdletBinding()]
param(
    [string]$RepoRoot = (Get-Location).Path
)

$ErrorActionPreference = 'Stop'
$RepoRoot = [System.IO.Path]::GetFullPath($RepoRoot)
$GameDir = Join-Path $RepoRoot 'Ny mappe (49)\samples\Game3D'
$NetClientPath = Join-Path $GameDir 'NetClient.cs'
$AdminHostPath = Join-Path $GameDir 'RiftWorldAdminGameHost.cs'
$ProgramPath = Join-Path $GameDir 'Program.cs'
$AdminServerPath = Join-Path $RepoRoot 'RiftWorldAdminStudioAsyncIDC\Server\RiftWorldAdminStudio.Module.partial.cs'
$TownServerPath = Join-Path $RepoRoot 'RiftWorldTownEconomy\Server\WorldPlotTownEconomy.Module.partial.cs'

$required = @($NetClientPath, $AdminHostPath, $ProgramPath, $AdminServerPath, $TownServerPath)
foreach ($path in $required) {
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Required beta1a file not found: $path"
    }
}

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$backupRoot = Join-Path $RepoRoot ("_RiftWorldSingleConnectionBackups\" + $stamp)
New-Item -ItemType Directory -Path $backupRoot -Force | Out-Null
foreach ($path in $required) {
    $relative = $path.Substring($RepoRoot.Length).TrimStart('\')
    $destination = Join-Path $backupRoot $relative
    New-Item -ItemType Directory -Path (Split-Path -Parent $destination) -Force | Out-Null
    Copy-Item -LiteralPath $path -Destination $destination -Force
}

$additiveTargets = @(
    (Join-Path $GameDir 'RiftWorldConnectionHub.cs'),
    (Join-Path $GameDir 'RiftWorldGateAdmissionBridge.cs'),
    (Join-Path $RepoRoot 'RiftWorldAdminStudioAsyncIDC\Server\RiftWorldServerCommand.cs')
)
$additiveExisted = @{}
foreach ($path in $additiveTargets) {
    $additiveExisted[$path] = Test-Path -LiteralPath $path -PathType Leaf
    if ($additiveExisted[$path]) {
        $relative = $path.Substring($RepoRoot.Length).TrimStart('\')
        $destination = Join-Path $backupRoot $relative
        New-Item -ItemType Directory -Path (Split-Path -Parent $destination) -Force | Out-Null
        Copy-Item -LiteralPath $path -Destination $destination -Force
    }
}

$Utf8NoBom = New-Object System.Text.UTF8Encoding($false)
function Read-Normalized([string]$Path) {
    return [System.IO.File]::ReadAllText($Path).Replace("`r`n", "`n")
}
function Write-Normalized([string]$Path, [string]$Content) {
    [System.IO.File]::WriteAllText($Path, $Content, $Utf8NoBom)
}
function Replace-ExactOnce([string]$Path, [string]$Old, [string]$New, [string]$Label) {
    $content = Read-Normalized $Path
    $oldText = $Old.Replace("`r`n", "`n")
    $count = ([regex]::Matches($content, [regex]::Escape($oldText))).Count
    if ($count -ne 1) {
        throw "Expected exactly one match for '$Label' in '$Path'; found $count. No further files will be changed. Backup: $backupRoot"
    }
    Write-Normalized $Path ($content.Replace($oldText, $New.Replace("`r`n", "`n")))
}
try {
# ---- NetClient: it remains the sole socket, identity and FrameTick owner. ----
Replace-ExactOnce $NetClientPath '    public static NetClient? Current { get; private set; }' @'
    public static NetClient? Current { get; private set; }

    // Shared-consumer lifecycle. Admin and service integrations attach to this
    // exact DbConnection instead of constructing another socket/subscription.
    public event Action<DbConnection, string>? SharedConnectionAvailable;
    public event Action<DbConnection>? SharedSubscriptionReady;
    public event Action<DbConnection, string>? SharedSubscriptionFailed;
    public event Action<string>? SharedConnectionFailed;
    public event Action<DbConnection, string>? SharedConnectionDisconnected;
'@ 'NetClient shared lifecycle events'

Replace-ExactOnce $NetClientPath @'
    private static string TokenPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RiftWorld", "game-client-" + Profile + ".token");
'@ @'
    private static string LegacyProfileTokenPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "RiftWorld", "game-client-" + Profile + ".token");

    // The default Game3D profile reuses the exact token previously used by the
    // admin host, preserving its admin identity when both roles share one socket.
    // Additional --client profiles retain their own player identities.
    private static string TokenPath => Environment.GetEnvironmentVariable("RIFTWORLD_TOKEN_PATH")
        ?? (Profile == "default"
            ? Environment.GetEnvironmentVariable("RIFTWORLD_ADMIN_TOKEN_PATH")
                ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "RiftWorld", "spacetime-client-token.txt")
            : LegacyProfileTokenPath);

    private static string? LoadSavedToken()
    {
        string[] candidates = Profile == "default"
            ? new[] { TokenPath, LegacyProfileTokenPath }
            : new[] { TokenPath };

        foreach (string path in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                if (!File.Exists(path)) continue;
                string token = File.ReadAllText(path).Trim();
                if (!string.IsNullOrWhiteSpace(token)) return token;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("[RIFTWORLD] Could not read saved token '" + path + "': " + ex.Message);
            }
        }
        return null;
    }
'@ 'NetClient shared token path'

Replace-ExactOnce $NetClientPath @'
        try
        {
            if (File.Exists(TokenPath))
                b = b.WithToken(File.ReadAllText(TokenPath).Trim());
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("[RIFTWORLD] Could not read saved token: " + ex.Message);
        }
'@ @'
        string? savedToken = LoadSavedToken();
        if (!string.IsNullOrWhiteSpace(savedToken))
        {
            b = b.WithToken(savedToken);
            Console.WriteLine("[RIFTWORLD AUTH] Reusing the selected shared/profile identity token.");
        }
'@ 'NetClient token loading'

Replace-ExactOnce $NetClientPath @'
    public bool TryDequeueWorldPlotGateEntryResult(out WorldPlotGateEntryResult result)
        => _worldPlotGateEntryResults.TryDequeue(out result);
'@ @'
    public bool TryDequeueWorldPlotGateEntryResult(out WorldPlotGateEntryResult result)
        => _worldPlotGateEntryResults.TryDequeue(out result);

    private void RaiseSharedConnectionAvailable(DbConnection connection, string identity)
    {
        try { SharedConnectionAvailable?.Invoke(connection, identity); }
        catch (Exception ex) { Console.Error.WriteLine("[RIFTWORLD SHARED ATTACH ERROR] " + ex); }
    }

    private void RaiseSharedSubscriptionReady(DbConnection connection)
    {
        try { SharedSubscriptionReady?.Invoke(connection); }
        catch (Exception ex) { Console.Error.WriteLine("[RIFTWORLD SHARED READY ERROR] " + ex); }
    }

    private void RaiseSharedSubscriptionFailed(DbConnection connection, string error)
    {
        try { SharedSubscriptionFailed?.Invoke(connection, error); }
        catch (Exception ex) { Console.Error.WriteLine("[RIFTWORLD SHARED SUBSCRIPTION ERROR] " + ex); }
    }

    private void RaiseSharedConnectionFailed(string error)
    {
        try { SharedConnectionFailed?.Invoke(error); }
        catch (Exception ex) { Console.Error.WriteLine("[RIFTWORLD SHARED CONNECTION ERROR] " + ex); }
    }

    private void RaiseSharedConnectionDisconnected(DbConnection connection, string reason)
    {
        try { SharedConnectionDisconnected?.Invoke(connection, reason); }
        catch (Exception ex) { Console.Error.WriteLine("[RIFTWORLD SHARED DISCONNECT ERROR] " + ex); }
    }
'@ 'NetClient event helpers'

Replace-ExactOnce $NetClientPath '                Console.WriteLine("[RIFTWORLD CONNECTED] Identity: " + Identity);' @'
                Console.WriteLine("[RIFTWORLD CONNECTED] Identity: " + Identity);
                RaiseSharedConnectionAvailable(c, Identity);
'@ 'NetClient on-connect attach'

Replace-ExactOnce $NetClientPath '                     Console.WriteLine("[RIFTWORLD READY] Subscription applied; multiplayer session is ready.");' @'
                     Console.WriteLine("[RIFTWORLD READY] Subscription applied; multiplayer session is ready.");
                     RaiseSharedSubscriptionReady(c);
'@ 'NetClient subscription-ready event'

Replace-ExactOnce $NetClientPath '                     Console.Error.WriteLine("[RIFTWORLD SUBSCRIPTION ERROR] " + e);' @'
                     Console.Error.WriteLine("[RIFTWORLD SUBSCRIPTION ERROR] " + e);
                     RaiseSharedSubscriptionFailed(c, e.Message);
'@ 'NetClient subscription-error event'

Replace-ExactOnce $NetClientPath '                Console.WriteLine("[RIFTWORLD RECONNECTED] Identity: " + Identity);' @'
                Console.WriteLine("[RIFTWORLD RECONNECTED] Identity: " + Identity);
                RaiseSharedConnectionAvailable(c, Identity);
'@ 'NetClient reconnect attach'

Replace-ExactOnce $NetClientPath '                Console.Error.WriteLine("[RIFTWORLD CONNECT ERROR] " + e);' @'
                Console.Error.WriteLine("[RIFTWORLD CONNECT ERROR] " + e);
                RaiseSharedConnectionFailed(e.Message);
'@ 'NetClient connection-error event'

Replace-ExactOnce $NetClientPath '            .OnDisconnect((_, e, next) =>' '            .OnDisconnect((c, e, next) =>' 'NetClient disconnect callback connection'
Replace-ExactOnce $NetClientPath '                Console.WriteLine("[RIFTWORLD DISCONNECTED] " + Status);' @'
                Console.WriteLine("[RIFTWORLD DISCONNECTED] " + Status);
                RaiseSharedConnectionDisconnected(c, reason);
'@ 'NetClient disconnect event'

Replace-ExactOnce $NetClientPath '        var c = Conn;
        Conn = null;' @'
        var c = Conn;
        if (c is not null)
            RaiseSharedConnectionDisconnected(c, "Logged out");
        Conn = null;
'@ 'NetClient logout notification'

# ---- Admin host: attachment only; never creates or ticks a second socket. ----
$adminHost = @'
#nullable enable
using System;
using SpacetimeDB;
using SpacetimeDB.Types;
using SharpEngine.Graphics3D;
using RiftWorld.Net;

/// <summary>
/// Main-thread component retained for SharpEngine edit/play mode lifecycle.
/// The supplied callback is the one shared RiftWorldConnectionHub tick.
/// </summary>
public sealed class RiftWorldAdminFrameDriver : Component
{
    private Action _tick;
    public RiftWorldAdminFrameDriver(Action tick) => _tick = tick ?? throw new ArgumentNullException(nameof(tick));
    public void SetTick(Action tick) => _tick = tick ?? throw new ArgumentNullException(nameof(tick));
    public override bool RunInEditMode => true;
    public override void Update(float dt) => _tick();
}

/// <summary>
/// Admin/service adapter over NetClient's existing connection. This class no
/// longer creates a DbConnection, subscribes tables, calls FrameTick or closes
/// the socket. NetClient is the single connection owner.
/// </summary>
public sealed class RiftWorldAdminGameHost : IDisposable
{
    private DbConnection? _connection;
    private RiftWorldAdminRuntime? _runtime;
    private bool _disposed;

    public DbConnection? Connection => _connection;

    /// <summary>Attach admin callbacks and services to the player's exact socket.</summary>
    public void AttachSharedConnection(DbConnection connection, string identity)
    {
        if (_disposed) throw new ObjectDisposedException(nameof(RiftWorldAdminGameHost));
        ArgumentNullException.ThrowIfNull(connection);

        bool sameConnection = ReferenceEquals(_connection, connection);
        if (!sameConnection)
        {
            _runtime?.Dispose();
            _runtime = null;
            _connection = connection;
        }

        Game3D.RiftWorldAdminSession.AttachSharedConnection(connection, identity);

        if (!sameConnection)
        {
            _runtime = new RiftWorldAdminRuntime(connection, Console.WriteLine, driveConnectionFrameTick: false);
            _runtime.RegisterCallbacks();
            RiftWorldAdminServiceRegistry.Install(_runtime);
        }

        Console.WriteLine("[RIFTWORLD ADMIN] Attached to the existing NetClient connection. No second socket created.");
    }

    /// <summary>Compatibility entry point; delegates to NetClient and never builds its own connection.</summary>
    public void Connect()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(RiftWorldAdminGameHost));
        NetClient client = NetClient.Current
            ?? throw new InvalidOperationException("Create NetClient before attaching the RiftWorld admin host.");

        if (client.Conn is DbConnection connection && !string.IsNullOrWhiteSpace(client.Identity))
            AttachSharedConnection(connection, client.Identity);
        else if (client.Conn is null)
            client.Connect();
        else
            Console.WriteLine("[RIFTWORLD ADMIN] Waiting for the existing player connection to authenticate.");
    }

    public void MarkSharedSubscriptionReady(DbConnection connection)
    {
        if (ReferenceEquals(_connection, connection))
            Game3D.RiftWorldAdminSession.MarkSharedSubscriptionReady(connection);
    }

    public void MarkSharedSubscriptionError(DbConnection connection, string error)
    {
        if (ReferenceEquals(_connection, connection))
            Game3D.RiftWorldAdminSession.MarkSharedSubscriptionError(connection, error);
    }

    public void MarkSharedConnectionFailed(string error) =>
        Game3D.RiftWorldAdminSession.MarkSharedConnectionFailed(error);

    public void MarkSharedDisconnected(DbConnection connection, string reason)
    {
        if (ReferenceEquals(_connection, connection))
            Game3D.RiftWorldAdminSession.MarkSharedDisconnected(connection, reason);
    }

    /// <summary>Processes admin runtime work only; NetClient performs FrameTick exactly once.</summary>
    public void Tick()
    {
        if (_disposed) return;
        _runtime?.Pump(8, 64);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _runtime?.Dispose();
        _runtime = null;

        if (_connection is not null)
        {
            Game3D.RiftWorldAdminSession.DetachSharedConnection(_connection);
            _connection = null;
        }
        // Intentionally do not call Disconnect: the NetClient owns the socket.
    }
}
'@
Write-Normalized $AdminHostPath $adminHost

# ---- Game3D startup: create one hub and pump the one connection once per frame. ----
Replace-ExactOnce $ProgramPath @'
var net = new NetClient();
net.Connect();
world.Render3D += (renderWorld, camera) => global::Game3D.WorldPlotPhysicalDebuggerOverlay.Draw3D(renderWorld, net, camera);
var ui = new GameUi();
var worldStream = new WorldStreamMultiplayerBridge();

var riftWorldAdminHost = new RiftWorldAdminGameHost();
riftWorldAdminHost.Connect();
var diskShapeJsonBridge = new DiskShapeJsonBridge(
    riftWorldAdminHost,
    @"E:\Ny mappe (65)\Ny mappe\DiskShapeJson",
    message => Console.WriteLine(message));
RiftWorldUnifiedWorkspace.AttachDiskShape(diskShapeJsonBridge);

// This hidden scene object drives DbConnection.FrameTick once per engine frame, even in edit mode.
var riftWorldAdminTickObject = world.GetSceneObject();
if (!riftWorldAdminTickObject.Components.OfType<RiftWorldAdminFrameDriver>().Any())
    riftWorldAdminTickObject.AddComponent(new RiftWorldAdminFrameDriver(() => { riftWorldAdminHost.Tick(); diskShapeJsonBridge.Tick(); }));
'@ @'
var net = new NetClient();
var connectionHub = new RiftWorldConnectionHub(net, message => Console.WriteLine(message));
connectionHub.Connect();
world.Render3D += (renderWorld, camera) => global::Game3D.WorldPlotPhysicalDebuggerOverlay.Draw3D(renderWorld, net, camera);
var ui = new GameUi();
var worldStream = new WorldStreamMultiplayerBridge();

// One connection hub drives player, admin, plots, gate admission and DiskShape.
// The hub attaches services when NetClient authenticates and owns the sole frame pump.
var riftWorldAdminTickObject = world.GetSceneObject();
var existingRiftWorldAdminDriver = riftWorldAdminTickObject.Components.OfType<RiftWorldAdminFrameDriver>().FirstOrDefault();
if (existingRiftWorldAdminDriver is null)
    riftWorldAdminTickObject.AddComponent(new RiftWorldAdminFrameDriver(connectionHub.Tick));
else
    existingRiftWorldAdminDriver.SetTick(connectionHub.Tick);
'@ 'Program single hub startup'

Replace-ExactOnce $ProgramPath '    riftWorldAdminHost.Dispose();' '    connectionHub.Dispose();' 'Program unified hub disposal'
Replace-ExactOnce $ProgramPath '    net.Tick();   // pumps SpacetimeDB callbacks on the game thread' '    // RiftWorldConnectionHub pumps the sole SpacetimeDB connection in edit and play mode.' 'Program duplicate FrameTick removal'

# ---- Server side: route the repository's Admin Studio and Town Economy unions through one C# 15 union. ----
$adminServer = Read-Normalized $AdminServerPath
$adminReplacements = @(
    @{
        Old = @'
        DispatchRiftWorldAdminStudioCommand(ctx,
            new RiftWorldAdminStudioUpsertModuleCommand(
                moduleId, title, description, viewId, sortOrder, enabled, configJson));
'@
        New = @'
        DispatchRiftWorldServerCommand(ctx,
            new RiftWorldAdminStudioServerCommandEnvelope(
                new RiftWorldAdminStudioUpsertModuleCommand(
                    moduleId, title, description, viewId, sortOrder, enabled, configJson)));
'@
        Label = 'Admin Studio upsert route'
    },
    @{
        Old = @'
        DispatchRiftWorldAdminStudioCommand(ctx,
            new RiftWorldAdminStudioSetModuleEnabledCommand(moduleId, enabled));
'@
        New = @'
        DispatchRiftWorldServerCommand(ctx,
            new RiftWorldAdminStudioServerCommandEnvelope(
                new RiftWorldAdminStudioSetModuleEnabledCommand(moduleId, enabled)));
'@
        Label = 'Admin Studio enable route'
    },
    @{
        Old = @'
        DispatchRiftWorldAdminStudioCommand(ctx,
            new RiftWorldAdminStudioDeleteModuleCommand(moduleId));
'@
        New = @'
        DispatchRiftWorldServerCommand(ctx,
            new RiftWorldAdminStudioServerCommandEnvelope(
                new RiftWorldAdminStudioDeleteModuleCommand(moduleId)));
'@
        Label = 'Admin Studio delete route'
    }
)
foreach ($item in $adminReplacements) {
    $count = ([regex]::Matches($adminServer, [regex]::Escape($item.Old.Replace("`r`n", "`n")))).Count
    if ($count -ne 1) { throw "Expected one $($item.Label); found $count. Backup: $backupRoot" }
    $adminServer = $adminServer.Replace($item.Old.Replace("`r`n", "`n"), $item.New.Replace("`r`n", "`n"))
}
Write-Normalized $AdminServerPath $adminServer

$townServer = Read-Normalized $TownServerPath
$townCommands = @(
    @{ Old = 'DispatchWorldPlotTownEconomyCommand(ctx, new TownAwardExperienceServerCommand(plotId, amount));'; New = 'DispatchRiftWorldServerCommand(ctx, new RiftWorldTownEconomyServerCommandEnvelope(new TownAwardExperienceServerCommand(plotId, amount)));'; Label = 'town experience' },
    @{ Old = 'DispatchWorldPlotTownEconomyCommand(ctx, new TownDamageBuildingServerCommand(plotId, damage, source));'; New = 'DispatchRiftWorldServerCommand(ctx, new RiftWorldTownEconomyServerCommandEnvelope(new TownDamageBuildingServerCommand(plotId, damage, source)));'; Label = 'town damage' },
    @{ Old = 'DispatchWorldPlotTownEconomyCommand(ctx, new TownPlaceAuctionBidServerCommand(listingId, amount));'; New = 'DispatchRiftWorldServerCommand(ctx, new RiftWorldTownEconomyServerCommandEnvelope(new TownPlaceAuctionBidServerCommand(listingId, amount)));'; Label = 'town auction bid' },
    @{ Old = 'DispatchWorldPlotTownEconomyCommand(ctx, new TownSeedNpcBuyersServerCommand());'; New = 'DispatchRiftWorldServerCommand(ctx, new RiftWorldTownEconomyServerCommandEnvelope(new TownSeedNpcBuyersServerCommand()));'; Label = 'town seed buyers' },
    @{ Old = 'DispatchWorldPlotTownEconomyCommand(ctx, new TownRunNpcAuctionServerCommand(listingId));'; New = 'DispatchRiftWorldServerCommand(ctx, new RiftWorldTownEconomyServerCommandEnvelope(new TownRunNpcAuctionServerCommand(listingId)));'; Label = 'town NPC auction' },
    @{ Old = 'DispatchWorldPlotTownEconomyCommand(ctx, new TownSettleAuctionServerCommand(listingId));'; New = 'DispatchRiftWorldServerCommand(ctx, new RiftWorldTownEconomyServerCommandEnvelope(new TownSettleAuctionServerCommand(listingId)));'; Label = 'town auction settlement' },
    @{ Old = 'DispatchWorldPlotTownEconomyCommand(ctx, new TownProcessAuctionTickServerCommand());'; New = 'DispatchRiftWorldServerCommand(ctx, new RiftWorldTownEconomyServerCommandEnvelope(new TownProcessAuctionTickServerCommand()));'; Label = 'town auction tick' }
)
foreach ($item in $townCommands) {
    $count = ([regex]::Matches($townServer, [regex]::Escape($item.Old))).Count
    if ($count -ne 1) { throw "Expected one $($item.Label) route; found $count. Backup: $backupRoot" }
    $townServer = $townServer.Replace($item.Old, $item.New)
}
Write-Normalized $TownServerPath $townServer

# Copy additive source files after all exact-anchor updates passed.
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'RiftWorldConnectionHub.cs') -Destination (Join-Path $GameDir 'RiftWorldConnectionHub.cs') -Force
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'RiftWorldGateAdmissionBridge.cs') -Destination (Join-Path $GameDir 'RiftWorldGateAdmissionBridge.cs') -Force
$serverDir = Join-Path $RepoRoot 'RiftWorldAdminStudioAsyncIDC\Server'
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'RiftWorldServerCommand.cs') -Destination (Join-Path $serverDir 'RiftWorldServerCommand.cs') -Force

} catch {
    Write-Warning ('Integration stopped: ' + $_.Exception.Message)
    Write-Warning 'Restoring every source file touched by this script from the timestamped backup.'
    foreach ($path in $required) {
        $relative = $path.Substring($RepoRoot.Length).TrimStart('\')
        $source = Join-Path $backupRoot $relative
        if (Test-Path -LiteralPath $source -PathType Leaf) {
            Copy-Item -LiteralPath $source -Destination $path -Force
        }
    }
    foreach ($path in $additiveTargets) {
        $relative = $path.Substring($RepoRoot.Length).TrimStart('\')
        $source = Join-Path $backupRoot $relative
        if ($additiveExisted[$path] -and (Test-Path -LiteralPath $source -PathType Leaf)) {
            Copy-Item -LiteralPath $source -Destination $path -Force
        } elseif (-not $additiveExisted[$path] -and (Test-Path -LiteralPath $path -PathType Leaf)) {
            Remove-Item -LiteralPath $path -Force
        }
    }
    throw
}

Write-Host ''
Write-Host 'RIFTWORLD SINGLE-CONNECTION SOURCE INTEGRATION APPLIED.' -ForegroundColor Green
Write-Host 'Backups: ' $backupRoot
Write-Host 'One DbConnection owner: NetClient'
Write-Host 'Admin host: shared-connection consumer only'
Write-Host 'Gate bridge: portal event -> player reducer -> admission result queue -> portal completion'
Write-Host 'Server command union: Admin Studio + Town Economy extension commands'
Write-Host ''
Write-Host 'Build Game3D before using the change. Do not deploy the database until the server module compiles.' -ForegroundColor Yellow
