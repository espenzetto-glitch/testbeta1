[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$RepoRoot
)

$ErrorActionPreference = 'Stop'

function Resolve-ProjectRoot([string]$InputRoot) {
    $candidate = (Resolve-Path -LiteralPath $InputRoot).Path
    if (Test-Path -LiteralPath (Join-Path $candidate 'samples\Game3D\Game3D.csproj')) {
        return $candidate
    }
    $nested = Join-Path $candidate 'Ny mappe (49)'
    if (Test-Path -LiteralPath (Join-Path $nested 'samples\Game3D\Game3D.csproj')) {
        return $nested
    }
    throw "Could not find samples\Game3D\Game3D.csproj under RepoRoot: $InputRoot"
}

function Replace-Once([string]$Text, [string]$Old, [string]$New, [string]$Label) {
    $count = ([regex]::Matches($Text, [regex]::Escape($Old))).Count
    if ($count -ne 1) {
        throw "Patch anchor '$Label' matched $count times; expected exactly once. No ambiguous replacement was made."
    }
    return $Text.Replace($Old, $New)
}

function Write-Utf8([string]$Path, [string]$Content) {
    $utf8 = New-Object System.Text.UTF8Encoding($true)
    [System.IO.File]::WriteAllText($Path, $Content, $utf8)
}

$ProjectRoot = Resolve-ProjectRoot $RepoRoot
$Game3D = Join-Path $ProjectRoot 'samples\Game3D'
$IntegrationPath = Join-Path $Game3D 'WorldPlotsGame3DIntegration.cs'
$AdminScriptPath = Join-Path $Game3D 'RiftWorldAdmin\RiftWorldAdminEditorScript.cs'
$DebuggerPath = Join-Path $Game3D 'WorldPlotPhysicalDebugger.cs'
$DispatcherPath = Join-Path $Game3D 'Game3DWorldPlotCommandDispatcher.cs'
$UnionPath = Join-Path $ProjectRoot 'WorldPlotSystem\Core\WorldPlotCommand.cs'

foreach ($path in @($IntegrationPath, $AdminScriptPath, $DispatcherPath, $UnionPath)) {
    if (-not (Test-Path -LiteralPath $path)) { throw "Required file not found: $path" }
}

$integration = [System.IO.File]::ReadAllText($IntegrationPath)
$admin = [System.IO.File]::ReadAllText($AdminScriptPath)
$integrationNewLine = if ($integration.Contains("`r`n")) { "`r`n" } else { "`n" }
$adminNewLine = if ($admin.Contains("`r`n")) { "`r`n" } else { "`n" }
$integration = $integration.Replace("`r`n", "`n")
$admin = $admin.Replace("`r`n", "`n")
$union = [System.IO.File]::ReadAllText($UnionPath)

if ($integration -notmatch 'WorldPlotCommandBridge' -or $integration -notmatch 'DispatchCommand\(new') {
    throw 'The C# 15 WorldPlot command bridge integration was not detected. Install WorldPlotCSharp15PerPlotScenes first.'
}
if ($union -notmatch 'OpenPlotScene') {
    throw 'OpenPlotScene is missing from WorldPlotCommand.cs. The previous per-plot scene integration is required.'
}

$alreadyInstalled = $admin.Contains('Page.PlotMarketplace') -and
                    $integration.Contains('DrawDebuggerPanel') -and
                    (Test-Path -LiteralPath $DebuggerPath)
if ($alreadyInstalled) {
    Write-Host 'Marketplace and physical debugger are already installed. No files were changed.' -ForegroundColor Yellow
    exit 0
}

$timestamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$backupRoot = Join-Path $ProjectRoot ("Backups\WorldPlotMarketplacePhysicalDebugger-$timestamp")
New-Item -ItemType Directory -Path $backupRoot -Force | Out-Null
Copy-Item -LiteralPath $IntegrationPath -Destination (Join-Path $backupRoot 'WorldPlotsGame3DIntegration.cs')
Copy-Item -LiteralPath $AdminScriptPath -Destination (Join-Path $backupRoot 'RiftWorldAdminEditorScript.cs')
if (Test-Path -LiteralPath $DebuggerPath) {
    Copy-Item -LiteralPath $DebuggerPath -Destination (Join-Path $backupRoot 'WorldPlotPhysicalDebugger.cs')
}

# Integration file: retain the existing marketplace panel and expose a dedicated debugger panel.
if (-not $integration.Contains('private static EditorApi? _lastEditor;')) {
    $integration = Replace-Once $integration `
        '    private static string _activeScene = "MainScene";' `
        ('    private static EditorApi? _lastEditor;' + "`n" + '    private static string _activeScene = "MainScene";') `
        'remember last editor instance'
}

if (-not $integration.Contains('_lastEditor = editor;')) {
    $integration = Replace-Once $integration `
        ('        if (editor is null || !RiftWorldAdminSession.IsSubscribed)' + "`n" + '            return;') `
        ('        if (editor is null)' + "`n" + '            return;' + "`n" + '        _lastEditor = editor;' + "`n" + '        if (!RiftWorldAdminSession.IsSubscribed)' + "`n" + '            return;') `
        'remember editor before subscription check'
}

if (-not $integration.Contains('public static void DrawDebuggerPanel(PanelBuilder ui)')) {
    $debugPanelMethod = @'
    /// <summary>Dedicated 3D physical debugger page for database-backed plot scenes.</summary>
    public static void DrawDebuggerPanel(PanelBuilder ui)
    {
        ui.Heading("RIFTWORLD  /  PLOT PHYSICAL DEBUGGER");
        ui.Dim("INSPECT NATIVE SCENES, WORLDMAP CELLS, STREAMING STATE, BOUNDS AND DATABASE OBJECT POSITIONS");

        EditorApi? editor = _lastEditor;
        DbConnection? connection = RiftWorldAdminSession.Connection;
        if (editor is null)
        {
            ui.Dim("Open the Game3D editor and wait for RiftWorldAdminEditorScript to register.");
            return;
        }
        if (connection is null || !RiftWorldAdminSession.IsSubscribed)
        {
            ui.Dim("Waiting for the existing RiftWorld admin/editor database subscription.");
            return;
        }

        List<WorldPlotParcel> plots = connection.Db.WorldPlotParcel.Iter()
            .OrderBy(p => p.SceneId, StringComparer.OrdinalIgnoreCase)
            .ThenBy(p => p.PlotId, StringComparer.OrdinalIgnoreCase)
            .ToList();

        int forSale = plots.Count(p => p.IsForSale && !p.Owned && !p.IsLocked);
        int owned = plots.Count(p => p.Owned);
        int locked = plots.Count(p => p.IsLocked);
        ui.Label($"TOTAL PLOTS  {plots.Count}  ·  FOR SALE  {forSale}  ·  OWNED  {owned}  ·  LOCKED  {locked}");
        ui.Label("EDITOR SCENE  " + SceneManager.CurrentName);

        if (plots.Count == 0)
        {
            ui.Dim("No WorldPlotParcel rows are currently subscribed.");
            return;
        }

        WorldPlotParcel? selected = plots.FirstOrDefault(p =>
            string.Equals(p.PlotId, _selectedPlotId, StringComparison.Ordinal));
        if (selected is null)
        {
            selected = plots[0];
            _selectedPlotId = selected.PlotId;
        }

        ui.Separator();
        ui.Heading("PLOT / SCENE SELECTOR");
        foreach (WorldPlotParcel plot in plots.Take(40))
        {
            string state = plot.Owned ? "OWNED" : plot.IsLocked ? "LOCKED" : plot.IsForSale ? "FOR SALE" : "NOT LISTED";
            ui.Label($"{plot.PlotId}  ·  {plot.SceneId}  ·  {state}");
            if (ui.Button("INSPECT  " + plot.PlotId))
                _selectedPlotId = plot.PlotId;
        }

        selected = plots.FirstOrDefault(p => string.Equals(p.PlotId, _selectedPlotId, StringComparison.Ordinal));
        if (selected is not null)
            WorldPlotPhysicalDebugger.DrawPanel(ui, editor.World, connection, selected,
                plotId => DispatchCommand(new OpenPlotScene(plotId)));
    }

'@
    $integration = Replace-Once $integration `
        '    private static void DrawSelectedPlot(PanelBuilder ui, WorldPlotParcel plot, DbConnection adminConnection)' `
        ($debugPanelMethod + '    private static void DrawSelectedPlot(PanelBuilder ui, WorldPlotParcel plot, DbConnection adminConnection)') `
        'add dedicated physical debugger page'
}

# Admin editor: add first-class toolbar, command and manager navigation for marketplace + debugger.
if (-not $admin.Contains('Page.PlotMarketplace')) {
    $enumOld = '    private enum Page { Overview, World, Abilities, Players, Monsters, Rifts, Inventory, Events, WorldStream }'
    $enumNew = '    private enum Page { Overview, World, Abilities, Players, Monsters, Rifts, Inventory, Events, WorldStream, PlotMarketplace, PlotDebugger }'
    $admin = Replace-Once $admin $enumOld $enumNew 'extend manager pages'

    $toolbarOld = @'
        editor.AddToolbarButton("RiftWorld", _ =>
        {
            _page = Page.Overview;
            ReSelectAdminObject();
            editor.Say("RiftWorld Manager opened.");
        });
'@
    $toolbarNew = $toolbarOld + @'
        editor.AddToolbarButton("Plots", _ =>
        {
            _page = Page.PlotMarketplace;
            ReSelectAdminObject();
            editor.Say("World Plot Marketplace opened.");
        });
        editor.AddCommand("RiftWorld Manager / Plot Marketplace", _ => _page = Page.PlotMarketplace);
        editor.AddCommand("RiftWorld Manager / Plot Physical Debugger", _ => _page = Page.PlotDebugger);
'@
    $admin = Replace-Once $admin $toolbarOld $toolbarNew 'add plot toolbar and commands'

    $navOld = @'
        nav = ui.Buttons("WORLDSTREAM  /  SCENE SYNC");
        if (nav >= 0) _page = Page.WorldStream;
        ui.Separator();
'@
    $navNew = @'
        nav = ui.Buttons("WORLDSTREAM  /  SCENE SYNC");
        if (nav >= 0) _page = Page.WorldStream;
        nav = ui.Buttons("PLOT MARKETPLACE", "PHYSICAL DEBUGGER");
        if (nav == 0) _page = Page.PlotMarketplace;
        if (nav == 1) _page = Page.PlotDebugger;
        ui.Separator();
'@
    $admin = Replace-Once $admin $navOld $navNew 'add visible plot manager navigation'

    $switchOld = @'
            case Page.WorldStream: EditorExtensions.DrawAdminManagerPage("WORLDSTREAM", ui); break;
        }
'@
    $switchNew = @'
            case Page.WorldStream: EditorExtensions.DrawAdminManagerPage("WORLDSTREAM", ui); break;
            case Page.PlotMarketplace: WorldPlotsGame3DIntegration.DrawPanel(ui); break;
            case Page.PlotDebugger: WorldPlotsGame3DIntegration.DrawDebuggerPanel(ui); break;
        }
'@
    $admin = Replace-Once $admin $switchOld $switchNew 'wire marketplace and debugger page renderers'
}

$sourcePath = Join-Path $PSScriptRoot '..\Source\WorldPlotPhysicalDebugger.cs'
if (-not (Test-Path -LiteralPath $sourcePath)) { throw "Package source file missing: $sourcePath" }
$debugSource = [System.IO.File]::ReadAllText((Resolve-Path -LiteralPath $sourcePath).Path)

# Restore each source file's original line-ending convention before writing.
$integration = $integration.Replace("`n", $integrationNewLine)
$admin = $admin.Replace("`n", $adminNewLine)

# Commit source changes only after all exact-anchor transformations succeeded in memory.
Write-Utf8 $IntegrationPath $integration
Write-Utf8 $AdminScriptPath $admin
Write-Utf8 $DebuggerPath $debugSource

Write-Host 'Installed the Plot Marketplace and Physical World Debugger.' -ForegroundColor Green
Write-Host "Backups: $backupRoot"
Write-Host 'New editor access: toolbar button "Plots", manager page "PLOT MARKETPLACE", and manager page "PHYSICAL DEBUGGER".'
Write-Host 'Marketplace reuses the existing WorldPlot command bridge and database subscriptions.'
Write-Host 'Debugger adds runtime-only 3D plot boundary boxes and database object markers; it does not write debug geometry into scene files.'
Write-Host 'No existing database schema, reducer binding, player connection, or prior integration code was removed.'
