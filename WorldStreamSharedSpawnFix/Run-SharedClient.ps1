param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^[A-Ea-e]$')]
    [string] $Profile
)
$ErrorActionPreference = 'Stop'

$cursor = $PSScriptRoot
$repoRoot = $null
while (-not [string]::IsNullOrWhiteSpace($cursor)) {
    if (Test-Path -LiteralPath (Join-Path $cursor 'Ny mappe (49)\samples\Game3D\Game3D.csproj') -PathType Leaf) {
        $repoRoot = $cursor
        break
    }
    $parent = Split-Path -Parent $cursor
    if ([string]::IsNullOrWhiteSpace($parent) -or $parent -eq $cursor) { break }
    $cursor = $parent
}
if (-not $repoRoot) { throw 'Could not locate the repository. Keep WorldStreamSharedSpawnFix directly inside the repository root.' }

$gameRoot = Join-Path $repoRoot 'Ny mappe (49)\samples\Game3D'
$project = Join-Path $gameRoot 'Game3D.csproj'
if (-not (Test-Path -LiteralPath $project -PathType Leaf)) { throw "Game3D project not found: $project" }

$env:RIFTWORLD_SHARED_SPAWN = '1'
Set-Location -LiteralPath $gameRoot
Write-Host "Starting RiftWorld Client $Profile in shared spawn mode (.NET 11)..." -ForegroundColor Cyan
Write-Host 'Expected spawn area: NewScene1, around (0, 0.9, -4), with a profile-specific 1.5-unit offset.'
& dotnet run --no-build --framework net11.0 --project $project -- --player --client $Profile
if ($LASTEXITCODE -ne 0) {
    Write-Host "Client $Profile exited with code $LASTEXITCODE." -ForegroundColor Yellow
    Read-Host 'Press Enter to close this client window'
}
