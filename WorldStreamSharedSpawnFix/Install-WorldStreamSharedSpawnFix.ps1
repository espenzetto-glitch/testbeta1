$ErrorActionPreference = 'Stop'

# Installs a shared-start-area test mode while preserving the existing RiftWorld,
# SpacetimeDB, SharpEngine and editor integrations. Intended for Windows PowerShell 5.1.

function Find-RepositoryRoot {
    $cursor = $PSScriptRoot
    while (-not [string]::IsNullOrWhiteSpace($cursor)) {
        $candidate = Join-Path $cursor 'Ny mappe (49)\samples\Game3D\Game3D.csproj'
        if (Test-Path -LiteralPath $candidate -PathType Leaf) { return $cursor }
        $parent = Split-Path -Parent $cursor
        if ([string]::IsNullOrWhiteSpace($parent) -or $parent -eq $cursor) { break }
        $cursor = $parent
    }
    throw 'Could not locate the repository. Extract WorldStreamSharedSpawnFix directly inside E:\mmorpggo\testbeta1.'
}

function Get-GitBlobSha1([string] $Path) {
    $source = [System.IO.File]::ReadAllText($Path)
    $source = $source.Replace("`r`n", "`n").Replace("`r", "`n")
    $content = [System.Text.Encoding]::UTF8.GetBytes($source)
    $header = [System.Text.Encoding]::UTF8.GetBytes("blob $($content.Length)`0")
    $payload = New-Object byte[] ($header.Length + $content.Length)
    [Array]::Copy($header, 0, $payload, 0, $header.Length)
    [Array]::Copy($content, 0, $payload, $header.Length, $content.Length)
    $sha = [System.Security.Cryptography.SHA1]::Create()
    try { return [BitConverter]::ToString($sha.ComputeHash($payload)).Replace('-', '').ToLowerInvariant() }
    finally { $sha.Dispose() }
}

function Assert-AllowedHash([string] $Name, [string] $Path, [string[]] $Allowed) {
    $actual = Get-GitBlobSha1 $Path
    if ($Allowed -contains $actual) { return $actual }
    throw "$Name has unrecognized local changes (blob $actual). Nothing was overwritten. Back up or merge your local edits first."
}

$RepoRoot = Find-RepositoryRoot
$GameRoot = Join-Path $RepoRoot 'Ny mappe (49)\samples\Game3D'
$ProjectPath = Join-Path $GameRoot 'Game3D.csproj'
$BridgePath = Join-Path $GameRoot 'WorldStreamMultiplayerBridge.cs'
$NetClientPath = Join-Path $GameRoot 'NetClient.cs'
$BuildSettingsPath = Join-Path $GameRoot 'BuildSettings.json'
$WorldMapPath = Join-Path $GameRoot 'WorldMap.json'
$PlayerControllerPath = Join-Path $GameRoot 'Scripts\Player\PlayerController.cs'

$PackageBridge = Join-Path $PSScriptRoot 'WorldStreamMultiplayerBridge.cs'
$PackageNetClient = Join-Path $PSScriptRoot 'NetClient.cs'
$PackageBuildSettings = Join-Path $PSScriptRoot 'BuildSettings.json'
$PackageWorldMap = Join-Path $PSScriptRoot 'WorldMap.json'

foreach ($path in @($ProjectPath, $BridgePath, $NetClientPath, $BuildSettingsPath, $PlayerControllerPath, $WorldMapPath, $PackageBridge, $PackageNetClient, $PackageBuildSettings, $PackageWorldMap)) {
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) { throw "Required file missing: $path. Nothing was changed." }
}

# Verify .NET 11 before touching files.
$sdkList = (& dotnet --list-sdks 2>&1 | Out-String)
if ($LASTEXITCODE -ne 0 -or $sdkList -notmatch '(?m)^11\.0\.') {
    throw "The .NET 11 SDK is required. Install SDK 11.0.100 or newer from https://dotnet.microsoft.com/en-us/download/dotnet/11.0.`nDetected SDKs:`n$sdkList"
}

# Avoid the DLL-locking failure seen when Game3D windows are still running.
$runningGames = @(Get-Process -Name Game3D -ErrorAction SilentlyContinue)
if ($runningGames.Count -gt 0) {
    $pids = ($runningGames | ForEach-Object { $_.Id }) -join ', '
    throw "Close all Game3D windows before installing/building. Running Game3D PIDs: $pids. No files were changed."
}

# Accept only the inspected beta1a files or the earlier lifecycle-fix package files.
# If a user's files were edited independently, stop rather than replacing integrations.
$null = Assert-AllowedHash 'WorldStreamMultiplayerBridge.cs' $BridgePath @(
    '0ec98e222bc1fa14ccf1dc8c9e5a8ffb0ddce478', # beta1a
    '41acda65a3f85e0f63b5523df05b39720533b076', # previous lifecycle repair
    '9cc257ee6bd239c826120b42682dab0a93ce1901', # earlier combined repair
    '5b9782117193c7ac39d139ba2dca1dd4f3c3d3a6'  # current shared-spawn repair
)
$null = Assert-AllowedHash 'NetClient.cs' $NetClientPath @(
    '01007ca4b9646acf73b720d1d555f66b59e2ef9d', # beta1a
    'fcfce29e5fa02fe87aef13664efbd642b5af989a'  # previous lifecycle repair
)
$null = Assert-AllowedHash 'BuildSettings.json' $BuildSettingsPath @(
    '91f30db936831d3f2a764fc0f8e3b73e11385846', # beta1a
    '8c77069bb538ea406e063da75ff24d9ea1e97e08'  # previous lifecycle repair
)
$null = Assert-AllowedHash 'WorldMap.json' $WorldMapPath @(
    '086f8a5540c1a27d32ce0de554dec12ceb9c56da', # beta1a
    '62e488c0b47bb87e56b8cf1ef636879da3a557b3'                 # shared-spawn repair
)

$playerText = [System.IO.File]::ReadAllText($PlayerControllerPath).Replace("`r`n", "`n").Replace("`r", "`n")
$playerAlreadyPatched = $playerText.Contains('ApplySharedTestSpawnOffset') -and $playerText.Contains('RIFTWORLD_SHARED_SPAWN')
if (-not $playerAlreadyPatched) {
    $playerSha = Get-GitBlobSha1 $PlayerControllerPath
    if ($playerSha -ne '436c63e286be733e0eae465f01e04f6dfe6fdaab') {
        throw "PlayerController.cs has local changes (blob $playerSha). The shared-spawn patch cannot safely merge it automatically. Nothing was changed."
    }
}

# Validate the packaged JSON before writing anything.
$null = Get-Content -LiteralPath $PackageBuildSettings -Raw | ConvertFrom-Json
$null = Get-Content -LiteralPath $PackageWorldMap -Raw | ConvertFrom-Json

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$backupDir = Join-Path $RepoRoot "Backups\WorldStreamSharedSpawnFix\$stamp"
New-Item -ItemType Directory -Path $backupDir -Force | Out-Null
foreach ($path in @($BridgePath, $NetClientPath, $BuildSettingsPath, $WorldMapPath, $PlayerControllerPath)) {
    Copy-Item -LiteralPath $path -Destination (Join-Path $backupDir ([System.IO.Path]::GetFileName($path))) -Force
}

$utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$installed = $false
try {
    # Full source files are copied only after their current Git blob hashes pass the safety checks.
    [System.IO.File]::Copy($PackageBridge, $BridgePath, $true)
    [System.IO.File]::Copy($PackageNetClient, $NetClientPath, $true)
    [System.IO.File]::Copy($PackageBuildSettings, $BuildSettingsPath, $true)
    [System.IO.File]::Copy($PackageWorldMap, $WorldMapPath, $true)

    if (-not $playerAlreadyPatched) {
        $startPattern = '(?s)(public override void Start\(\)\s*\{\s*)(_groundY = Transform\.Position\.Y;)'
        $startRegex = [regex]::new($startPattern)
        if (-not $startRegex.IsMatch($playerText)) {
            throw 'Could not locate the expected PlayerController.Start() block. The original source files will be restored.'
        }
        $playerText = $startRegex.Replace($playerText, '$1ApplySharedTestSpawnOffset();' + "`n        " + '$2', 1)

        $helper = @'
    private static int SharedSpawnProfileSlot()
    {
        string profile = Environment.GetEnvironmentVariable("RIFTWORLD_PROFILE") ?? "default";
        int slot = 0;
        foreach (char character in profile)
            slot = (slot * 31 + char.ToUpperInvariant(character)) % 5;
        return slot;
    }

    private void ApplySharedTestSpawnOffset()
    {
        if (!string.Equals(
            Environment.GetEnvironmentVariable("RIFTWORLD_SHARED_SPAWN"),
            "1",
            StringComparison.OrdinalIgnoreCase))
            return;

        string profile = Environment.GetEnvironmentVariable("RIFTWORLD_PROFILE") ?? "default";
        var spawn = Transform.Position;
        spawn.X += SharedSpawnProfileSlot() * 1.5f;
        Transform.Position = spawn;
        Console.WriteLine($"[Player] Shared test spawn: profile={profile}, position=({spawn.X:0.0}, {spawn.Y:0.0}, {spawn.Z:0.0})");
    }

'@
        $helperAnchor = '    private void SetupCamera()'
        if (-not $playerText.Contains($helperAnchor)) {
            throw 'Could not locate PlayerController.SetupCamera() to insert the shared-spawn helper. The original files will be restored.'
        }
        $playerText = $playerText.Replace($helperAnchor, $helper + $helperAnchor)
        [System.IO.File]::WriteAllText($PlayerControllerPath, $playerText, $utf8NoBom)
    }

    $installed = $true
    Write-Host ''
    Write-Host 'WORLDSTREAM SHARED SPAWN FIX INSTALLED' -ForegroundColor Green
    Write-Host ' - Client A and Client B start in the same scene and spawn area.'
    Write-Host ' - Profiles receive stable offsets of 1.5 world units so avatars do not overlap.'
    Write-Host ' - WorldStream publishes the actual PlayerController position and facing direction.'
    Write-Host ' - A fallback shared spawn is used if a scene has not created PlayerController yet.'
    Write-Host ' - The missing NewScene map entry was removed so WorldStreamer does not try to load a deleted scene.'
    Write-Host ' - Each client keeps its own SpacetimeDB identity and token.'
    Write-Host ' - Reconnect, stale-presence, deduplication, and the existing RPG character data remain integrated.'
    Write-Host "Backup: $backupDir"
    Write-Host ''

    Push-Location $RepoRoot
    try {
        & dotnet build $ProjectPath --framework net11.0 -p:SharpTfm=net11.0 -p:UseSdkRoslyn=true
        if ($LASTEXITCODE -ne 0) { throw "The .NET 11 build failed with exit code $LASTEXITCODE." }
    }
    finally { Pop-Location }

    Write-Host ''
    Write-Host 'BUILD SUCCEEDED for net11.0.' -ForegroundColor Green
    Write-Host "Backup retained at: $backupDir"
    Write-Host 'Next: run .\Start-TwoClients.ps1 to open Client A and Client B.'
}
catch {
    if ($installed -or (Test-Path -LiteralPath (Join-Path $backupDir 'WorldStreamMultiplayerBridge.cs'))) {
        foreach ($name in @('WorldStreamMultiplayerBridge.cs', 'NetClient.cs', 'BuildSettings.json', 'WorldMap.json', 'PlayerController.cs')) {
            $backup = Join-Path $backupDir $name
            if (Test-Path -LiteralPath $backup) {
                $target = Join-Path $GameRoot $(if ($name -eq 'PlayerController.cs') { 'Scripts\Player\PlayerController.cs' } else { $name })
                Copy-Item -LiteralPath $backup -Destination $target -Force
            }
        }
        Write-Host 'Original files restored from the timestamped backup.' -ForegroundColor Yellow
    }
    throw
}
