[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$RepoRoot,
    [string]$ProfileA = 'mp-a',
    [string]$ProfileB = 'mp-b',
    [switch]$SkipBuild
)

$ErrorActionPreference = 'Stop'
$RepoRoot = [IO.Path]::GetFullPath($RepoRoot)
$GameRoot = Join-Path $RepoRoot 'Ny mappe (49)'
$Project = Join-Path $GameRoot 'samples\Game3D\Game3D.csproj'

foreach ($profile in @($ProfileA, $ProfileB)) {
    if ($profile -notmatch '^[A-Za-z0-9_-]{1,32}$') {
        throw "Invalid client profile '$profile'. Use 1-32 letters, numbers, hyphens or underscores."
    }
}
if ($ProfileA -eq $ProfileB) { throw 'ProfileA and ProfileB must be different so they use different client tokens.' }
if (-not (Test-Path -LiteralPath $Project -PathType Leaf)) { throw "Game3D project not found: $Project" }

if (-not $SkipBuild) {
    Write-Host 'Building Game3D before starting the two clients...' -ForegroundColor Cyan
    & dotnet build $Project -c Release
    if ($LASTEXITCODE -ne 0) { throw "Game3D build failed with exit code $LASTEXITCODE. Clients were not launched." }
}

function Start-GameClient([string]$Profile) {
    $quotedProject = $Project.Replace("'", "''")
    $command = "Set-Location -LiteralPath '$GameRoot'; Write-Host 'WORLD PLOT TEST CLIENT: $Profile' -ForegroundColor Cyan; dotnet run --project '$quotedProject' -c Release --no-build -- --player --client '$Profile'"
    $encoded = [Convert]::ToBase64String([Text.Encoding]::Unicode.GetBytes($command))
    Start-Process -FilePath (Join-Path $PSHOME 'powershell.exe') `
        -WorkingDirectory $GameRoot `
        -ArgumentList @('-NoExit', '-EncodedCommand', $encoded) | Out-Null
}

Start-GameClient $ProfileA
Start-Sleep -Seconds 2
Start-GameClient $ProfileB

Write-Host ''
Write-Host "Started two clients: '$ProfileA' and '$ProfileB'." -ForegroundColor Green
Write-Host 'Each client has its own RiftWorld token file because the profiles differ.'
Write-Host 'In each game, press F8 to open WORLD PLOTS / MULTIPLAYER SYNC TEST.'
Write-Host 'The panel compares plot ownership and saved-object snapshots between these local client processes.'
