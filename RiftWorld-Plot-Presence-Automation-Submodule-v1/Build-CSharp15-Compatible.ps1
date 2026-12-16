[CmdletBinding()]
param(
    [string]$BackendRoot = "E:\Ny mappe (65)\my-spacetime-app\spacetimedb",
    [string]$Game3DRoot = "E:\mmorpggo\testbeta1\Ny mappe (49)\samples\Game3D"
)

$ErrorActionPreference = "Stop"

$BackendProject = Join-Path $BackendRoot "StdbModule.csproj"
$SubmoduleProject = Join-Path $BackendRoot "libraries\RiftWorldPlotPresenceAutomation\RiftWorldPlotPresenceAutomation.csproj"
$Bindings = Join-Path $Game3DRoot "WorldStreamCSharpBindings"
$Wasm = Join-Path $BackendRoot "bin\Release\net10.0\wasi-wasm\publish\StdbModule.wasm"

foreach ($path in @($BackendProject, $SubmoduleProject, (Join-Path $Game3DRoot "Game3D.csproj"))) {
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Required project file is missing: $path"
    }
}

function Read-MSBuildProperty([string]$Project, [string]$Property) {
    $output = & dotnet msbuild $Project ("-getProperty:" + $Property) 2>&1
    if ($LASTEXITCODE -ne 0) {
        throw "Could not read MSBuild property $Property from $Project. $($output -join [Environment]::NewLine)"
    }
    return (($output | Out-String).Trim())
}

Write-Host "`n=== VERIFY C# LANGUAGE BOUNDARY ==="
$rootLanguage = Read-MSBuildProperty $BackendProject "LangVersion"
$rootTarget = Read-MSBuildProperty $BackendProject "TargetFramework"
$submoduleLanguage = Read-MSBuildProperty $SubmoduleProject "LangVersion"
$submoduleTarget = Read-MSBuildProperty $SubmoduleProject "TargetFramework"

Write-Host "Main RiftWorld module: TargetFramework=$rootTarget, LangVersion=$rootLanguage"
Write-Host "Presence automation submodule: TargetFramework=$submoduleTarget, LangVersion=$submoduleLanguage"

if ($rootTarget -ne "net10.0" -or $rootLanguage -ne "15.0") {
    throw "The main module must remain net10.0 / C# 15.0. This script will not downgrade or rewrite it."
}
if ($submoduleTarget -ne "net10.0" -or $submoduleLanguage -ne "14.0") {
    throw "The SpacetimeDB submodule must remain net10.0 / C# 14.0 under the current documented submodule boundary. Do not pass a global LangVersion override."
}

$backendText = [System.IO.File]::ReadAllText($BackendProject)
if ($backendText -notmatch 'PackageReference\s+Include="Microsoft\.Net\.Compilers\.Toolset"\s+Version="5\.12\.0"') {
    throw "Main backend is missing the existing Microsoft.Net.Compilers.Toolset 5.12.0 reference."
}

# Important: do NOT pass -p:LangVersion=15.0. A command-line global property
# would override the submodule project's separate C# 14 setting as well.
Set-Location $BackendRoot
Write-Host "`n=== BUILD ROOT MODULE WITH C# 15 HOST + C# 14 SUBMODULE ==="

dotnet publish .\StdbModule.csproj `
    -c Release `
    -f net10.0 `
    -r wasi-wasm `
    -p:TargetFramework=net10.0 `
    -p:RiftWorldBackendBuild=true

if ($LASTEXITCODE -ne 0) {
    throw "Backend WASM build failed. No bindings generated and nothing published remotely."
}
if (-not (Test-Path -LiteralPath $Wasm -PathType Leaf)) {
    throw "Expected compiled module was not found: $Wasm"
}

# Back up the active generated bindings before regeneration.
if (-not (Test-Path -LiteralPath $Bindings -PathType Container)) {
    throw "Active bindings folder was not found: $Bindings"
}
$stamp = Get-Date -Format "yyyyMMdd-HHmmss"
$backup = Join-Path $Game3DRoot ("Backups\PlotPresenceAutomation-CSharp15-" + $stamp)
New-Item -ItemType Directory -Path $backup -Force | Out-Null
Copy-Item -LiteralPath $Bindings -Destination $backup -Recurse -Force
Write-Host "`nBindings backup: $backup"

Write-Host "`n=== GENERATE C# BINDINGS FROM COMPILED WASM ==="
spacetime generate `
    --no-config `
    --lang csharp `
    --bin-path $Wasm `
    --out-dir $Bindings

if ($LASTEXITCODE -ne 0) {
    throw "Binding generation failed. Existing bindings backup remains at $backup"
}

Write-Host "`n=== VERIFY ROOT PRESENCE + SUBMODULE API ==="
$generatedFiles = Get-ChildItem -LiteralPath $Bindings -Filter "*.cs" -File -Recurse
$requiredSymbols = @(
    "RefreshMyWorldPlotGatePresence",
    "WorldPlotGateOccupant",
    "WorldPlotGateBlock",
    "OwnerUpsertWorldPlotPresenceAutomationRule",
    "OwnerDeleteWorldPlotPresenceAutomationRule",
    "PresenceEvent",
    "AutomationRule",
    "AutomationIntent"
)
foreach ($symbol in $requiredSymbols) {
    $hits = @($generatedFiles | Select-String -SimpleMatch $symbol)
    if ($hits.Count -eq 0) {
        throw "Generated C# bindings are missing '$symbol'. Backup remains at $backup"
    }
    Write-Host ("FOUND: " + $symbol + " (" + $hits.Count + " matches)")
}

Set-Location $Game3DRoot
Write-Host "`n=== BUILD GAME3D NET11.0 ==="
dotnet build .\Game3D.csproj -c Release -f net11.0 -p:SharpTfm=net11.0
if ($LASTEXITCODE -ne 0) {
    throw "Game3D build failed. Backend WASM and generated bindings are retained; backup: $backup"
}

Write-Host "`nC# 15 HOST COMPATIBILITY BUILD PASSED." -ForegroundColor Green
Write-Host "Root module compiled with LangVersion 15.0; SpacetimeDB submodule compiled separately with LangVersion 14.0."
Write-Host "No remote publish was performed."
