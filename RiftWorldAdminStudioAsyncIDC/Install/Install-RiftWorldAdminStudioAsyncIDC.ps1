[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidateNotNullOrEmpty()]
    [string]$SpacetimeDbRoot,

    [Parameter(Mandatory = $false)]
    [ValidateNotNullOrEmpty()]
    [string]$Game3DRoot = (Join-Path $PSScriptRoot '..\..\Ny mappe (49)\samples\Game3D')
)

$ErrorActionPreference = 'Stop'
$packageRoot = Split-Path -Parent $PSScriptRoot
$serverSource = Join-Path $packageRoot 'Server\RiftWorldAdminStudio.Module.partial.cs'
$runtimeSource = Join-Path $packageRoot 'Source\RiftWorldAdminStudioRuntime.cs'

function Read-TextFile([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        throw "Required file not found: $Path"
    }
    return ([System.IO.File]::ReadAllText($Path) -replace "`r`n?", "`n")
}

function Write-TextFile([string]$Path, [string]$Content) {
    # PowerShell 5.1-compatible UTF-8 write. The existing project files in this
    # repository already contain both UTF-8 and UTF-8-BOM source files.
    $encoding = New-Object -TypeName System.Text.UTF8Encoding -ArgumentList $true
    [System.IO.File]::WriteAllText($Path, $Content, $encoding)
}

function Backup-File([string]$Path) {
    $stamp = Get-Date -Format 'yyyyMMdd-HHmmss-fff'
    $backup = "$Path.bak-admin-studio-$stamp"
    Copy-Item -LiteralPath $Path -Destination $backup -Force
    Write-Host "Backup: $backup" -ForegroundColor DarkGray
}

function Replace-ExactlyOnce([string]$Path, [string]$Old, [string]$New, [string]$Description, [string]$AlreadyMarker) {
    $content = Read-TextFile $Path
    if ($AlreadyMarker -and $content.Contains($AlreadyMarker)) {
        Write-Host "Already installed: $Description" -ForegroundColor DarkGray
        return
    }

    $Old = $Old -replace "`r`n?", "`n"
    $New = $New -replace "`r`n?", "`n"
    $count = ([regex]::Matches($content, [regex]::Escape($Old))).Count
    if ($count -ne 1) {
        throw "Safe patch stopped for '$Description'. Expected one anchor in '$Path', found $count. No file was changed by this patch. Inspect the current source before proceeding."
    }

    Backup-File $Path
    $updated = $content.Replace($Old, $New)
    Write-TextFile $Path $updated
    Write-Host "Patched: $Description" -ForegroundColor Green
}


function Assert-PatchReady([string]$Path, [string]$Old, [string]$AlreadyMarker, [string]$Description) {
    $content = Read-TextFile $Path
    if ($AlreadyMarker -and $content.Contains($AlreadyMarker)) { return }
    $Old = $Old -replace "`r`n?", "`n"
    $count = ([regex]::Matches($content, [regex]::Escape($Old))).Count
    if ($count -ne 1) {
        throw "Preflight stopped before changes. '$Description' expected one source anchor in '$Path', found $count."
    }
}

function Assert-NewFileAvailable([string]$Destination, [string]$Marker) {
    if (-not (Test-Path -LiteralPath $Destination -PathType Leaf)) { return }
    $existing = [System.IO.File]::ReadAllText($Destination)
    if (-not $existing.Contains($Marker)) {
        throw "Preflight stopped: refusing to overwrite an existing unrelated file: $Destination"
    }
}

function Copy-NewFile([string]$Source, [string]$Destination, [string]$Marker, [string]$Description) {
    if (Test-Path -LiteralPath $Destination -PathType Leaf) {
        $existing = [System.IO.File]::ReadAllText($Destination)
        if ($existing.Contains($Marker)) {
            Write-Host "Already installed: $Description" -ForegroundColor DarkGray
            return
        }
        throw "Refusing to overwrite an existing file that is not this installer's file: $Destination"
    }
    Copy-Item -LiteralPath $Source -Destination $Destination
    Write-Host "Added: $Destination" -ForegroundColor Green
}

$Game3DRoot = [System.IO.Path]::GetFullPath($Game3DRoot)
$SpacetimeDbRoot = [System.IO.Path]::GetFullPath($SpacetimeDbRoot)

if (-not (Test-Path -LiteralPath $Game3DRoot -PathType Container)) {
    throw "Game3D root does not exist: $Game3DRoot"
}
if (-not (Test-Path -LiteralPath $SpacetimeDbRoot -PathType Container)) {
    throw "SpacetimeDB project root does not exist: $SpacetimeDbRoot"
}
foreach ($file in @('RiftWorldCommandBus.cs', 'RiftWorldAdminHud.cs', 'RiftWorldWorld3DSceneSync.cs')) {
    if (-not (Test-Path -LiteralPath (Join-Path $Game3DRoot $file) -PathType Leaf)) {
        throw "Expected Game3D integration file is missing: $(Join-Path $Game3DRoot $file)"
    }
}
if (-not (Test-Path -LiteralPath $serverSource -PathType Leaf) -or
    -not (Test-Path -LiteralPath $runtimeSource -PathType Leaf)) {
    throw 'The installer package is incomplete. Keep the Server and Source folders beside Install.'
}

$project = Get-ChildItem -LiteralPath $SpacetimeDbRoot -Filter '*.csproj' -File | Select-Object -First 1
if ($null -eq $project) {
    throw "No .csproj was found directly inside the SpacetimeDB project root: $SpacetimeDbRoot"
}

# Ensure this is the existing RiftWorld module, not an unrelated SpacetimeDB app.
# The WorldPlotAdmin table and Module partial class may live in separate source files.
$hasWorldPlotAdminTable = $false
$hasPartialModuleClass = $false
Get-ChildItem -LiteralPath $SpacetimeDbRoot -Filter '*.cs' -File -Recurse |
    Where-Object { $_.FullName -notmatch '[\\/](bin|obj|Backups?|_backups?)[\\/]' } |
    ForEach-Object {
        $raw = [System.IO.File]::ReadAllText($_.FullName)
        if ($raw -match 'Table\s*\(\s*Accessor\s*=\s*"WorldPlotAdmin"') {
            $hasWorldPlotAdminTable = $true
        }
        if ($raw -match 'static\s+partial\s+class\s+Module') {
            $hasPartialModuleClass = $true
        }
    }
if (-not $hasWorldPlotAdminTable -or -not $hasPartialModuleClass) {
    throw "Could not verify both the existing WorldPlotAdmin table and partial Module class under '$SpacetimeDbRoot'. The new server partial depends on those existing server types. Nothing has been copied."
}

# Preflight every patch and destination before changing any file. This prevents
# a late anchor mismatch from leaving half of the feature installed.
$busPreflight = Join-Path $Game3DRoot 'RiftWorldCommandBus.cs'
$hudPreflight = Join-Path $Game3DRoot 'RiftWorldAdminHud.cs'
$sceneSyncPreflight = Join-Path $Game3DRoot 'RiftWorldWorld3DSceneSync.cs'
Assert-NewFileAvailable (Join-Path $Game3DRoot 'RiftWorldAdminStudioRuntime.cs') 'RIFTWORLD_ADMIN_STUDIO_ASYNC_IDC_RUNTIME_V1'
Assert-NewFileAvailable (Join-Path $SpacetimeDbRoot 'RiftWorldAdminStudio.Module.partial.cs') 'RIFTWORLD_ADMIN_STUDIO_ASYNC_IDC_MODULE_V1'
Assert-PatchReady $busPreflight 'public sealed record AdminPublishAsyncWorldEventCommand(string EventType, string Payload);' 'RIFTWORLD_ADMIN_STUDIO_COMMANDS_V1' 'Admin Studio command records'
Assert-PatchReady $busPreflight '    World3DSceneCommitUploadCommand);' 'AdminStudioModuleDeleteCommand);' 'Admin Studio command union'
$dispatchAnchor = @'
                AdminPublishAsyncWorldEventCommand c => WithAdmin("PublishRiftWorldAsyncEvent", conn =>
                    RiftWorldAsyncIdcClient.InvokePublish(conn, c.EventType, c.Payload)),
'@
Assert-PatchReady $busPreflight $dispatchAnchor 'RIFTWORLD_ADMIN_STUDIO_COMMAND_ROUTES_V1' 'Admin Studio command routes'
Assert-PatchReady $hudPreflight 'private enum Page { Overview, World, Waves, Abilities, Logs, Layout }' 'Page.Studio' 'runtime HUD Studio page enum'
Assert-PatchReady $hudPreflight '        DrawWindow();' 'DrawWindow(world);' 'runtime HUD world argument'
Assert-PatchReady $hudPreflight '    private static void DrawWindow()' 'private static void DrawWindow(World world)' 'runtime HUD draw signature'
Assert-PatchReady $hudPreflight 'string[] labels = { "Overview", "World Rules", "Waves & Bosses", "Abilities", "Command Log", "Layout" };' '"Admin Studio"' 'runtime HUD navigation'
Assert-PatchReady $hudPreflight 'Page[] pages = { Page.Overview, Page.World, Page.Waves, Page.Abilities, Page.Logs, Page.Layout };' 'Page.Studio };' 'runtime HUD page mapping'
Assert-PatchReady $hudPreflight '            case Page.Layout: DrawLayoutEditor(content); break;' 'RIFTWORLD_ADMIN_STUDIO_RUNTIME_PAGE_V1' 'runtime HUD page renderer'
Assert-PatchReady $sceneSyncPreflight '    private static void UploadCurrentScene(World world, WorldPlotParcel plot)' 'RIFTWORLD_ADMIN_STUDIO_RUNTIME_UPLOAD_V1' 'World3D runtime upload wrapper'

Write-Host ''
Write-Host 'RIFTWORLD ADMIN STUDIO / ADDITIVE INSTALL' -ForegroundColor Cyan
Write-Host "Game3D:     $Game3DRoot"
Write-Host "SpacetimeDB: $SpacetimeDbRoot"
Write-Host 'No existing integration files will be deleted.' -ForegroundColor Yellow
Write-Host ''

# New files are copy-once. Existing files with unrelated contents are never replaced.
Copy-NewFile $runtimeSource (Join-Path $Game3DRoot 'RiftWorldAdminStudioRuntime.cs') `
    'RIFTWORLD_ADMIN_STUDIO_ASYNC_IDC_RUNTIME_V1' 'runtime Admin Studio renderer'
Copy-NewFile $serverSource (Join-Path $SpacetimeDbRoot 'RiftWorldAdminStudio.Module.partial.cs') `
    'RIFTWORLD_ADMIN_STUDIO_ASYNC_IDC_MODULE_V1' 'SpacetimeDB Admin Studio module partial'

# Add command records without replacing any existing C# 15 command-union cases.
$bus = Join-Path $Game3DRoot 'RiftWorldCommandBus.cs'
$old = 'public sealed record AdminPublishAsyncWorldEventCommand(string EventType, string Payload);'
$new = @'
public sealed record AdminPublishAsyncWorldEventCommand(string EventType, string Payload);

// RIFTWORLD_ADMIN_STUDIO_COMMANDS_V1
public sealed record AdminStudioModuleUpsertCommand(string ModuleId, string Title, string Description, string ViewId, uint SortOrder, bool Enabled, string ConfigJson);
public sealed record AdminStudioModuleSetEnabledCommand(string ModuleId, bool Enabled);
public sealed record AdminStudioModuleDeleteCommand(string ModuleId);
'@
Replace-ExactlyOnce $bus $old $new 'Admin Studio C# 15 command records' 'RIFTWORLD_ADMIN_STUDIO_COMMANDS_V1'

$old = '    World3DSceneCommitUploadCommand);'
$new = @'
    World3DSceneCommitUploadCommand,
    AdminStudioModuleUpsertCommand,
    AdminStudioModuleSetEnabledCommand,
    AdminStudioModuleDeleteCommand);
'@
Replace-ExactlyOnce $bus $old $new 'Admin Studio command union cases' 'AdminStudioModuleDeleteCommand);'

$old = @'
                AdminPublishAsyncWorldEventCommand c => WithAdmin("PublishRiftWorldAsyncEvent", conn =>
                    RiftWorldAsyncIdcClient.InvokePublish(conn, c.EventType, c.Payload)),
'@
$new = @'
                AdminPublishAsyncWorldEventCommand c => WithAdmin("PublishRiftWorldAsyncEvent", conn =>
                    RiftWorldAsyncIdcClient.InvokePublish(conn, c.EventType, c.Payload)),

                // RIFTWORLD_ADMIN_STUDIO_COMMAND_ROUTES_V1
                AdminStudioModuleUpsertCommand c => WithAdmin("AdminStudio.UpsertModule", conn =>
                    InvokeGeneratedReducer(conn, "UpsertRiftWorldAdminStudioModule",
                        c.ModuleId, c.Title, c.Description, c.ViewId, c.SortOrder, c.Enabled, c.ConfigJson)),
                AdminStudioModuleSetEnabledCommand c => WithAdmin("AdminStudio.SetModuleEnabled", conn =>
                    InvokeGeneratedReducer(conn, "SetRiftWorldAdminStudioModuleEnabled", c.ModuleId, c.Enabled)),
                AdminStudioModuleDeleteCommand c => WithAdmin("AdminStudio.DeleteModule", conn =>
                    InvokeGeneratedReducer(conn, "DeleteRiftWorldAdminStudioModule", c.ModuleId)),
'@
Replace-ExactlyOnce $bus $old $new 'Admin Studio shared-connection command routes' 'RIFTWORLD_ADMIN_STUDIO_COMMAND_ROUTES_V1'

# Extend the current player/runtime HUD. The existing F8, drag, resize, layout,
# player pages, editor pages and all existing game draw calls remain intact.
$hud = Join-Path $Game3DRoot 'RiftWorldAdminHud.cs'
Replace-ExactlyOnce $hud 'private enum Page { Overview, World, Waves, Abilities, Logs, Layout }' `
    'private enum Page { Overview, World, Waves, Abilities, Logs, Layout, Studio }' `
    'runtime HUD Studio page enum' 'Page.Studio'
Replace-ExactlyOnce $hud '        DrawWindow();' '        DrawWindow(world);' `
    'pass current game world into runtime HUD page' 'DrawWindow(world);'
Replace-ExactlyOnce $hud '    private static void DrawWindow()' '    private static void DrawWindow(World world)' `
    'runtime HUD draw method receives current world' 'private static void DrawWindow(World world)'
Replace-ExactlyOnce $hud 'string[] labels = { "Overview", "World Rules", "Waves & Bosses", "Abilities", "Command Log", "Layout" };' `
    'string[] labels = { "Overview", "World Rules", "Waves & Bosses", "Abilities", "Command Log", "Layout", "Admin Studio" };' `
    'add Admin Studio navigation item' '"Admin Studio"'
Replace-ExactlyOnce $hud 'Page[] pages = { Page.Overview, Page.World, Page.Waves, Page.Abilities, Page.Logs, Page.Layout };' `
    'Page[] pages = { Page.Overview, Page.World, Page.Waves, Page.Abilities, Page.Logs, Page.Layout, Page.Studio };' `
    'add Admin Studio page mapping' 'Page.Studio };'
$old = '            case Page.Layout: DrawLayoutEditor(content); break;'
$new = @'
            case Page.Layout: DrawLayoutEditor(content); break;
            // RIFTWORLD_ADMIN_STUDIO_RUNTIME_PAGE_V1
            case Page.Studio: Game3D.RiftWorldAdminStudioRuntime.DrawPage(content, world); break;
'@
Replace-ExactlyOnce $hud $old $new 'render Admin Studio inside the existing play-mode HUD' 'RIFTWORLD_ADMIN_STUDIO_RUNTIME_PAGE_V1'

# Expose the current uploader to the play-mode module without duplicating its
# serializer/chunking/outbox implementation.
$sceneSync = Join-Path $Game3DRoot 'RiftWorldWorld3DSceneSync.cs'
$old = '    private static void UploadCurrentScene(World world, WorldPlotParcel plot)'
$new = @'
    // RIFTWORLD_ADMIN_STUDIO_RUNTIME_UPLOAD_V1
    public static string RuntimeStatus => _status;
    public static void UploadFromRuntime(World world, WorldPlotParcel plot) => UploadCurrentScene(world, plot);

    private static void UploadCurrentScene(World world, WorldPlotParcel plot)
'@
Replace-ExactlyOnce $sceneSync $old $new 'expose existing World3D uploader to runtime module' 'RIFTWORLD_ADMIN_STUDIO_RUNTIME_UPLOAD_V1'

Write-Host ''
Write-Host 'INSTALLATION PATCHES APPLIED.' -ForegroundColor Green
Write-Host 'Existing source files were backed up before modification; no existing integration or generated binding was removed.' -ForegroundColor Green
Write-Host ''
Write-Host 'NEXT STEPS (NOT RUN AUTOMATICALLY):' -ForegroundColor Cyan
Write-Host '1. Build the existing SpacetimeDB module with the new RiftWorldAdminStudio.Module.partial.cs included.'
Write-Host '2. Publish to the intended database only after reviewing the module build output.'
Write-Host '3. Regenerate the existing WorldStreamCSharpBindings output folder using your project''s normal SpacetimeDB C# generation command.'
Write-Host '4. Build Game3D. The new runtime page is inside the existing F8 Admin HUD under Admin Studio.'
Write-Host '5. Verify the module manifest table and reducer callbacks with a second client before enabling production edits.'
Write-Host ''
Write-Host 'IMPORTANT: this installs the in-play-mode admin control surface and server-backed module manifest. It does not yet connect a physical gate collision trigger; the Gate page explicitly reports that remaining enforcement step.' -ForegroundColor Yellow
