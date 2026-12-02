[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$RepoRoot
)

$ErrorActionPreference = 'Stop'
$RepoRoot = [IO.Path]::GetFullPath($RepoRoot)
$GameRoot = Join-Path $RepoRoot 'Ny mappe (49)'
$Game3D = Join-Path $GameRoot 'samples\Game3D'
$DebuggerPath = Join-Path $Game3D 'WorldPlotPhysicalDebuggerOverlay.cs'

if (-not (Test-Path -LiteralPath $DebuggerPath -PathType Leaf)) {
    throw "Required installed debugger source was not found: $DebuggerPath. Install the previous WorldPlot Physical Debugger Fix 1 first."
}

$content = [IO.File]::ReadAllText($DebuggerPath)
$marker = 'WORLD_PLOT_DEBUGGER_MOVABLE_SCALABLE_UI_V1'
if ($content.Contains($marker)) {
    Write-Host 'Movable/scalable plot debugger UI is already installed. No files changed.' -ForegroundColor Yellow
    return
}

$fieldAnchor = '    private static string _lastError = "";'
$fieldBlock = @'
    private static string _lastError = "";

    // WORLD_PLOT_DEBUGGER_MOVABLE_SCALABLE_UI_V1
    // F9 mirrors the GameUi layout-edit hotkey. C toggles this HUD panel.
    private static bool _layoutLoaded;
    private static bool _layoutEdit;
    private static bool _panelVisible = true;
    private static bool _draggingPanel;
    private static bool _resizingPanel;
    private static Vector2 _dragOffset;
    private static Vector2 _resizeStartMouse;
    private static float _resizeStartScale = 1f;
    private static float _panelX = 12f;
    private static float _panelY = 112f;
    private static float _panelScale = 1f;
    private const float PanelBaseWidth = 360f;
    private const float PanelBaseHeight = 92f;
    private static string LayoutPath => System.IO.Path.Combine(
        System.Environment.GetFolderPath(System.Environment.SpecialFolder.ApplicationData),
        "RiftWorld", "worldplot-physical-ui-" + NetClient.Profile + ".txt");
'@

if (-not $content.Contains($fieldAnchor)) {
    throw 'Safe patch stopped: expected _lastError field was not found. No files were changed.'
}
if (([regex]::Matches($content, [regex]::Escape($fieldAnchor))).Count -ne 1) {
    throw 'Safe patch stopped: _lastError field anchor is ambiguous. No files were changed.'
}

$newMethod = @'
    /// <summary>Draws the movable plot-debugger HUD and projected parcel labels.</summary>
    public static void DrawOverlay()
    {
        LoadLayoutOnce();

        if (Rl.IsKeyPressed(KeyboardKey.F7))
            _enabled = !_enabled;

        // GameUi.Frame processes F9 immediately before this overlay is drawn,
        // so this local state follows the same F9 edit-mode toggle.
        if (Rl.IsKeyPressed(KeyboardKey.F9))
            _layoutEdit = !_layoutEdit;

        if (Rl.IsKeyPressed(KeyboardKey.C))
        {
            _panelVisible = !_panelVisible;
            SaveLayout();
        }

        if (_panelVisible && _layoutEdit)
            HandlePanelLayoutInput();

        int width = Rl.GetScreenWidth();
        int height = Rl.GetScreenHeight();

        if (!_panelVisible)
            return;

        // Projected owner labels stay attached to their 3D plot centers.
        // Their text size follows the HUD scale, but moving the HUD never
        // detaches a label from the corresponding parcel in the world.
        int labelFont = Math.Clamp((int)MathF.Round(13f * _panelScale), 9, 26);
        int labelPadX = Math.Max(3, (int)MathF.Round(5f * _panelScale));
        int labelPadY = Math.Max(2, (int)MathF.Round(3f * _panelScale));
        foreach (Label label in Labels.Take(24))
        {
            int x = (int)label.Position.X;
            int y = (int)label.Position.Y;
            int textWidth = Rl.MeasureText(label.Text, labelFont);
            int labelHeight = labelFont + labelPadY * 2 + 2;
            if (x < 0 || y < 0 || x + textWidth > width || y + labelHeight > height)
                continue;

            Rl.DrawRectangle(x - labelPadX, y - labelPadY,
                textWidth + labelPadX * 2, labelHeight, PanelColor);
            Rl.DrawRectangleLines(x - labelPadX, y - labelPadY,
                textWidth + labelPadX * 2, labelHeight, label.Color);
            Rl.DrawText(label.Text, x, y, labelFont, label.Color);
        }

        DrawDebuggerPanel();

        if (_lastError.Length > 0)
            Rl.DrawText("PLOT DEBUG ERROR: " + _lastError, 12, height - 26, 12, LockedColor);
    }

    private static void LoadLayoutOnce()
    {
        if (_layoutLoaded)
            return;
        _layoutLoaded = true;

        try
        {
            if (!System.IO.File.Exists(LayoutPath))
                return;

            string[] values = System.IO.File.ReadAllText(LayoutPath).Split('|');
            if (values.Length >= 3 &&
                float.TryParse(values[0], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float x) &&
                float.TryParse(values[1], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float y) &&
                float.TryParse(values[2], System.Globalization.NumberStyles.Float,
                    System.Globalization.CultureInfo.InvariantCulture, out float scale) &&
                float.IsFinite(x) && float.IsFinite(y) && float.IsFinite(scale))
            {
                _panelX = x;
                _panelY = y;
                _panelScale = Math.Clamp(scale, 0.60f, 2.25f);
            }

            if (values.Length >= 4 && bool.TryParse(values[3], out bool visible))
                _panelVisible = visible;
        }
        catch (Exception ex)
        {
            _lastError = "Could not load debugger HUD layout: " + ex.Message;
        }
    }

    private static void SaveLayout()
    {
        try
        {
            string? directory = System.IO.Path.GetDirectoryName(LayoutPath);
            if (!string.IsNullOrWhiteSpace(directory))
                System.IO.Directory.CreateDirectory(directory);

            string data = string.Join("|",
                _panelX.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture),
                _panelY.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture),
                _panelScale.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture),
                _panelVisible.ToString());
            System.IO.File.WriteAllText(LayoutPath, data);
        }
        catch (Exception ex)
        {
            _lastError = "Could not save debugger HUD layout: " + ex.Message;
        }
    }

    private static void HandlePanelLayoutInput()
    {
        Vector2 mouse = Rl.GetMousePosition();
        float panelWidth = PanelBaseWidth * _panelScale;
        float panelHeight = PanelBaseHeight * _panelScale;
        var panel = new Rectangle(_panelX, _panelY, panelWidth, panelHeight);
        float headerHeight = 27f * _panelScale;
        var header = new Rectangle(_panelX, _panelY, panelWidth, headerHeight);
        float handleSize = 18f * _panelScale;
        var resizeHandle = new Rectangle(
            _panelX + panelWidth - handleSize,
            _panelY + panelHeight - handleSize,
            handleSize,
            handleSize);

        if (_resizingPanel)
        {
            if (Rl.IsMouseButtonDown(MouseButton.Left))
            {
                float delta = (mouse.X - _resizeStartMouse.X) / PanelBaseWidth;
                _panelScale = Math.Clamp(_resizeStartScale + delta, 0.60f, 2.25f);
                ClampPanelToScreen();
            }
            else
            {
                _resizingPanel = false;
                SaveLayout();
            }
            return;
        }

        if (_draggingPanel)
        {
            if (Rl.IsMouseButtonDown(MouseButton.Left))
            {
                _panelX = mouse.X - _dragOffset.X;
                _panelY = mouse.Y - _dragOffset.Y;
                ClampPanelToScreen();
            }
            else
            {
                _draggingPanel = false;
                SaveLayout();
            }
            return;
        }

        if (!Rl.IsMouseButtonPressed(MouseButton.Left))
            return;

        if (Rl.CheckCollisionPointRec(mouse, resizeHandle))
        {
            _resizingPanel = true;
            _resizeStartMouse = mouse;
            _resizeStartScale = _panelScale;
        }
        else if (Rl.CheckCollisionPointRec(mouse, header))
        {
            _draggingPanel = true;
            _dragOffset = mouse - new Vector2(_panelX, _panelY);
        }
    }

    private static void ClampPanelToScreen()
    {
        float width = PanelBaseWidth * _panelScale;
        float height = PanelBaseHeight * _panelScale;
        _panelX = Math.Clamp(_panelX, 0f, Math.Max(0f, Rl.GetScreenWidth() - width));
        _panelY = Math.Clamp(_panelY, 0f, Math.Max(0f, Rl.GetScreenHeight() - height));
    }

    private static void DrawDebuggerPanel()
    {
        float s = _panelScale;
        float x = _panelX;
        float y = _panelY;
        float width = PanelBaseWidth * s;
        float height = PanelBaseHeight * s;
        int titleFont = Math.Clamp((int)MathF.Round(14f * s), 10, 26);
        int bodyFont = Math.Clamp((int)MathF.Round(11f * s), 9, 21);
        int pad = (int)MathF.Round(10f * s);
        int line1Y = (int)(y + 34f * s);
        int legendY = (int)(y + 56f * s);
        int footerY = (int)(y + 76f * s);

        Rl.DrawRectangleRec(new Rectangle(x, y, width, height), PanelColor);
        Rl.DrawRectangleLinesEx(new Rectangle(x, y, width, height), Math.Max(1f, 1.5f * s), CGoldDim);
        Rl.DrawRectangleRec(new Rectangle(x, y, width, 27f * s), new Color(24, 34, 52, 245));

        string title = _layoutEdit
            ? "WORLD PLOTS  /  UI EDIT MODE"
            : "WORLD PLOT PHYSICAL DEBUGGER";
        Rl.DrawText(title, (int)(x + pad), (int)(y + 6f * s), titleFont, CGold);

        string state = (_enabled ? "3D BOUNDS ON" : "3D BOUNDS OFF") +
            "   |   LOADED LABELS " + Labels.Count;
        Rl.DrawText(state, (int)(x + pad), line1Y, bodyFont, _enabled ? OwnColor : NeutralColor);

        DrawLegendItem(x + pad, legendY, "YOU", OwnColor, bodyFont, s);
        DrawLegendItem(x + pad + 76f * s, legendY, "OTHER", OtherOwnerColor, bodyFont, s);
        DrawLegendItem(x + pad + 166f * s, legendY, "FOR SALE", SaleColor, bodyFont, s);
        DrawLegendItem(x + pad + 270f * s, legendY, "LOCKED", LockedColor, bodyFont, s);

        string footer = _layoutEdit
            ? "F9 DONE  |  DRAG HEADER TO MOVE  |  DRAG CORNER TO RESIZE"
            : "F7 BOUNDS  |  F9 EDIT / MOVE / RESIZE  |  C HIDE / SHOW";
        Rl.DrawText(footer, (int)(x + pad), footerY, bodyFont, _layoutEdit ? CGreen : NeutralColor);

        if (_layoutEdit)
        {
            float h = 18f * s;
            float hx = x + width - h;
            float hy = y + height - h;
            Rl.DrawRectangleRec(new Rectangle(hx, hy, h, h), CGoldDim);
            Rl.DrawLine((int)(hx + 4f * s), (int)(hy + h - 4f * s),
                (int)(hx + h - 4f * s), (int)(hy + 4f * s), Color.White);
            Rl.DrawLine((int)(hx + 9f * s), (int)(hy + h - 4f * s),
                (int)(hx + h - 4f * s), (int)(hy + 9f * s), Color.White);
        }
    }

    private static void DrawLegendItem(float x, int y, string text, Color color, int font, float scale)
    {
        int box = Math.Max(5, (int)MathF.Round(8f * scale));
        Rl.DrawRectangle((int)x, y + Math.Max(1, (font - box) / 2), box, box, color);
        Rl.DrawText(text, (int)(x + box + 4f * scale), y, font, color);
    }

    private static void DrawBounds
'@

$methodPattern = '(?s)    public static void DrawOverlay\(\)\r?\n    \{.*?^    \}\r?\n\r?\n    private static void DrawBounds'
$regexOptions = [Text.RegularExpressions.RegexOptions]::Multiline
$matches = [Text.RegularExpressions.Regex]::Matches($content, $methodPattern, $regexOptions)
if ($matches.Count -ne 1) {
    throw "Safe patch stopped: expected exactly one DrawOverlay method block, found $($matches.Count). No files were changed."
}

$updated = $content.Replace($fieldAnchor, $fieldBlock.TrimEnd())
$updated = [Text.RegularExpressions.Regex]::Replace($updated, $methodPattern, $newMethod, $regexOptions)
if ($updated -eq $content) {
    throw 'Safe patch stopped: no source changes were produced. No files were changed.'
}

$backupDir = Join-Path $Game3D ('Backups\WorldPlotPhysicalDebugger-LayoutUI-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $backupDir -Force | Out-Null
Copy-Item -LiteralPath $DebuggerPath -Destination (Join-Path $backupDir 'WorldPlotPhysicalDebuggerOverlay.cs')

$utf8 = New-Object System.Text.UTF8Encoding($false)
[IO.File]::WriteAllText($DebuggerPath, $updated, $utf8)

Write-Host ''
Write-Host 'WORLD PLOT DEBUGGER MOVABLE / SCALABLE UI INSTALLED' -ForegroundColor Green
Write-Host "Updated source: $DebuggerPath"
Write-Host "Backup:         $backupDir"
Write-Host 'F9: enter/leave UI layout edit mode (same hotkey as GameUi).'
Write-Host 'Move: drag the panel header while F9 edit mode is active.'
Write-Host 'Resize: drag the bottom-right corner while F9 edit mode is active.'
Write-Host 'C: hide/show the plot debugger HUD and projected plot labels.'
Write-Host 'F7: independently toggle 3D parcel boundaries.'
Write-Host 'Position, size and visibility are saved per client profile under %APPDATA%\RiftWorld.'
Write-Host 'No other source files, project settings, database tables, reducers, connections, or subscriptions were changed.'
