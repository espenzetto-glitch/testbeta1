[CmdletBinding()]
param(
    [string]$RepoRoot = 'E:\mmorpggo\testbeta1',
    [switch]$Build
)

$ErrorActionPreference = 'Stop'
$PackageRoot = Split-Path -Parent $MyInvocation.MyCommand.Path
$Game3D = Join-Path $RepoRoot 'Ny mappe (49)\samples\Game3D'
$ProgramPath = Join-Path $Game3D 'Program.cs'
$ControllerPath = Join-Path $Game3D 'Scripts\Player\PlayerController.cs'
$RuntimeSource = Join-Path $PackageRoot 'Game3D\RiftWorldAiBotRuntime.cs'
$LauncherSource = Join-Path $PackageRoot 'tools\RiftWorldGame3DAIBots\Start-RiftWorld-Game3D-AIBots.ps1'
$OwnerLauncherSource = Join-Path $PackageRoot 'tools\RiftWorldGame3DAIBots\Start-RiftWorld-Owner-Game3D-TestGate.ps1'
$RuntimeDestination = Join-Path $Game3D 'RiftWorldAiBotRuntime.cs'
$LauncherDirectory = Join-Path $RepoRoot 'tools\RiftWorldGame3DAIBots'
$LauncherDestination = Join-Path $LauncherDirectory 'Start-RiftWorld-Game3D-AIBots.ps1'
$OwnerLauncherDestination = Join-Path $LauncherDirectory 'Start-RiftWorld-Owner-Game3D-TestGate.ps1'
$BusPath = Join-Path $Game3D 'RiftWorldCommandBus.cs'
$PolicyBinding = Join-Path $Game3D 'WorldStreamCSharpBindings\Tables\WorldPlotGateAdmissionResult.g.cs'

foreach ($path in @($ProgramPath, $ControllerPath, $RuntimeSource, $LauncherSource, $OwnerLauncherSource, $BusPath, $PolicyBinding)) {
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "Required file not found. No project files were changed: $path" }
}

$program = Get-Content -LiteralPath $ProgramPath -Raw
$controller = Get-Content -LiteralPath $ControllerPath -Raw
$bus = Get-Content -LiteralPath $BusPath -Raw
if ($bus -notmatch 'WorldPlotGateAdmissionCommand' -or
    $bus -notmatch 'WorldPlotGatePolicyAdmissionCommand' -or
    $bus -notmatch 'WorldPlotGatePresenceHeartbeatCommand') {
    throw 'The current RiftWorldCommandBus is missing one or more existing gate/presence routes. No files were changed.'
}

$programMarker = 'RIFTWORLD_GAME3D_FULL_PLAYER_AI_BOTS_PROGRAM_V1'
$controllerMarker = 'RIFTWORLD_GAME3D_AI_BOT_CONTROL_V1'
$programChanged = $false
$controllerChanged = $false

if ($program -notmatch [regex]::Escape($programMarker)) {
    $worldStreamAnchor = 'var worldStream = new WorldStreamMultiplayerBridge();'
    $uiAnchor = '    ui.Frame(net);'
    if (-not $program.Contains($worldStreamAnchor) -or -not $program.Contains($uiAnchor)) {
        throw 'Program.cs did not contain the expected current WorldStream/GameUi anchors. No files were changed.'
    }
    $program = $program.Replace($worldStreamAnchor, $worldStreamAnchor + "`r`n// $programMarker`r`nvar riftWorldAiBotRuntime = new RiftWorldAiBotRuntime();")
    $program = $program.Replace($uiAnchor, $uiAnchor + "`r`n    riftWorldAiBotRuntime.Tick(w, net, SceneManager.CurrentName); // $programMarker")
    $programChanged = $true
}

if ($controller -notmatch [regex]::Escape($controllerMarker)) {
    $staticAnchor = '    public static bool RiftWorldInputEnabled { get; set; } = true;'
    $movementAnchor = @'
        if (RiftWorldInputEnabled)
        {
            if (Platform.Input.IsKeyDown(KeyboardKey.W)) movement += forward;
            if (Platform.Input.IsKeyDown(KeyboardKey.S)) movement -= forward;
            if (Platform.Input.IsKeyDown(KeyboardKey.D)) movement += right;
            if (Platform.Input.IsKeyDown(KeyboardKey.A)) movement -= right;
        }
'@
    $sourceNewline = if ($controller.Contains("`r`n")) { "`r`n" } else { "`n" }
    $movementAnchor = $movementAnchor.Replace("`n", $sourceNewline)
    $movementReplacement = @'
        // RIFTWORLD_GAME3D_AI_BOT_CONTROL_V1: AI steering has priority only for explicitly launched bot clients.
        if (RiftWorldInputEnabled && RiftWorldAiEnabled && RiftWorldAiTargetActive)
        {
            var aiDelta = new Vector3(RiftWorldAiTargetX - Transform.Position.X, 0f, RiftWorldAiTargetZ - Transform.Position.Z);
            if (aiDelta.LengthSquared() > 0.01f)
                movement = Vector3.Normalize(aiDelta);
        }
        else if (RiftWorldInputEnabled)
        {
            if (Platform.Input.IsKeyDown(KeyboardKey.W)) movement += forward;
            if (Platform.Input.IsKeyDown(KeyboardKey.S)) movement -= forward;
            if (Platform.Input.IsKeyDown(KeyboardKey.D)) movement += right;
            if (Platform.Input.IsKeyDown(KeyboardKey.A)) movement -= right;
        }
'@
    if (-not $controller.Contains($staticAnchor) -or -not $controller.Contains($movementAnchor)) {
        throw 'PlayerController.cs did not contain the exact existing movement anchors. No files were changed.'
    }

    $staticReplacement = @'
    public static bool RiftWorldInputEnabled { get; set; } = true;
    // RIFTWORLD_GAME3D_AI_BOT_CONTROL_V1
    public static bool RiftWorldAiEnabled { get; set; }
    public static bool RiftWorldAiTargetActive { get; set; }
    public static float RiftWorldAiTargetX { get; set; }
    public static float RiftWorldAiTargetZ { get; set; }
'@
    $staticReplacement = $staticReplacement.Replace("`n", $sourceNewline)
    $movementReplacement = $movementReplacement.Replace("`n", $sourceNewline)
    $controller = $controller.Replace($staticAnchor, $staticReplacement.TrimEnd([char[]]@([char]13, [char]10)))
    $controller = $controller.Replace($movementAnchor, $movementReplacement)

    $methodStart = $controller.IndexOf('    private static int SharedSpawnProfileSlot()')
    $methodEnd = $controller.IndexOf('    private void ApplySharedTestSpawnOffset()', $methodStart)
    if ($methodStart -lt 0 -or $methodEnd -lt 0) { throw 'SharedSpawnProfileSlot() was not found. No files were changed.' }
    $method = $controller.Substring($methodStart, $methodEnd - $methodStart)
    if ($method -notmatch 'RIFTWORLD_SHARED_SPAWN_SLOT') {
        $openBrace = $method.IndexOf("    {`r`n")
        if ($openBrace -lt 0) { $openBrace = $method.IndexOf("    {`n") }
        if ($openBrace -lt 0) { throw 'Could not locate SharedSpawnProfileSlot() opening brace. No files were changed.' }
        $braceLength = if ($method.Substring($openBrace).StartsWith("    {`r`n")) { 7 } else { 6 }
        $slotOverride = "        string explicitSlotText = Environment.GetEnvironmentVariable(`"RIFTWORLD_SHARED_SPAWN_SLOT`") ?? string.Empty;" + $sourceNewline + "        if (int.TryParse(explicitSlotText, out int explicitSlot) && explicitSlot >= 0)" + $sourceNewline + "            return explicitSlot % 32;" + $sourceNewline
        $method = $method.Substring(0, $openBrace + $braceLength) + $slotOverride + $method.Substring($openBrace + $braceLength)
        $controller = $controller.Substring(0, $methodStart) + $method + $controller.Substring($methodEnd)
    }
    $controllerChanged = $true
}

if (Test-Path -LiteralPath $RuntimeDestination -PathType Leaf) {
    $existingRuntime = Get-Content -LiteralPath $RuntimeDestination -Raw
    if ($existingRuntime -notmatch 'RIFTWORLD_GAME3D_FULL_PLAYER_AI_BOTS_V1') {
        throw "Refusing to overwrite an unrelated existing file: $RuntimeDestination"
    }
}
if (Test-Path -LiteralPath $LauncherDestination -PathType Leaf) {
    $existingLauncher = Get-Content -LiteralPath $LauncherDestination -Raw
    if ($existingLauncher -notmatch 'RIFTWORLD_GAME3D_FULL_PLAYER_AI_BOTS_LAUNCHER_V1') {
        throw "Refusing to overwrite an unrelated existing launcher: $LauncherDestination"
    }
}

if (Test-Path -LiteralPath $OwnerLauncherDestination -PathType Leaf) {
    $existingOwnerLauncher = Get-Content -LiteralPath $OwnerLauncherDestination -Raw
    if ($existingOwnerLauncher -notmatch 'RIFTWORLD_GAME3D_FULL_PLAYER_AI_BOTS_OWNER_VIEW_V1') {
        throw "Refusing to overwrite an unrelated owner-view launcher: $OwnerLauncherDestination"
    }
}

# All validation is complete. Back up every project source that will be changed
# before making the additive install. Existing integrations remain untouched.
$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$backup = Join-Path $RepoRoot (Join-Path '_RiftWorldGame3DAIBotBackups' $stamp)
New-Item -ItemType Directory -Path $backup -Force | Out-Null
if ($programChanged) { Copy-Item -LiteralPath $ProgramPath -Destination (Join-Path $backup 'Program.cs') }
if ($controllerChanged) { Copy-Item -LiteralPath $ControllerPath -Destination (Join-Path $backup 'PlayerController.cs') }
if (Test-Path -LiteralPath $RuntimeDestination -PathType Leaf) { Copy-Item -LiteralPath $RuntimeDestination -Destination (Join-Path $backup 'RiftWorldAiBotRuntime.cs') }
if (Test-Path -LiteralPath $LauncherDestination -PathType Leaf) { Copy-Item -LiteralPath $LauncherDestination -Destination (Join-Path $backup 'Start-RiftWorld-Game3D-AIBots.ps1') }
if (Test-Path -LiteralPath $OwnerLauncherDestination -PathType Leaf) { Copy-Item -LiteralPath $OwnerLauncherDestination -Destination (Join-Path $backup 'Start-RiftWorld-Owner-Game3D-TestGate.ps1') }

try {
    if ($programChanged) { Set-Content -LiteralPath $ProgramPath -Value $program -Encoding UTF8 }
    if ($controllerChanged) { Set-Content -LiteralPath $ControllerPath -Value $controller -Encoding UTF8 }
    Copy-Item -LiteralPath $RuntimeSource -Destination $RuntimeDestination -Force
    New-Item -ItemType Directory -Path $LauncherDirectory -Force | Out-Null
    $launcher = Get-Content -LiteralPath $LauncherSource -Raw
    $launcher = $launcher.Replace('[CmdletBinding()]', "# RIFTWORLD_GAME3D_FULL_PLAYER_AI_BOTS_LAUNCHER_V1`r`n[CmdletBinding()]")
    Set-Content -LiteralPath $LauncherDestination -Value $launcher -Encoding UTF8
    Copy-Item -LiteralPath $OwnerLauncherSource -Destination $OwnerLauncherDestination -Force
}
catch {
    Write-Error "Install stopped after an unexpected write error. Timestamped backup is at: $backup"
    throw
}

Write-Host "`nRIFTWORLD FULL GAME3D AI BOTS INSTALLED." -ForegroundColor Green
Write-Host "Backup:   $backup"
Write-Host "Runtime:  $RuntimeDestination"
Write-Host "Launcher: $LauncherDestination"
Write-Host "Owner view: $OwnerLauncherDestination"
Write-Host 'The existing NetClient, command bus, WorldStream bridge, GameUi, gates, Admin Studio and other integrations were retained.'
Write-Host 'Bots use separate Game3D processes/profiles and the normal EnterWorld reducer; no fake player or occupant rows are inserted.'

if ($Build) {
    Push-Location $Game3D
    try {
        & dotnet build '.\Game3D.csproj' -c Release -f net11.0 -p:SharpTfm=net11.0
        if ($LASTEXITCODE -ne 0) { throw "Game3D build failed with exit code $LASTEXITCODE. Source backup: $backup" }
        Write-Host 'Game3D Release net11.0 build succeeded.' -ForegroundColor Green
    }
    finally { Pop-Location }
}
else {
    Write-Host 'Next: run the launcher. It builds Game3D before starting any bots.'
}
