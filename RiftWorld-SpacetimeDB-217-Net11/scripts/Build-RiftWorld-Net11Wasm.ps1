[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$SpacetimeDBSourceRoot,
    [Parameter(Mandatory = $true)]
    [string]$ServerRoot,
    [Parameter(Mandatory = $true)]
    [string]$LocalNuGetFeed,
    [string]$WasiSdkVersion = '29'
)
$ErrorActionPreference = 'Stop'

$PatchedCli = Join-Path $SpacetimeDBSourceRoot 'target\release\spacetimedb-cli.exe'
$ServerProject = Join-Path $ServerRoot 'StdbModule.csproj'
$ServerGlobalJson = Join-Path $ServerRoot 'global.json'
$BuildInfoPath = Join-Path $LocalNuGetFeed 'riftworld-net11-build-info.json'
foreach ($Path in @($PatchedCli, $ServerProject, $ServerGlobalJson, $BuildInfoPath)) {
    if (!(Test-Path -LiteralPath $Path)) { throw "Required file is missing: $Path" }
}
Push-Location $ServerRoot
try {
    $Sdk = (& dotnet --version | Out-String).Trim()
    $SdkExitCode = $LASTEXITCODE
}
finally { Pop-Location }
if ($SdkExitCode -ne 0 -or $Sdk -notmatch '^11\.') { throw "RiftWorld server global.json must select SDK 11. Current SDK: $Sdk" }
$BuildInfo = Get-Content -LiteralPath $BuildInfoPath -Raw | ConvertFrom-Json
if ($BuildInfo.PreviewPackageVersion -ne '2.17.0-net11.0-preview.1') { throw 'The local runtime package preview version does not match this build script.' }
if ($BuildInfo.LocalNuGetFeed -ne [System.IO.Path]::GetFullPath($LocalNuGetFeed)) { throw 'Local feed path differs from the one used to build the runtime packages.' }

$PreviousWasiSdkVersion = $env:SPACETIMEDB_WASI_SDK_VERSION
$PreviousLocation = Get-Location
try {
    $env:SPACETIMEDB_WASI_SDK_VERSION = $WasiSdkVersion
    Set-Location $ServerRoot
    Write-Host "Using .NET SDK $Sdk; SpacetimeDB host ABI remains spacetime_10.x." -ForegroundColor Cyan
    Write-Host 'Invoking the locally patched SpacetimeDB v2.17.0 CLI (build only)...'
    & $PatchedCli build --module-path $ServerRoot --dotnet-version 11
    $BuildCode = $LASTEXITCODE
}
finally {
    Set-Location $PreviousLocation
    if ($null -eq $PreviousWasiSdkVersion) {
        Remove-Item Env:SPACETIMEDB_WASI_SDK_VERSION -ErrorAction SilentlyContinue
    } else {
        $env:SPACETIMEDB_WASI_SDK_VERSION = $PreviousWasiSdkVersion
    }
}
if ($BuildCode -ne 0) { throw "Patched SpacetimeDB 2.17.0 build failed with exit code $BuildCode. Nothing was published." }

$Wasm = Get-ChildItem -LiteralPath (Join-Path $ServerRoot 'bin') -Filter 'StdbModule.wasm' -Recurse -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -match '[\\/]Release[\\/]net11\.0[\\/]' } |
    Sort-Object LastWriteTime -Descending |
    Select-Object -First 1
if ($null -eq $Wasm) { throw 'CLI reported success, but no StdbModule.wasm was found under bin/Release/net11.0.' }
Write-Host "`nNET11 WASM MODULE BUILD SUCCEEDED:" -ForegroundColor Green
Write-Host $Wasm.FullName
Write-Host 'This script does not publish to local or Maincloud databases.'
