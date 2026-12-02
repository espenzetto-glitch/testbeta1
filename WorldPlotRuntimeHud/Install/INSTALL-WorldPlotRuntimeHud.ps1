[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string] $RepoRoot
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$RepoRoot = [System.IO.Path]::GetFullPath($RepoRoot)
$GameRoot = Join-Path $RepoRoot 'Ny mappe (49)'
if (-not (Test-Path (Join-Path $GameRoot 'samples\Game3D\GameUi.cs'))) {
    if (Test-Path (Join-Path $RepoRoot 'samples\Game3D\GameUi.cs')) {
        $GameRoot = $RepoRoot
    }
}

$GameUiPath = Join-Path $GameRoot 'samples\Game3D\GameUi.cs'
if (-not (Test-Path -LiteralPath $GameUiPath)) {
    throw "Could not find GameUi.cs. Expected: $GameUiPath"
}

$Original = [System.IO.File]::ReadAllText($GameUiPath)
if ($Original.Contains('// WORLD PLOTS / RUNTIME HUD BEGIN')) {
    Write-Host 'World Plots runtime HUD is already installed. No files changed.' -ForegroundColor Yellow
    exit 0
}

# Normalize only for anchor matching. Restore the original newline style on write.
$Newline = if ($Original.Contains("`r`n")) { "`r`n" } else { "`n" }
$Text = $Original.Replace("`r`n", "`n").Replace("`r", "`n")

function Replace-One {
    param(
        [Parameter(Mandatory = $true)][string] $Source,
        [Parameter(Mandatory = $true)][string] $Old,
        [Parameter(Mandatory = $true)][string] $New,
        [Parameter(Mandatory = $true)][string] $Label
    )
    $count = ([regex]::Matches($Source, [regex]::Escape($Old))).Count
    if ($count -ne 1) {
        throw "Patch anchor '$Label' expected exactly one match, found $count. No source files have been changed."
    }
    return $Source.Replace($Old, $New)
}

# The GameUi already runs from Program.DrawHud in both editor Play Mode and player builds.
# Extend that existing UI rather than creating another window, connection, or draw loop.
if (-not $Text.Contains('using SharpEngine.Graphics3D;')) {
    $Text = Replace-One -Source $Text -Old "using Raylib_cs;`n" -New "using Raylib_cs;`nusing SharpEngine.Graphics3D;`n" -Label 'SharpEngine namespace'
}

$Text = Replace-One -Source $Text -Old '    Win? _drag; Vector2 _dOff; string _chat = ""; bool _chatFocus;' -New ('    Win? _drag; Vector2 _dOff; string _chat = ""; bool _chatFocus;' + "`n" + '    bool _plots, _myPlotsOnly;' + "`n" + '    string _selectedPlotId = "";' + "`n" + '    int _plotScroll;') -Label 'Runtime plot HUD state'

$Text = Replace-One -Source $Text -Old '        Add("spell", 360, 460, true); Add("admin", 760, 530, true); Add("menu", 330, 34, false); Add("chat", 420, 220, false);' -New '        Add("spell", 360, 460, true); Add("admin", 760, 530, true); Add("menu", 410, 34, false); Add("chat", 420, 220, false); Add("plots", 640, 500, true);' -Label 'Runtime plots window registration'

$Text = Replace-One -Source $Text -Old '                    case "spell": w.X = 20; w.Y = 90; break;' -New ('                    case "spell": w.X = 20; w.Y = 90; break;' + "`n" + '                    case "plots": w.X = Math.Max(20, (sw - w.W) * 0.5f); w.Y = Math.Max(45, (sh - w.H) * 0.5f); break;') -Label 'Runtime plots default placement'

$Text = Replace-One -Source $Text -Old '        if (!inWorld) _spell = false;' -New ('        if (!inWorld) _spell = false;' + "`n" + '        if (!inWorld) _plots = false;') -Label 'Close plots when character is not in world'

$Text = Replace-One -Source $Text -Old '        _w["chat"].Show = inWorld; _w["spell"].Show = _spell; _w["admin"].Show = _admin; _w["menu"].Show = true;' -New '        _w["chat"].Show = inWorld; _w["spell"].Show = _spell; _w["admin"].Show = _admin; _w["menu"].Show = true; _w["plots"].Show = _plots;' -Label 'Show runtime plots window'

$Text = Replace-One -Source $Text -Old ('            Begin(_w["chat"]); DrawChat(net); End();' + "`n" + '            if (_spell) { Begin(_w["spell"]); DrawSpellbook(net, me!, learned); End(); }') -New ('            Begin(_w["chat"]); DrawChat(net); End();' + "`n" + '            if (_plots) { Begin(_w["plots"]); DrawPlotMarketplace(net, me!); End(); }' + "`n" + '            if (_spell) { Begin(_w["spell"]); DrawSpellbook(net, me!, learned); End(); }') -Label 'Draw plots window in existing game HUD frame'

$Text = Replace-One -Source $Text -Old ('        var labels = new List<string> { "Spells", "Edit UI", "Log out" };' + "`n" + '        if (admin) labels.Insert(1, "Admin");') -New ('        var labels = new List<string> { "Spells", "Plots", "Edit UI", "Log out" };' + "`n" + '        if (admin) labels.Insert(2, "Admin");') -Label 'Runtime menu Plots button'

$Text = Replace-One -Source $Text -Old '            bool active = (l == "Spells" && _spell) || (l == "Admin" && _admin) || (l == "Edit UI" && _edit);' -New '            bool active = (l == "Spells" && _spell) || (l == "Plots" && _plots) || (l == "Admin" && _admin) || (l == "Edit UI" && _edit);' -Label 'Runtime menu active state'

$Text = Replace-One -Source $Text -Old ('                if (l == "Spells") _spell = !_spell;' + "`n" + '                else if (l == "Admin") _admin = !_admin;' + "`n" + '                else if (l == "Edit UI") _edit = !_edit;' + "`n" + '                else _logoutReq = true;') -New ('                if (l == "Spells") _spell = !_spell;' + "`n" + '                else if (l == "Plots") _plots = !_plots;' + "`n" + '                else if (l == "Admin") _admin = !_admin;' + "`n" + '                else if (l == "Edit UI") _edit = !_edit;' + "`n" + '                else _logoutReq = true;') -Label 'Runtime menu Plots action'

$PlotMethod = @'
    // WORLD PLOTS / RUNTIME HUD BEGIN
    // This window is rendered by GameUi.Frame, the same Play Mode path as player,
    // target, action bar, chat and spellbook. It reuses NetClient's existing subscription.
    void DrawPlotMarketplace(NetClient net, PlayerCharacter me)
    {
        var win = new Rectangle(0, 0, 640, 500);
        Panel(win, "RIFTWORLD / PLOT MARKETPLACE   (MENU: PLOTS)");
        if (Btn(new Rectangle(win.Width - 30, 4, 22, 22), "X")) { _plots = false; return; }

        var connection = net.Conn;
        if (connection is null || !net.Ready)
        {
            Rl.DrawText("Connect to RiftWorld to browse player plots.", 18, 48, 15, CDim);
            return;
        }
        List<WorldPlotParcel> allPlots;
        try
        {
            allPlots = connection.Db.WorldPlotParcel.Iter()
                .OrderBy(p => p.PlotId, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception ex)
        {
            Rl.DrawText("Could not load plots: " + (ex.Message.Length > 64 ? ex.Message.Substring(0, 64) : ex.Message), 18, 48, 13, CRed);
            return;
        }

        bool Mine(WorldPlotParcel p) => p.Owned &&
            string.Equals(p.Owner.ToString(), net.Identity, StringComparison.OrdinalIgnoreCase);

        if (Btn(new Rectangle(12, 38, 112, 25), "ALL PLOTS", !_myPlotsOnly, !_myPlotsOnly))
        { _myPlotsOnly = false; _plotScroll = 0; }
        if (Btn(new Rectangle(130, 38, 112, 25), "MY PLOTS", true, _myPlotsOnly))
        { _myPlotsOnly = true; _plotScroll = 0; }

        var plots = (_myPlotsOnly ? allPlots.Where(Mine) : allPlots).ToList();
        Rl.DrawText(plots.Count + " PLOTS", 252, 44, 12, CGold);
        Rl.DrawText("YOUR GOLD  " + me.Gold.ToString(CultureInfo.InvariantCulture), 420, 44, 13, CGold);

        var list = new Rectangle(12, 70, 276, 416);
        var detail = new Rectangle(300, 70, 328, 416);
        Rl.DrawRectangleRec(list, CDark);
        Rl.DrawRectangleLinesEx(list, 1, CGoldDim);
        Rl.DrawRectangleRec(detail, CDark);
        Rl.DrawRectangleLinesEx(detail, 1, CGoldDim);
        Rl.DrawText("LAND DIRECTORY", 22, 78, 12, CGold);
        Rl.DrawText("PLOT DETAILS", 310, 78, 12, CGold);

        const int perPage = 12;
        if (Hit(list) && !_edit) _plotScroll -= (int)_wheel;
        _plotScroll = Math.Clamp(_plotScroll, 0, Math.Max(0, plots.Count - perPage));
        if (plots.Count == 0)
        {
            Rl.DrawText(_myPlotsOnly ? "You do not own any plots yet." : "No plots have been created yet.", 22, 116, 13, CDim);
        }

        for (int i = 0; i < perPage && i + _plotScroll < plots.Count; i++)
        {
            var plot = plots[i + _plotScroll];
            var row = new Rectangle(list.X + 5, list.Y + 27 + i * 31, list.Width - 10, 28);
            bool selected = string.Equals(_selectedPlotId, plot.PlotId, StringComparison.Ordinal);
            if (selected) Rl.DrawRectangleRec(row, CBtnOn);
            else if (Hit(row)) Rl.DrawRectangleRec(row, CBtnHot);

            string id = plot.PlotId.Length > 22 ? plot.PlotId.Substring(0, 20) + ".." : plot.PlotId;
            string state = Mine(plot) ? "YOURS" : plot.Owned ? "OWNED" : plot.IsLocked ? "LOCKED" : plot.IsForSale ? "SALE" : "OFF";
            Rl.DrawText(id, (int)row.X + 6, (int)row.Y + 3, 12, selected ? CGold : CTxt);
            Rl.DrawText(state, (int)row.X + row.Width - 56, (int)row.Y + 3, 11,
                Mine(plot) ? CGreen : (plot.IsForSale && !plot.IsLocked && !plot.Owned) ? CGold : CDim);
            if (_lmb && Hit(row)) _selectedPlotId = plot.PlotId;
        }

        var selectedPlot = plots.FirstOrDefault(p =>
            string.Equals(p.PlotId, _selectedPlotId, StringComparison.Ordinal));
        if (selectedPlot is null && plots.Count > 0)
        {
            selectedPlot = plots[0];
            _selectedPlotId = selectedPlot.PlotId;
        }

        if (selectedPlot is null)
            Rl.DrawText("Select a plot to inspect its price, owner, scene and bounds.", 312, 110, 12, CDim);
        else
        {
            bool mine = Mine(selectedPlot);
            int objectCount = connection.Db.WorldPlotObject.Iter()
                .Count(o => string.Equals(o.PlotId, selectedPlot.PlotId, StringComparison.Ordinal));
            float y = 108;
            void Line(string label, string value, Color? color = null)
            {
                Rl.DrawText(label, 312, (int)y, 11, CDim);
                string shown = value.Length > 39 ? value.Substring(0, 36) + "..." : value;
                Rl.DrawText(shown, 418, (int)y, 12, color ?? CTxt);
                y += 27;
            }

            Rl.DrawText(selectedPlot.PlotId, 312, 98, 17, CGold);
            y = 130;
            Line("SCENE", selectedPlot.SceneId);
            Line("OWNER", mine ? "YOU" : selectedPlot.Owned ? selectedPlot.Owner.ToString() : "UNOWNED", mine ? CGreen : CTxt);
            Line("PRICE", selectedPlot.Price.ToString(CultureInfo.InvariantCulture) + " GOLD", CGold);
            Line("SALE STATUS", selectedPlot.IsLocked ? "LOCKED" : selectedPlot.IsForSale ? "FOR SALE" : "NOT FOR SALE");
            Line("OBJECTS", objectCount + " / " + selectedPlot.MaxObjects);
            Line("REVISION", selectedPlot.Revision.ToString(CultureInfo.InvariantCulture));
            Line("X BOUNDS", selectedPlot.MinX.ToString("0.##", CultureInfo.InvariantCulture) + " .. " + selectedPlot.MaxX.ToString("0.##", CultureInfo.InvariantCulture));
            Line("Y BOUNDS", selectedPlot.MinY.ToString("0.##", CultureInfo.InvariantCulture) + " .. " + selectedPlot.MaxY.ToString("0.##", CultureInfo.InvariantCulture));
            Line("Z BOUNDS", selectedPlot.MinZ.ToString("0.##", CultureInfo.InvariantCulture) + " .. " + selectedPlot.MaxZ.ToString("0.##", CultureInfo.InvariantCulture));

            bool canBuy = !selectedPlot.Owned && selectedPlot.IsForSale && !selectedPlot.IsLocked;
            if (Btn(new Rectangle(312, 394, 300, 30), "BUY PLOT  /  " + selectedPlot.Price + " GOLD", canBuy))
            {
                try
                {
                    // The existing player NetClient owns this subscription and identity.
                    // The server reducer remains authoritative for price, gold and ownership.
                    connection.Reducers.PurchaseWorldPlot(selectedPlot.PlotId);
                    Say("Purchase request sent for " + selectedPlot.PlotId + ". Waiting for server confirmation.");
                }
                catch (Exception ex) { Say("Purchase failed to submit: " + ex.Message); }
            }

            bool sceneExists = SceneManager.Exists(selectedPlot.SceneId);
            bool sceneInBuild = SceneManager.BuildScenes.Any(s =>
                string.Equals(s, selectedPlot.SceneId, StringComparison.OrdinalIgnoreCase));
            bool canVisit = !selectedPlot.IsLocked || mine;
            if (sceneExists && sceneInBuild)
            {
                if (Btn(new Rectangle(312, 432, 300, 30),
                    string.Equals(SceneManager.CurrentName, selectedPlot.SceneId, StringComparison.OrdinalIgnoreCase)
                        ? "ALREADY IN THIS SCENE" : "ENTER PLOT SCENE",
                    canVisit && !string.Equals(SceneManager.CurrentName, selectedPlot.SceneId, StringComparison.OrdinalIgnoreCase)))
                {
                    SceneManager.LoadScene(selectedPlot.SceneId);
                    Say("Loading plot scene " + selectedPlot.SceneId + ".");
                }
            }
            else
            {
                string why = !sceneExists ? "SCENE FILE NOT PRESENT ON THIS CLIENT" : "SCENE NOT INCLUDED IN BUILD SETTINGS";
                Rl.DrawText(why, 312, 441, 10, CRed);
            }
        }

        Rl.DrawText("Purchases are validated by SpacetimeDB. Scene entry requires the scene asset in this client build.",
            16, 472, 10, CDim);
    }
    // WORLD PLOTS / RUNTIME HUD END

'@

$Text = Replace-One -Source $Text -Old '    void DrawEditOverlay(int sw, int sh)' -New ($PlotMethod + '    void DrawEditOverlay(int sw, int sh)') -Label 'Insert runtime plot marketplace renderer'

# Preserve the existing line-ending convention and create a full source backup before writing.
$BackupRoot = Join-Path $GameRoot ('Backups\WorldPlotRuntimeHud-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $BackupRoot -Force | Out-Null
Copy-Item -LiteralPath $GameUiPath -Destination (Join-Path $BackupRoot 'GameUi.cs') -Force

$Output = $Text.Replace("`n", $Newline)
[System.IO.File]::WriteAllText($GameUiPath, $Output, [System.Text.UTF8Encoding]::new($true))

Write-Host 'Installed the World Plots runtime HUD into the existing GameUi Play Mode overlay.' -ForegroundColor Green
Write-Host 'New in-game menu button: Plots' -ForegroundColor Green
Write-Host 'New runtime features: All Plots / My Plots, server-backed purchase, scene availability and Enter Plot Scene.'
Write-Host 'Existing GameUi windows, NetClient connection, subscriptions and reducer bindings were preserved.'
Write-Host "Backup: $BackupRoot"
