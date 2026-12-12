[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)] [string]$ServerRoot,
    [Parameter(Mandatory = $true)] [string]$SpacetimeDBSourceRoot,
    [Parameter(Mandatory = $true)] [string]$LocalNuGetFeed
)
$ErrorActionPreference = 'Stop'

$Failed = @()
function Check([bool]$Condition, [string]$Message) {
    if ($Condition) { Write-Host "PASS  $Message" -ForegroundColor Green }
    else { Write-Host "FAIL  $Message" -ForegroundColor Red; $script:Failed += $Message }
}

Push-Location $ServerRoot
try {
    $Sdk = (& dotnet --version | Out-String).Trim()
    $SdkCode = $LASTEXITCODE
}
finally { Pop-Location }
Check ($SdkCode -eq 0 -and $Sdk -match '^11\.') "Server SDK is .NET 11 (selected: $Sdk)"

$Project = Join-Path $ServerRoot 'StdbModule.csproj'
$Probe = Join-Path $ServerRoot 'RiftWorldNet11\Net11UnionProbe.Module.cs'
$ProjectText = if (Test-Path -LiteralPath $Project) { [System.IO.File]::ReadAllText($Project) } else { '' }
Check ($ProjectText -match '<TargetFramework>net11\.0</TargetFramework>') 'RiftWorld module targets net11.0'
Check ($ProjectText -match '<LangVersion>15\.0</LangVersion>') 'RiftWorld module selects C# 15'
Check (Test-Path -LiteralPath $Probe) 'C# 15 union probe source exists'
Check ($ProjectText -match '2\.17\.0-net11\.0-preview\.1') 'Project references the local SpacetimeDB 2.17 net11 preview runtime'

$BsatnPackage = Join-Path $LocalNuGetFeed 'SpacetimeDB.BSATN.Runtime.2.17.0-net11.0-preview.1.nupkg'
$RuntimePackage = Join-Path $LocalNuGetFeed 'SpacetimeDB.Runtime.2.17.0-net11.0-preview.1.nupkg'
$BuildInfoPath = Join-Path $LocalNuGetFeed 'riftworld-net11-build-info.json'
Check (Test-Path -LiteralPath $BsatnPackage) 'Local preview BSATN runtime package exists'
Check (Test-Path -LiteralPath $RuntimePackage) 'Local preview SpacetimeDB runtime package exists'
Check (Test-Path -LiteralPath $BuildInfoPath) 'Patched CLI build manifest exists'

$Tag = (& git -C $SpacetimeDBSourceRoot describe --tags --exact-match HEAD 2>$null | Out-String).Trim()
Check ($LASTEXITCODE -eq 0 -and $Tag -eq 'v2.17.0') "SpacetimeDB source is exactly v2.17.0 (tag: $Tag)"
$PatchedCli = Join-Path $SpacetimeDBSourceRoot 'target\release\spacetimedb-cli.exe'
Check (Test-Path -LiteralPath $PatchedCli) 'Local patched SpacetimeDB CLI executable exists'
$RuntimeTargets = Join-Path $SpacetimeDBSourceRoot 'crates/bindings-csharp/Runtime/build/SpacetimeDB.Runtime.targets'
$TargetsText = if (Test-Path -LiteralPath $RuntimeTargets) { [System.IO.File]::ReadAllText($RuntimeTargets) } else { '' }
Check ($TargetsText -match 'TargetFramework.StartsWith\(''net11\.''\)' -and $TargetsText -match '<SpacetimeNamespace>spacetime_10\.0</SpacetimeNamespace>' -and $TargetsText -notmatch 'spacetime_11\.') 'Runtime has net11 path and preserves the v2.17 spacetime_10.x ABI'

if ($Failed.Count -gt 0) {
    throw ("Readiness checks failed: " + ($Failed -join '; '))
}
Write-Host "`nAll static readiness checks passed. This does not replace a WASM build or local-host test." -ForegroundColor Green
