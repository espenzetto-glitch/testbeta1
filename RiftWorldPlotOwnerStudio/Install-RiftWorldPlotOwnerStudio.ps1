[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$RepoRoot
)

$ErrorActionPreference = 'Stop'
$RepoRoot = [System.IO.Path]::GetFullPath($RepoRoot)
$Game3D = Join-Path $RepoRoot 'Ny mappe (49)\samples\Game3D'
$GameUiPath = Join-Path $Game3D 'GameUi.cs'
$StudioPath = Join-Path $Game3D 'RiftWorldPlotOwnerStudio.cs'
$SourceStudioPath = Join-Path $PSScriptRoot 'RiftWorldPlotOwnerStudio.cs'
$CommandBusPath = Join-Path $Game3D 'RiftWorldCommandBus.cs'
$BackupRoot = Join-Path $RepoRoot ('_RiftWorldPlotOwnerStudioBackups\' + (Get-Date -Format 'yyyyMMdd-HHmmss'))

function Assert-Contains([string]$Text, [string]$Needle, [string]$Description) {
    if (-not $Text.Contains($Needle)) {
        throw "Required source anchor not found: $Description. No source file has been modified."
    }
}

if (-not (Test-Path -LiteralPath $GameUiPath)) { throw "GameUi.cs not found: $GameUiPath" }
if (-not (Test-Path -LiteralPath $SourceStudioPath)) { throw "Bundled RiftWorldPlotOwnerStudio.cs not found: $SourceStudioPath" }
if (-not (Test-Path -LiteralPath $CommandBusPath)) { throw "RiftWorldCommandBus.cs not found: $CommandBusPath" }

$gameUi = [System.IO.File]::ReadAllText($GameUiPath)
$lineEnding = if ($gameUi.Contains("`r`n")) { "`r`n" } else { "`n" }
$commandBus = [System.IO.File]::ReadAllText($CommandBusPath)
$studioSource = [System.IO.File]::ReadAllText($SourceStudioPath)

# Verify the existing typed owner routes before installing a UI that uses them.
Assert-Contains $commandBus 'WorldPlotGateEnsureCommand' 'owner gate ensure command'
Assert-Contains $commandBus 'WorldPlotGateConfigureCommand' 'owner gate configure command'
Assert-Contains $commandBus 'WorldPlotGateUpsertRuleCommand' 'owner gate rule command'
Assert-Contains $commandBus 'WorldPlotOperationCommand' 'nested C# 15 WorldPlot command route'

if ($gameUi.Contains('RIFTWORLD_PLOT_OWNER_STUDIO_UI_V1')) {
    Write-Host 'Owner Studio UI markers already exist in GameUi.cs.' -ForegroundColor Yellow
    if (Test-Path -LiteralPath $StudioPath) {
        Write-Host 'Nothing to do. The owner studio source is already installed.' -ForegroundColor Green
        return
    }
    throw 'GameUi.cs has installation markers but RiftWorldPlotOwnerStudio.cs is missing. Restore it from the previous backup before retrying.'
}

# Refuse to overwrite an existing untracked source file.
if (Test-Path -LiteralPath $StudioPath) {
    throw "A file already exists at $StudioPath. It was not overwritten. Move it aside or compare it before retrying."
}

$oldPlayerWindow = 'Add("player", 280, 74, false);'
$oldPlayerDefault = 'case "player": w.X = sw / 2f - 290; w.Y = 10; break;'
$oldTargetDefault = 'case "target": w.X = sw / 2f + 10; w.Y = 10; break;'
$oldGateAnchor = '    private static void OnPhysicalPlotGateAdmissionRequested(ScenePortal portal)'
$oldLogoutAnchor = '        if (_logoutReq) { _logoutReq = false; DoLogout(net); }'

Assert-Contains $gameUi $oldPlayerWindow 'existing player HUD window registration'
Assert-Contains $gameUi $oldPlayerDefault 'existing player HUD window placement'
Assert-Contains $gameUi $oldTargetDefault 'existing target HUD window placement'
Assert-Contains $gameUi $oldGateAnchor 'existing physical gate admission callback'
Assert-Contains $gameUi $oldLogoutAnchor 'existing GameUi frame end'
Assert-Contains $gameUi 'void DrawPlayerFrame(PlayerCharacter me)' 'existing player stats HUD renderer'

$updated = $gameUi
$updated = $updated.Replace(
    $oldPlayerWindow,
    'Add("player", 340, 96, false); // RIFTWORLD_PLAYER_FULL_STATS_HUD_V1')
$updated = $updated.Replace(
    $oldPlayerDefault,
    'case "player": w.X = sw / 2f - 320; w.Y = 10; break;')
$updated = $updated.Replace(
    $oldTargetDefault,
    'case "target": w.X = sw / 2f + 40; w.Y = 10; break;')

# Keep the owner editor modal: underlying GameUi windows must not also consume
# clicks, drag events or gameplay hotkeys while the mini editor is open.
$oldHit = '    bool Hit(Rectangle r) => Rl.CheckCollisionPointRec(_m, r);'
$oldDragCall = '        HandleDrag(sw, sh);'
$oldEditHotkey = '        if (Rl.IsKeyPressed(KeyboardKey.F9)) _edit = !_edit;'
$oldAdminHotkey = '        if (admin && Rl.IsKeyPressed(KeyboardKey.F10)) _admin = !_admin;'
$oldSpellHotkey = '        if (inWorld && _rebind < 0 && Rl.IsKeyPressed(KeyboardKey.B)) _spell = !_spell;'
$oldGameplayKeys = '                else if (!_chatFocus) HandleKeys(net, me!);'
$oldRebindGuard = '                if (_rebind >= 0)'
$oldEditOverlay = '        if (_edit) DrawEditOverlay(sw, sh);'
$oldPlayerWindows = @(
    '            Begin(_w["player"]); DrawPlayerFrame(me!); End();',
    '            Begin(_w["target"]); DrawTargetFrame(net, me!); End();',
    '            Begin(_w["bar"]); DrawActionBar(net, me!); End();',
    '            Begin(_w["chat"]); DrawChat(net); End();',
    '            ProcessPendingPlotGateEntry(net);',
    '            if (_plots) { Begin(_w["plots"]); DrawPlotMarketplace(net, me!); End(); }',
    '            if (_spell) { Begin(_w["spell"]); DrawSpellbook(net, me!, learned); End(); }'
) -join $lineEnding
$oldAdminDraw = '        if (_admin) { Begin(_w["admin"]); DrawAdmin(net); End(); }'
Assert-Contains $updated $oldHit 'GameUi hit-test helper for modal owner editor'
Assert-Contains $updated $oldDragCall 'GameUi window drag dispatch'
Assert-Contains $updated $oldEditHotkey 'GameUi edit hotkey'
Assert-Contains $updated $oldAdminHotkey 'GameUi admin hotkey'
Assert-Contains $updated $oldSpellHotkey 'GameUi spellbook hotkey'
Assert-Contains $updated $oldGameplayKeys 'GameUi gameplay key handler'
Assert-Contains $updated $oldRebindGuard 'GameUi key-rebind capture'
Assert-Contains $updated $oldEditOverlay 'GameUi edit-layout overlay'
Assert-Contains $updated $oldPlayerWindows 'GameUi player-window render block'
Assert-Contains $updated $oldAdminDraw 'GameUi admin window render block'

$updated = $updated.Replace($oldHit, '    bool Hit(Rectangle r) => !RiftWorldPlotOwnerStudio.IsOpen && Rl.CheckCollisionPointRec(_m, r);')
$updated = $updated.Replace($oldDragCall, '        if (!RiftWorldPlotOwnerStudio.IsOpen) HandleDrag(sw, sh);')
$updated = $updated.Replace($oldEditHotkey, '        if (!RiftWorldPlotOwnerStudio.IsOpen && Rl.IsKeyPressed(KeyboardKey.F9)) _edit = !_edit;')
$updated = $updated.Replace($oldAdminHotkey, '        if (!RiftWorldPlotOwnerStudio.IsOpen && admin && Rl.IsKeyPressed(KeyboardKey.F10)) _admin = !_admin;')
$updated = $updated.Replace($oldSpellHotkey, '        if (!RiftWorldPlotOwnerStudio.IsOpen && inWorld && _rebind < 0 && Rl.IsKeyPressed(KeyboardKey.B)) _spell = !_spell;')
$updated = $updated.Replace($oldGameplayKeys, '                else if (!_chatFocus && !RiftWorldPlotOwnerStudio.IsOpen) HandleKeys(net, me!);')
$updated = $updated.Replace($oldRebindGuard, '                if (_rebind >= 0 && !RiftWorldPlotOwnerStudio.IsOpen)')
$updated = $updated.Replace($oldEditOverlay, '        if (_edit && !RiftWorldPlotOwnerStudio.IsOpen) DrawEditOverlay(sw, sh);')
$newPlayerWindows = @(
    '            Begin(_w["player"]); DrawPlayerFrame(me!); End();',
    '            if (!RiftWorldPlotOwnerStudio.IsOpen)',
    '            {',
    '                Begin(_w["target"]); DrawTargetFrame(net, me!); End();',
    '                Begin(_w["bar"]); DrawActionBar(net, me!); End();',
    '                Begin(_w["chat"]); DrawChat(net); End();',
    '            }',
    '            ProcessPendingPlotGateEntry(net);',
    '            if (!RiftWorldPlotOwnerStudio.IsOpen && _plots) { Begin(_w["plots"]); DrawPlotMarketplace(net, me!); End(); }',
    '            if (!RiftWorldPlotOwnerStudio.IsOpen && _spell) { Begin(_w["spell"]); DrawSpellbook(net, me!, learned); End(); }'
) -join $lineEnding
$updated = $updated.Replace($oldPlayerWindows, $newPlayerWindows)
$updated = $updated.Replace($oldAdminDraw, '        if (_admin && !RiftWorldPlotOwnerStudio.IsOpen) { Begin(_w["admin"]); DrawAdmin(net); End(); }')

$playerFramePattern = '(?s)    void DrawPlayerFrame\(PlayerCharacter me\)\s*\{.*?\r?\n    \}\r?\n\r?\n    void DrawTargetFrame'
$playerFrameReplacement = @'
    // RIFTWORLD_PLAYER_FULL_STATS_HUD_V1
    // The PlayerCharacter schema currently supplies every value shown here:
    // name, class, level, health, max health, total XP, gold and world X/Y.
    void DrawPlayerFrame(PlayerCharacter me)
    {
        Panel(new Rectangle(0, 0, 340, 96), null);
        Rl.DrawText(me.Name + "  -  Lv " + me.Level + " " + me.ClassName, 10, 8, 16, CGold);
        Bar(new Rectangle(10, 30, 320, 16), me.Health / (float)Math.Max(1u, me.MaxHealth), CGreen,
            me.Health + " / " + me.MaxHealth + " HP");
        Rl.DrawText("XP " + me.Experience.ToString(CultureInfo.InvariantCulture) +
            "    GOLD " + me.Gold.ToString("N0", CultureInfo.InvariantCulture), 10, 52, 14, CTxt);
        Rl.DrawText("WORLD POSITION  X " + me.X + "   Y " + me.Y, 10, 74, 12, CDim);
    }

    void DrawTargetFrame
'@
$updated2 = [System.Text.RegularExpressions.Regex]::Replace($updated, $playerFramePattern, $playerFrameReplacement, 1)
if ($updated2 -eq $updated) {
    throw 'Could not safely extend DrawPlayerFrame. No source file has been modified.'
}
$updated = $updated2

$gateEntryMethod = @'
    // RIFTWORLD_PLOT_OWNER_STUDIO_GATE_ENTRY_V1
    /// <summary>Uses the existing player connection and normal server gate admission flow.</summary>
    public static void RequestPlotGateEntryFromOwnerStudio(string plotId, string sceneId)
    {
        _physicalGateUi?.BeginOwnerStudioPlotEntry(plotId, sceneId);
    }

    private void BeginOwnerStudioPlotEntry(string plotId, string sceneId)
    {
        NetClient? net = NetClient.Current;
        plotId = (plotId ?? string.Empty).Trim();
        sceneId = (sceneId ?? string.Empty).Trim();

        if (plotId.Length == 0 || sceneId.Length == 0)
        {
            Say("PLOT GATE ERROR: plot ID and scene ID are required.");
            return;
        }
        if (_plotGateEntryPending)
        {
            Say("Another plot-entry request is already pending.");
            return;
        }
        if (net is null || !net.Ready || net.Conn is null)
        {
            Say("Connect to RiftWorld before requesting plot entry.");
            return;
        }

        WorldPlotParcel? plot = net.Conn.Db.WorldPlotParcel.Iter()
            .FirstOrDefault(p => string.Equals(p.PlotId, plotId, StringComparison.Ordinal));
        if (plot is null || !plot.Owned ||
            !string.Equals(plot.Owner.ToString(), net.Identity, StringComparison.OrdinalIgnoreCase))
        {
            Say("PLOT GATE BLOCKED: the current identity is not the subscribed plot owner.");
            return;
        }
        if (!string.Equals(SceneManager.NameOf(plot.SceneId), SceneManager.NameOf(sceneId), StringComparison.OrdinalIgnoreCase))
        {
            Say("PLOT GATE BLOCKED: requested scene does not match the server plot record.");
            return;
        }
        if (!SceneManager.Exists(sceneId) || !SceneManager.BuildScenes.Any(s =>
            string.Equals(s, sceneId, StringComparison.OrdinalIgnoreCase)))
        {
            Say("PLOT GATE BLOCKED: the plot scene is missing or not in Build Settings.");
            return;
        }

        _plotGateEntryPending = true;
        _physicalGateEntryPending = false;
        _pendingPlotGatePlotId = plotId;
        _pendingPlotGateSceneId = sceneId;
        _pendingPlotGateStartedUtc = DateTime.UtcNow;

        global::Game3D.RiftWorldCommandResult request =
            global::Game3D.RiftWorldCommandBus.Dispatch(
                new global::Game3D.WorldPlotGateAdmissionCommand(plotId));
        if (!request.Accepted)
        {
            _plotGateEntryPending = false;
            _pendingPlotGatePlotId = string.Empty;
            _pendingPlotGateSceneId = string.Empty;
            Say("PLOT GATE REQUEST FAILED: " + request.Message);
        }
        else
        {
            Say("Checking plot owner admission with the RiftWorld server...");
        }
    }

'@
$updated = $updated.Replace($oldGateAnchor, $gateEntryMethod + $oldGateAnchor)
$updated = $updated.Replace(
    $oldLogoutAnchor,
    $oldLogoutAnchor + $lineEnding + $lineEnding + '        // RIFTWORLD_PLOT_OWNER_STUDIO_UI_V1' + $lineEnding + '        // RIFTWORLD_PLOT_OWNER_STUDIO_CALL_V1' + $lineEnding + '        RiftWorldPlotOwnerStudio.Draw(net);')

# Verify every patch landed once before touching disk.
Assert-Contains $updated 'RIFTWORLD_PLAYER_FULL_STATS_HUD_V1' 'expanded persistent player HUD marker'
Assert-Contains $updated 'RIFTWORLD_PLOT_OWNER_STUDIO_GATE_ENTRY_V1' 'owner gate-entry bridge marker'
Assert-Contains $updated 'RIFTWORLD_PLOT_OWNER_STUDIO_UI_V1' 'owner studio installation marker'
Assert-Contains $updated 'RIFTWORLD_PLOT_OWNER_STUDIO_CALL_V1' 'owner studio frame call marker'
Assert-Contains $updated 'bool Hit(Rectangle r) => !RiftWorldPlotOwnerStudio.IsOpen' 'modal input guard for underlying GameUi controls'

New-Item -ItemType Directory -Path $BackupRoot -Force | Out-Null
$gameUiBackup = Join-Path $BackupRoot 'GameUi.cs'
Copy-Item -LiteralPath $GameUiPath -Destination $gameUiBackup -Force

$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$studioCreated = $false
try {
    [System.IO.File]::WriteAllText($GameUiPath, $updated, $utf8NoBom)
    [System.IO.File]::WriteAllText($StudioPath, $studioSource, $utf8NoBom)
    $studioCreated = $true

    Write-Host ''
    Write-Host 'RIFTWORLD PLOT OWNER STUDIO INSTALLED.' -ForegroundColor Green
    Write-Host "Backup: $gameUiBackup"
    Write-Host "Added:  $StudioPath"
    Write-Host 'Owner Studio opens automatically after the database confirms a plot purchase.'
    Write-Host 'F11 reopens/closes the owner panel for plots already owned.'
    Write-Host 'Player HUD now shows name, class, level, HP, total XP, gold and world X/Y.'
    Write-Host 'No database, subscription, connection or existing integration was replaced.'
    Write-Host ''
    Write-Host 'Next: build Game3D. Do not deploy the backend as part of this client install.' -ForegroundColor Yellow
}
catch {
    Copy-Item -LiteralPath $gameUiBackup -Destination $GameUiPath -Force
    if ($studioCreated -and (Test-Path -LiteralPath $StudioPath)) {
        Remove-Item -LiteralPath $StudioPath -Force
    }
    throw
}
