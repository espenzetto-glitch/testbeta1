[CmdletBinding()]
param(
    [string]$RepoRoot = (Get-Location).Path
)
$ErrorActionPreference = 'Stop'
$utf8 = [System.Text.UTF8Encoding]::new($false)

function Replace-One([string]$Path, [string]$Old, [string]$New, [string]$Description) {
    $content = [System.IO.File]::ReadAllText($Path)
    $newline = if ($content.Contains("`r`n")) { "`r`n" } else { "`n" }
    $content = $content.Replace("`r`n", "`n")
    $oldNormalized = $Old.Replace("`r`n", "`n")
    $newNormalized = $New.Replace("`r`n", "`n")
    $count = ([regex]::Matches($content, [regex]::Escape($oldNormalized))).Count
    if ($count -ne 1) { throw "Expected one patch anchor for '$Description' in '$Path'; found $count. No fuzzy edit was attempted." }
    $content = $content.Replace($oldNormalized, $newNormalized)
    if ($newline -eq "`r`n") { $content = $content.Replace("`n", "`r`n") }
    [System.IO.File]::WriteAllText($Path, $content, $utf8)
}

function Add-Using([string]$Path, [string]$UsingLine) {
    $content = [System.IO.File]::ReadAllText($Path)
    if ($content -notmatch [regex]::Escape($UsingLine)) {
        $anchor = "using RiftWorld.Net;"
        if (-not $content.Contains($anchor)) { throw "Missing using anchor in $Path" }
        $content = $content.Replace($anchor, $anchor + "`r`n" + $UsingLine)
        [System.IO.File]::WriteAllText($Path, $content, $utf8)
    }
}

if (Test-Path -LiteralPath (Join-Path $RepoRoot 'Ny mappe (49)\samples\Game3D\Game3D.csproj')) {
    $ProjectRoot = Join-Path $RepoRoot 'Ny mappe (49)'
} elseif (Test-Path -LiteralPath (Join-Path $RepoRoot 'samples\Game3D\Game3D.csproj')) {
    $ProjectRoot = $RepoRoot
} else {
    throw "Could not find samples\Game3D\Game3D.csproj under '$RepoRoot'. Pass -RepoRoot E:\mmorpggo\testbeta1 (or the 'Ny mappe (49)' folder)."
}

$game = Join-Path $ProjectRoot 'samples\Game3D'
$engineAdmin = Join-Path $ProjectRoot 'src\SharpEngine.Graphics3D\Editor\AdminEditor.cs'
$integration = Join-Path $game 'WorldPlotsGame3DIntegration.cs'
$dispatcherSource = Join-Path $PSScriptRoot '..\Source\Game3DWorldPlotCommandDispatcher.cs'
$dispatcherTarget = Join-Path $game 'Game3DWorldPlotCommandDispatcher.cs'
$corePaths = @(
    (Join-Path $ProjectRoot 'WorldPlotSystem\Core\WorldPlotCommand.cs'),
    (Join-Path $ProjectRoot 'WorldPlotSystem-CSharp15\Core\WorldPlotCommand.cs')
) | Where-Object { Test-Path -LiteralPath $_ }

foreach ($required in @($engineAdmin, $integration, $dispatcherSource)) {
    if (-not (Test-Path -LiteralPath $required)) { throw "Required file not found: $required" }
}
if ($corePaths.Count -eq 0) { throw 'Neither WorldPlotSystem\Core nor WorldPlotSystem-CSharp15\Core was found.' }

$marker = 'WORLD_PLOT_CSHARP15_PER_PLOT_SCENES_V1'
$integrationText = [System.IO.File]::ReadAllText($integration)
if ($integrationText.Contains($marker)) {
    Write-Host 'Per-plot C# 15 union scene integration is already installed. No files changed.' -ForegroundColor Yellow
    exit 0
}
if (Test-Path -LiteralPath $dispatcherTarget) {
    throw "Refusing to overwrite existing file: $dispatcherTarget. Move it aside or inspect it first."
}

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$backupRoot = Join-Path $ProjectRoot "Backups\WorldPlotCSharp15PerPlotScenes-$stamp"
New-Item -ItemType Directory -Path $backupRoot -Force | Out-Null
$backupItems = @($engineAdmin, $integration) + $corePaths
foreach ($file in $backupItems) {
    $relative = $file.Substring($ProjectRoot.Length).TrimStart('\')
    $destination = Join-Path $backupRoot $relative
    New-Item -ItemType Directory -Path (Split-Path $destination -Parent) -Force | Out-Null
    Copy-Item -LiteralPath $file -Destination $destination
}

try {
    $oldUnion = '    RollbackPlotRevision);'
    $newUnion = '    RollbackPlotRevision,' + "`r`n" +
        '    CreatePlotParcel,' + "`r`n" +
        '    AdminConfigurePlot,' + "`r`n" +
        '    UpsertPlotObject,' + "`r`n" +
        '    OpenPlotScene);'
    $oldCases = 'public sealed record RollbackPlotRevision(string PlotId, long TargetRevision);'
    $newCases = $oldCases + "`r`n" +
        'public sealed record CreatePlotParcel(string PlotId, string SceneName, float MinX, float MinY, float MinZ, float MaxX, float MaxY, float MaxZ, ulong Price, uint MaxObjects);' + "`r`n" +
        'public sealed record AdminConfigurePlot(string PlotId, bool IsForSale, bool IsLocked, ulong Price);' + "`r`n" +
        'public sealed record UpsertPlotObject(string PlotId, string ObjectId, string PrefabId, PlotTransform Transform, string JsonData, ulong ExpectedRevision);' + "`r`n" +
        'public sealed record OpenPlotScene(string PlotId, string SceneId);'

    foreach ($core in $corePaths) {
        Replace-One $core $oldUnion $newUnion 'C# 15 WorldPlotCommand union cases'
        Replace-One $core $oldCases $newCases 'C# 15 WorldPlotCommand case records'
    }

    $adminAnchor = '    internal static void OpenSceneFromMap(World world, string name) => OpenScene(world, name);'
    $adminAddition = $adminAnchor + "`r`n" +
        '    /// <summary>Opens a plot scene through the normal editor unsaved-changes flow.</summary>' + "`r`n" +
        '    public static void OpenSceneFromWorldPlots(World world, string name) => OpenScene(world, name);'
    Replace-One $engineAdmin $adminAnchor $adminAddition 'public plot-scene editor entry point'

    Add-Using $integration 'using RiftWorld.WorldPlots;'
    Add-Using $integration 'using RiftWorld.WorldPlots.Runtime;'
    $integration = $integration
    Replace-One $integration '    private static string _activeScene = "MainScene";' (
        '    private static string _activeScene = "MainScene";' + "`r`n" +
        '    // WORLD_PLOT_CSHARP15_PER_PLOT_SCENES_V1' + "`r`n" +
        '    private static World? _commandWorld;' + "`r`n" +
        '    private static WorldPlotCommandBridge<WorldPlotCommand>? _commandBridge;'
    ) 'Game3D command bridge fields'

    $tickAnchor = @'
        if (editor is null || !RiftWorldAdminSession.IsSubscribed)
            return;

        DbConnection? connection = RiftWorldAdminSession.Connection;
'@
    $tickReplacement = @'
        if (editor is null || !RiftWorldAdminSession.IsSubscribed)
            return;

        if (!ReferenceEquals(_commandWorld, editor.World) || _commandBridge is null)
        {
            _commandWorld = editor.World;
            _commandBridge = new WorldPlotCommandBridge<WorldPlotCommand>(
                new Game3DWorldPlotCommandDispatcher(_commandWorld, ResolveBuildConnectionForCommand));
        }

        DbConnection? connection = RiftWorldAdminSession.Connection;
'@
    Replace-One $integration $tickAnchor $tickReplacement 'Game3D union bridge initialization in Tick'

    $buttonAnchor = '        ui.Label($"OBJECTS LIMIT  {plot.MaxObjects}  ·  REVISION  {plot.Revision}");'
    $buttonAddition = $buttonAnchor + "`r`n" +
        '        if (ui.Button("OPEN PLOT SCENE IN SHARPENGINE EDITOR"))' + "`r`n" +
        '            DispatchCommand(new OpenPlotScene(plot.PlotId, plot.SceneId));'
    Replace-One $integration $buttonAnchor $buttonAddition 'open plot editor action'

    Replace-One $integration '                        net.Conn.Reducers.PurchaseWorldPlot(plot.PlotId);' '                        DispatchCommand(new BuyPlot(plot.PlotId));' 'purchase through C# 15 union'
    Replace-One $integration '                        adminConnection.Reducers.AdminSetWorldPlot(plot.PlotId, _plotForSale, _plotLocked, price);' '                        DispatchCommand(new AdminConfigurePlot(plot.PlotId, _plotForSale, _plotLocked, price));' 'admin settings through C# 15 union'

    $saveAnchor = @'
            connection.Reducers.UpsertWorldPlotObject(
                plotId, _objectId.Trim(), _prefabId.Trim(),
                x, y, z, rx, ry, rz, sx, sy, sz,
                string.IsNullOrWhiteSpace(_jsonData) ? "{}" : _jsonData,
                expectedRevision);
'@
    $saveReplacement = @'
            DispatchCommand(new UpsertPlotObject(
                plotId, _objectId.Trim(), _prefabId.Trim(),
                new PlotTransform(x, y, z, rx, ry, rz, sx, sy, sz),
                string.IsNullOrWhiteSpace(_jsonData) ? "{}" : _jsonData,
                expectedRevision));
'@
    Replace-One $integration $saveAnchor $saveReplacement 'object upsert through C# 15 union'
    Replace-One $integration '            connection.Reducers.DeleteWorldPlotObject(plotId, existing.ObjectId, existing.Revision);' '            DispatchCommand(new DeletePlotObject(plotId, existing.ObjectId, checked((long)existing.Revision)));' 'object delete through C# 15 union'

    $createAnchor = @'
                adminConnection.Reducers.CreateWorldPlot(
                    _newPlotId.Trim(), _newSceneId.Trim(),
                    minX, minY, minZ, maxX, maxY, maxZ, price, maxObjects);
'@
    $createReplacement = @'
                DispatchCommand(new CreatePlotParcel(
                    _newPlotId.Trim(), _newSceneId.Trim(),
                    minX, minY, minZ, maxX, maxY, maxZ, price, maxObjects));
'@
    Replace-One $integration $createAnchor $createReplacement 'plot create through C# 15 union'
    Replace-One $integration '    private static string _newSceneId = "MainScene";' '    private static string _newSceneId = "Plot_plot-001";' 'default plot scene name'
    Replace-One $integration '        ui.Text("Scene ID", ref _newSceneId);' '        ui.Text("Plot Scene Name", ref _newSceneId);' 'plot scene name label'

    $methodsAnchor = '    // ---------------------------------------------------------------------' + "`r`n" + '    // Native SharpEngine scene synchronization' + "`r`n" + '    // ---------------------------------------------------------------------'
    $methodsAddition = @'
    private static DbConnection? ResolveBuildConnectionForCommand(string plotId)
    {
        DbConnection? admin = RiftWorldAdminSession.Connection;
        return admin is null ? null : GetBuildConnection(plotId, admin);
    }

    private static void DispatchCommand(WorldPlotCommand command)
    {
        if (_commandBridge is null)
        {
            SetError("The C# 15 WorldPlotCommand bridge is not initialized yet.");
            return;
        }
        try
        {
            _commandBridge.SendAsync(command).AsTask().GetAwaiter().GetResult();
            _status = "WorldPlotCommand submitted: " + command.GetType().Name + ". Awaiting authoritative SpacetimeDB table replication.";
        }
        catch (Exception ex)
        {
            SetError(command.GetType().Name + " failed: " + ex.Message);
        }
    }

    // ---------------------------------------------------------------------
    // Native SharpEngine scene synchronization
    // ---------------------------------------------------------------------
'@
    Replace-One $integration $methodsAnchor $methodsAddition 'union dispatch helper methods'

    Copy-Item -LiteralPath $dispatcherSource -Destination $dispatcherTarget
    Write-Host 'Installed the C# 15 per-plot scene integration.' -ForegroundColor Green
    Write-Host "Backups: $backupRoot"
    Write-Host 'New plot flow: create native scene -> WorldMap free cell -> Build Settings -> CreateWorldPlot(SceneId=plot scene).'
    Write-Host 'Purchase/configure/build/delete/open actions now pass through WorldPlotCommandBridge<WorldPlotCommand>.'
    Write-Host 'No connection, player lifecycle, multiplayer bridge, existing reducer binding, or SpacetimeDB schema was replaced.'
    Write-Host 'Existing plot rows keep their current SceneId; only plots created after this patch receive a dedicated scene automatically.'
}
catch {
    Write-Error "Installation failed. Original files are backed up at '$backupRoot'. Error: $($_.Exception.Message)"
    throw
}
