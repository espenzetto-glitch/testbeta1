[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$SpacetimeDBSourceRoot,
    [Parameter(Mandatory = $true)]
    [string]$LocalNuGetFeed,
    [string]$PreviewPackageVersion = '2.17.0-net11.0-preview.1'
)
$ErrorActionPreference = 'Stop'

function Invoke-Checked([string]$FilePath, [string[]]$ArgumentList, [string]$WorkingDirectory, [string]$Label) {
    Write-Host "`n--- $Label ---" -ForegroundColor Cyan
    Push-Location $WorkingDirectory
    try {
        & $FilePath @ArgumentList
        $Code = $LASTEXITCODE
    }
    finally { Pop-Location }
    if ($Code -ne 0) { throw "$Label failed with exit code $Code." }
}

$Tag = (& git -C $SpacetimeDBSourceRoot describe --tags --exact-match HEAD 2>$null | Out-String).Trim()
if ($LASTEXITCODE -ne 0 -or $Tag -ne 'v2.17.0') { throw "Expected exact v2.17.0 source. Found '$Tag'." }
$SdkNow = (& dotnet --version | Out-String).Trim()
if ($LASTEXITCODE -ne 0 -or $SdkNow -notmatch '^11\.') { throw "Run this script from a directory selecting .NET SDK 11. Current SDK: $SdkNow" }

$LlvmProbe = Join-Path $PSScriptRoot 'Test-Net11LlvmPackages.ps1'
& $LlvmProbe
if ($LASTEXITCODE -ne 0) { throw 'LLVM 11 preflight failed. No runtime packages or CLI were built.' }

if (!(Test-Path -LiteralPath $LocalNuGetFeed)) { New-Item -ItemType Directory -Path $LocalNuGetFeed -Force | Out-Null }
$RuntimeProject = Join-Path $SpacetimeDBSourceRoot 'crates/bindings-csharp/Runtime/Runtime.csproj'
$BsatnProject = Join-Path $SpacetimeDBSourceRoot 'crates/bindings-csharp/BSATN.Runtime/BSATN.Runtime.csproj'
$GlobalJson = Join-Path $SpacetimeDBSourceRoot 'global.json'
if (!(Test-Path -LiteralPath $RuntimeProject) -or !(Test-Path -LiteralPath $BsatnProject) -or !(Test-Path -LiteralPath $GlobalJson)) {
    throw 'SpacetimeDB v2.17 runtime source tree is incomplete.'
}

$OriginalGlobalJson = [System.IO.File]::ReadAllBytes($GlobalJson)
$Sdk11Json = @'
{
  "sdk": {
    "version": "11.0.100",
    "rollForward": "latestPatch"
  }
}
'@
$Utf8 = New-Object System.Text.UTF8Encoding($false)
try {
    # Upstream v2.17 pins the source checkout to SDK 10. Temporarily select SDK 11
    # only while compiling the net11 runtime packages; restore the upstream file in finally.
    [System.IO.File]::WriteAllText($GlobalJson, $Sdk11Json, $Utf8)
    $SourceSdk = (& dotnet --version | Out-String).Trim()
    if ($LASTEXITCODE -ne 0 -or $SourceSdk -notmatch '^11\.') { throw "SDK 11 was not selected in patched source tree: $SourceSdk" }

    $BsatnArgs = @(
        'pack', $BsatnProject, '-c', 'Release', '-f', 'net11.0',
        '-o', $LocalNuGetFeed,
        "-p:Version=$PreviewPackageVersion",
        "-p:PackageVersion=$PreviewPackageVersion"
    )
    Invoke-Checked 'dotnet' $BsatnArgs $SpacetimeDBSourceRoot 'Pack SpacetimeDB.BSATN.Runtime net11.0'

    $RuntimeArgs = @(
        'pack', $RuntimeProject, '-c', 'Release', '-f', 'net11.0',
        '-o', $LocalNuGetFeed,
        "-p:Version=$PreviewPackageVersion",
        "-p:PackageVersion=$PreviewPackageVersion"
    )
    Invoke-Checked 'dotnet' $RuntimeArgs $SpacetimeDBSourceRoot 'Pack SpacetimeDB.Runtime net11.0'
}
finally {
    [System.IO.File]::WriteAllBytes($GlobalJson, $OriginalGlobalJson)
    Write-Host 'Restored the upstream source checkout global.json.' -ForegroundColor Green
}

$BsatnNupkg = Join-Path $LocalNuGetFeed "SpacetimeDB.BSATN.Runtime.$PreviewPackageVersion.nupkg"
$RuntimeNupkg = Join-Path $LocalNuGetFeed "SpacetimeDB.Runtime.$PreviewPackageVersion.nupkg"
if (!(Test-Path -LiteralPath $BsatnNupkg) -or !(Test-Path -LiteralPath $RuntimeNupkg)) {
    throw "Expected preview packages are missing from $LocalNuGetFeed. Check the pack output."
}

Invoke-Checked 'cargo' @('build', '--release', '-p', 'spacetimedb-cli') $SpacetimeDBSourceRoot 'Build patched SpacetimeDB 2.17.0 CLI'
$PatchedCli = Join-Path $SpacetimeDBSourceRoot 'target\release\spacetimedb-cli.exe'
if (!(Test-Path -LiteralPath $PatchedCli)) {
    throw "Patched CLI executable not found: $PatchedCli"
}

$BuildInfo = [ordered]@{
    SpacetimeDBTag = 'v2.17.0'
    PreviewPackageVersion = $PreviewPackageVersion
    LocalNuGetFeed = [System.IO.Path]::GetFullPath($LocalNuGetFeed)
    PatchedCli = $PatchedCli
    BuiltUtc = [DateTime]::UtcNow.ToString('o')
    Published = $false
}
$InfoPath = Join-Path $LocalNuGetFeed 'riftworld-net11-build-info.json'
[System.IO.File]::WriteAllText($InfoPath, ($BuildInfo | ConvertTo-Json -Depth 5), $Utf8)
Write-Host "`nNET11 runtime packages and patched CLI built." -ForegroundColor Green
Write-Host "Local feed: $LocalNuGetFeed"
Write-Host "Patched CLI: $PatchedCli"
Write-Host 'No Maincloud deployment was performed.'
