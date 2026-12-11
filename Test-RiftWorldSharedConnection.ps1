[CmdletBinding()]
param(
    [string]$RepoRoot = 'E:\mmorpggo\testbeta1',
    [switch]$SkipBuild
)

$ErrorActionPreference = 'Stop'
$script:Results = New-Object System.Collections.Generic.List[object]

function Add-Result {
    param(
        [string]$Name,
        [ValidateSet('PASS','FAIL','WARN')][string]$Status,
        [string]$Details
    )
    $entry = [pscustomobject]@{
        Time = (Get-Date).ToString('s')
        Check = $Name
        Status = $Status
        Details = $Details
    }
    $script:Results.Add($entry)
    $color = switch ($Status) {
        'PASS' { 'Green' }
        'FAIL' { 'Red' }
        default { 'Yellow' }
    }
    Write-Host (('[{0}] {1} - {2}' -f $Status, $Name, $Details)) -ForegroundColor $color
}

function Read-RequiredSource {
    param([string]$Path, [string]$DisplayName)
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        Add-Result -Name "$DisplayName exists" -Status 'FAIL' -Details "File not found: $Path"
        return $null
    }
    try {
        return [System.IO.File]::ReadAllText($Path)
    }
    catch {
        Add-Result -Name "$DisplayName readable" -Status 'FAIL' -Details $_.Exception.Message
        return $null
    }
}

function Test-Pattern {
    param(
        [string]$Source,
        [string]$Pattern,
        [string]$Name,
        [string]$PassDetails,
        [string]$FailDetails
    )
    if ($null -eq $Source) {
        Add-Result -Name $Name -Status 'FAIL' -Details 'Source file could not be read.'
        return $false
    }
    if ([regex]::IsMatch($Source, $Pattern, [System.Text.RegularExpressions.RegexOptions]::IgnoreCase -bor [System.Text.RegularExpressions.RegexOptions]::Singleline)) {
        Add-Result -Name $Name -Status 'PASS' -Details $PassDetails
        return $true
    }
    Add-Result -Name $Name -Status 'FAIL' -Details $FailDetails
    return $false
}

function Test-NotPattern {
    param(
        [string]$Source,
        [string]$Pattern,
        [string]$Name,
        [string]$PassDetails,
        [string]$FailDetails
    )
    if ($null -eq $Source) {
        Add-Result -Name $Name -Status 'FAIL' -Details 'Source file could not be read.'
        return $false
    }
    if (-not [regex]::IsMatch($Source, $Pattern, [System.Text.RegularExpressions.RegexOptions]::IgnoreCase -bor [System.Text.RegularExpressions.RegexOptions]::Singleline)) {
        Add-Result -Name $Name -Status 'PASS' -Details $PassDetails
        return $true
    }
    Add-Result -Name $Name -Status 'FAIL' -Details $FailDetails
    return $false
}

Write-Host ''
Write-Host 'RIFTWORLD SHARED-CONNECTION SMOKE TEST' -ForegroundColor Cyan
Write-Host ('Repository: {0}' -f $RepoRoot)
Write-Host 'Read-only source checks plus an optional local build. No database publish or deployment.'
Write-Host ''

if (-not (Test-Path -LiteralPath $RepoRoot -PathType Container)) {
    throw "Repository root not found: $RepoRoot"
}

$gameRoot = Join-Path $RepoRoot 'Ny mappe (49)\samples\Game3D'
$project = Join-Path $gameRoot 'Game3D.csproj'
if (-not (Test-Path -LiteralPath $project -PathType Leaf)) {
    throw "Game3D project not found: $project"
}

$hubPath = Join-Path $gameRoot 'RiftWorldConnectionHub.cs'
$clientPath = Join-Path $gameRoot 'NetClient.cs'
$adminHostPath = Join-Path $gameRoot 'RiftWorldAdminGameHost.cs'
$gateBridgePath = Join-Path $gameRoot 'RiftWorldGateAdmissionBridge.cs'
$sceneManagerPath = Join-Path $RepoRoot 'Ny mappe (49)\src\SharpEngine.Graphics3D\SceneManager.cs'
$programPath = Join-Path $gameRoot 'Program.cs'

$hub = Read-RequiredSource -Path $hubPath -DisplayName 'Connection hub'
$client = Read-RequiredSource -Path $clientPath -DisplayName 'NetClient'
$adminHost = Read-RequiredSource -Path $adminHostPath -DisplayName 'Admin game host'
$gateBridge = Read-RequiredSource -Path $gateBridgePath -DisplayName 'Gate admission bridge'
$sceneManager = Read-RequiredSource -Path $sceneManagerPath -DisplayName 'SceneManager'
$program = Read-RequiredSource -Path $programPath -DisplayName 'Game3D Program'

# The generated DbConnection type is in SpacetimeDB.Types for this repository's 2.17 bindings.
Test-Pattern -Source $hub -Pattern '(?m)^\s*using\s+SpacetimeDB\.Types\s*;' `
    -Name 'Generated DbConnection namespace' `
    -PassDetails 'Connection hub imports SpacetimeDB.Types.' `
    -FailDetails 'Add using SpacetimeDB.Types; to the connection hub.' | Out-Null

# Hub must consume NetClient's connection and must not instantiate a socket itself.
Test-Pattern -Source $hub -Pattern '\b_client\s*\.\s*Connect\s*\(\s*\)' `
    -Name 'Hub delegates connection creation to NetClient' `
    -PassDetails 'Hub starts the NetClient-owned connection.' `
    -FailDetails 'Hub does not call NetClient.Connect().' | Out-Null
Test-NotPattern -Source $hub -Pattern 'DbConnection\s*\.\s*Builder\s*\(' `
    -Name 'Hub does not create another DbConnection' `
    -PassDetails 'No DbConnection.Builder() call in the hub.' `
    -FailDetails 'The hub appears to create an additional connection.' | Out-Null
Test-Pattern -Source $hub -Pattern '_client\s*\.\s*Tick\s*\(\s*\)' `
    -Name 'Single owner frame tick' `
    -PassDetails 'Hub delegates the network tick to NetClient.' `
    -FailDetails 'Hub is not ticking NetClient.' | Out-Null
Test-Pattern -Source $hub -Pattern 'ReferenceEquals\s*\(\s*_client\.Conn\s*,\s*RiftWorldAdminSession\.Connection\s*\)' `
    -Name 'Shared identity reference check' `
    -PassDetails 'Hub verifies player/admin connection reference equality.' `
    -FailDetails 'UsesOneConnection is missing its admin-session reference check.' | Out-Null

# NetClient remains the one connection and reducer-callback owner.
Test-Pattern -Source $client -Pattern 'public\s+DbConnection\?\s+Conn\s*\{\s*get;' `
    -Name 'NetClient owns DbConnection' `
    -PassDetails 'NetClient exposes the connection it owns.' `
    -FailDetails 'Could not find NetClient.Conn.' | Out-Null
Test-Pattern -Source $client -Pattern 'FrameTick\s*\(' `
    -Name 'NetClient network pump' `
    -PassDetails 'NetClient contains the network FrameTick call.' `
    -FailDetails 'Could not find NetClient FrameTick().' | Out-Null
Test-Pattern -Source $client -Pattern 'OnRequestWorldPlotGateEntry' `
    -Name 'Gate reducer callback' `
    -PassDetails 'NetClient subscribes to the gate admission reducer result.' `
    -FailDetails 'No gate-entry reducer callback found in NetClient.' | Out-Null
Test-Pattern -Source $client -Pattern 'TryDequeueWorldPlotGateEntryResult' `
    -Name 'Gate result queue' `
    -PassDetails 'NetClient exposes the gate result queue.' `
    -FailDetails 'No gate result queue reader found in NetClient.' | Out-Null

# Admin host must be a consumer only: no second builder, subscription or socket tick.
Test-Pattern -Source $adminHost -Pattern 'AttachSharedConnection' `
    -Name 'Admin host shared attach API' `
    -PassDetails 'Admin host exposes/uses shared-connection attachment.' `
    -FailDetails 'Admin host shared-connection attachment was not found.' | Out-Null
Test-NotPattern -Source $adminHost -Pattern 'DbConnection\s*\.\s*Builder\s*\(' `
    -Name 'Admin host does not create a second connection' `
    -PassDetails 'No DbConnection.Builder() call in AdminGameHost.' `
    -FailDetails 'AdminGameHost still appears to create its own DbConnection.' | Out-Null
Test-NotPattern -Source $adminHost -Pattern 'SubscribeToAllTables\s*\(' `
    -Name 'Admin host does not create a second subscription' `
    -PassDetails 'No independent SubscribeToAllTables() call in AdminGameHost.' `
    -FailDetails 'AdminGameHost still appears to subscribe independently.' | Out-Null
Test-NotPattern -Source $adminHost -Pattern '\.FrameTick\s*\(' `
    -Name 'Admin host does not tick a second socket' `
    -PassDetails 'AdminGameHost does not call FrameTick().' `
    -FailDetails 'AdminGameHost still appears to pump a separate socket.' | Out-Null

# Portal -> reducer -> queue -> ScenePortal completion path.
Test-Pattern -Source $gateBridge -Pattern 'ServerAdmissionRequested' `
    -Name 'Gate bridge listens to portal admission' `
    -PassDetails 'Gate bridge references the portal admission event.' `
    -FailDetails 'Gate bridge does not reference ServerAdmissionRequested.' | Out-Null
Test-Pattern -Source $gateBridge -Pattern 'TryDequeueWorldPlotGateEntryResult' `
    -Name 'Gate bridge consumes reducer results' `
    -PassDetails 'Gate bridge reads admission results from NetClient.' `
    -FailDetails 'Gate bridge does not consume the NetClient result queue.' | Out-Null
Test-Pattern -Source $gateBridge -Pattern 'CompleteServerAdmission' `
    -Name 'Gate bridge completes portal admission' `
    -PassDetails 'Gate bridge completes the ScenePortal server decision.' `
    -FailDetails 'Gate bridge does not call CompleteServerAdmission.' | Out-Null
Test-Pattern -Source $sceneManager -Pattern 'CompleteServerAdmission' `
    -Name 'ScenePortal completion API exists' `
    -PassDetails 'Engine source contains CompleteServerAdmission.' `
    -FailDetails 'SceneManager does not contain CompleteServerAdmission.' | Out-Null
Test-Pattern -Source $sceneManager -Pattern 'ServerAdmissionRequested' `
    -Name 'ScenePortal admission event exists' `
    -PassDetails 'Engine source exposes ServerAdmissionRequested.' `
    -FailDetails 'SceneManager does not contain ServerAdmissionRequested.' | Out-Null

# Optional DiskShape must remain attached to hub/shared admin runtime and portable.
Test-Pattern -Source $hub -Pattern 'RIFTWORLD_DISKSHAPE_PATH' `
    -Name 'Portable DiskShape configuration' `
    -PassDetails 'DiskShape supports an environment override and local-appdata fallback.' `
    -FailDetails 'DiskShape path override was not found.' | Out-Null
Test-Pattern -Source $hub -Pattern 'AttachDiskShape' `
    -Name 'DiskShape integration retained' `
    -PassDetails 'Hub attaches the existing DiskShape bridge.' `
    -FailDetails 'DiskShape attachment was not found.' | Out-Null

# Startup must actually create/use the hub, otherwise a compiled type may be dormant.
Test-Pattern -Source $program -Pattern 'RiftWorldConnectionHub' `
    -Name 'Game3D startup references connection hub' `
    -PassDetails 'Program.cs references RiftWorldConnectionHub.' `
    -FailDetails 'Program.cs does not reference RiftWorldConnectionHub; it may never be started.' | Out-Null

# Check package target without assuming any backend deployment state.
$projectText = Read-RequiredSource -Path $project -DisplayName 'Game3D project file'
Test-Pattern -Source $projectText -Pattern 'SpacetimeDB\.ClientSDK"\s+Version="2\.17\.0' `
    -Name 'SpacetimeDB client SDK version' `
    -PassDetails 'Game3D references SpacetimeDB.ClientSDK 2.17.0.' `
    -FailDetails 'Expected ClientSDK 2.17.0 was not found.' | Out-Null

if (-not $SkipBuild) {
    Write-Host ''
    Write-Host 'Running local Game3D Release build (no publish/deployment)...' -ForegroundColor Cyan
    $logRoot = Join-Path $RepoRoot '_RiftWorldSmokeTestLogs'
    New-Item -ItemType Directory -Path $logRoot -Force | Out-Null
    $buildLog = Join-Path $logRoot ('Game3D-build-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.log')
    & dotnet build $project -c Release -p:SharpTfm=net11.0 2>&1 | Tee-Object -FilePath $buildLog
    $buildExit = $LASTEXITCODE
    if ($buildExit -eq 0) {
        Add-Result -Name 'Game3D Release build' -Status 'PASS' -Details "Build succeeded. Log: $buildLog"
    }
    else {
        Add-Result -Name 'Game3D Release build' -Status 'FAIL' -Details "dotnet build exited $buildExit. Log: $buildLog"
    }
}
else {
    Add-Result -Name 'Game3D Release build' -Status 'WARN' -Details 'Skipped by -SkipBuild.'
}

Write-Host ''
Write-Host '--- MANUAL IN-GAME TESTS STILL REQUIRED ---' -ForegroundColor Cyan
Write-Host '1. Start Game3D and confirm the log reports one successful connection and subscription.'
Write-Host '2. Confirm the player identity and Admin Studio identity are identical.'
Write-Host '3. Confirm the hub reports UsesOneConnection=True after subscription.'
Write-Host '4. Enter a plot through an allowed gate; verify the target scene opens.'
Write-Host '5. Try a denied gate; verify the scene remains closed and the denial message appears.'
Write-Host '6. Open DiskShape tools and confirm it can read/write using the configured local folder.'
Write-Host '7. Check logs for duplicate connection, duplicate subscription, or repeated FrameTick messages.'
Write-Host ''
Write-Host 'These live checks cannot be performed by this offline source/build test.' -ForegroundColor Yellow

$failed = @($script:Results | Where-Object { $_.Status -eq 'FAIL' }).Count
$passed = @($script:Results | Where-Object { $_.Status -eq 'PASS' }).Count
$warned = @($script:Results | Where-Object { $_.Status -eq 'WARN' }).Count

$reportRoot = Join-Path $RepoRoot '_RiftWorldSmokeTestLogs'
New-Item -ItemType Directory -Path $reportRoot -Force | Out-Null
$reportPath = Join-Path $reportRoot ('SmokeTest-' + (Get-Date -Format 'yyyyMMdd-HHmmss') + '.json')
$script:Results | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath $reportPath -Encoding UTF8

Write-Host '--- SUMMARY ---' -ForegroundColor Cyan
Write-Host ("PASS: {0}  FAIL: {1}  WARN: {2}" -f $passed, $failed, $warned)
Write-Host ("Report: {0}" -f $reportPath)
if ($failed -gt 0) {
    Write-Host 'SMOKE TEST FAILED. Do not deploy the backend yet.' -ForegroundColor Red
    throw 'Smoke test failed. Fix the FAIL checks before deploying the backend.'
}
Write-Host 'SOURCE/BUILD SMOKE TEST PASSED. Live game verification is still required before backend deployment.' -ForegroundColor Green
return
