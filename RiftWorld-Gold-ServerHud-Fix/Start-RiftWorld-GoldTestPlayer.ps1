[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^[A-Za-z0-9_-]{1,32}$')]
    [string]$Profile,
    [string]$Game3DRoot = 'E:\mmorpggo\testbeta1\Ny mappe (49)\samples\Game3D'
)

$ErrorActionPreference = 'Stop'
$project = Join-Path $Game3DRoot 'Game3D.csproj'
if (-not (Test-Path -LiteralPath $project)) { throw "Game3D project not found: $project" }

# Non-default Game3D profiles persist their own identity token under %APPDATA%\RiftWorld.
$token = Join-Path $env:APPDATA ("RiftWorld\game-client-" + $Profile + '.token')
if (Test-Path -LiteralPath $token) {
    throw "Profile '$Profile' already has a saved identity token. Choose a never-used profile name to test a newly created character. Token path: $token"
}

Write-Host "Launching Game3D player mode with new profile '$Profile'." -ForegroundColor Cyan
Write-Host 'After the game opens, enter a character name and press ENTER THE WORLD.'
Write-Host 'That reducer creates the character row. The row should show 1,000 GOLD.'

Push-Location $Game3DRoot
try {
    & dotnet run --project .\Game3D.csproj -c Release -f net11.0 --no-build -- --player --client $Profile
    if ($LASTEXITCODE -ne 0) { throw "Game3D exited with code $LASTEXITCODE" }
}
finally {
    Pop-Location
}
