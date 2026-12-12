param(
    [Parameter(Mandatory = $true)]
    [string]$Destination
)
$ErrorActionPreference = 'Stop'

if (Test-Path $Destination) {
    throw "Destination already exists. Choose a new isolated folder: $Destination"
}

$Parent = Split-Path -Parent $Destination
if ($Parent -and !(Test-Path $Parent)) {
    New-Item -ItemType Directory -Path $Parent -Force | Out-Null
}

git clone --branch v2.17.0 --depth 1 https://github.com/clockworklabs/SpacetimeDB.git $Destination
if ($LASTEXITCODE -ne 0) {
    throw 'Git clone failed. No source patch was applied.'
}

$Tag = (& git -C $Destination describe --tags --exact-match HEAD 2>$null | Out-String).Trim()
if ($Tag -ne 'v2.17.0') {
    throw "Expected exact SpacetimeDB tag v2.17.0; got '$Tag'."
}

Write-Host "SpacetimeDB v2.17.0 source ready: $Destination" -ForegroundColor Green
