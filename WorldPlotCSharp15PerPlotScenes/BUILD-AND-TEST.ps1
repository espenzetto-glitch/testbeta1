[CmdletBinding()]
param([string]$RepoRoot = (Get-Location).Path)
$ErrorActionPreference = 'Stop'
if (Test-Path (Join-Path $RepoRoot 'Ny mappe (49)\samples\Game3D\Game3D.csproj')) {
    $ProjectRoot = Join-Path $RepoRoot 'Ny mappe (49)'
} else { $ProjectRoot = $RepoRoot }
$project = Join-Path $ProjectRoot 'samples\Game3D\Game3D.csproj'
if (-not (Test-Path $project)) { throw "Game3D project not found under $RepoRoot" }
dotnet build $project -c Release
if ($LASTEXITCODE -ne 0) { throw "Game3D build failed with exit code $LASTEXITCODE" }
Write-Host 'Game3D build completed.' -ForegroundColor Green
