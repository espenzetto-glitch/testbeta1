[CmdletBinding()]
param(
    [string]$BackendRoot = 'E:\Ny mappe (65)\my-spacetime-app\spacetimedb'
)

$ErrorActionPreference = 'Stop'
$ProjectRoot = $PSScriptRoot
$Wasm = Join-Path $BackendRoot 'bin\Release\net10.0\wasi-wasm\publish\StdbModule.wasm'
$Source = Join-Path $ProjectRoot 'src'
$Stage = Join-Path $Source 'module_bindings.__stage'
$Bindings = Join-Path $Source 'module_bindings'
$BackupRoot = Join-Path $ProjectRoot 'Backups'

Write-Host 'RiftWorld Web Admin Studio - local build' -ForegroundColor Cyan
Write-Host "Project: $ProjectRoot"
Write-Host "WASM:    $Wasm"

if (!(Test-Path -LiteralPath $Wasm)) {
    throw "The reviewed Maincloud WASM was not found: $Wasm`nBuild the backend first. This script does not publish anything."
}

$wasmBytes = [IO.File]::ReadAllBytes($Wasm)
if ($wasmBytes.Length -lt 8 -or $wasmBytes[0] -ne 0 -or $wasmBytes[1] -ne 0x61 -or $wasmBytes[2] -ne 0x73 -or $wasmBytes[3] -ne 0x6D) {
    throw 'The WASM file header is invalid. No bindings were generated.'
}

$node = Get-Command node -ErrorAction SilentlyContinue
$npm = Get-Command npm -ErrorAction SilentlyContinue
$spacetime = Get-Command spacetime -ErrorAction SilentlyContinue
if (!$node) { throw 'Node.js was not found. Install Node.js 22 or newer, then reopen PowerShell.' }
if (!$npm) { throw 'npm was not found. Reinstall Node.js with npm enabled.' }
if (!$spacetime) { throw 'SpacetimeDB CLI was not found.' }

$nodeVersionText = (& node --version).Trim()
if ($nodeVersionText -notmatch '^v(\d+)\.(\d+)\.' -or [int]$Matches[1] -lt 22 -or ([int]$Matches[1] -eq 22 -and [int]$Matches[2] -lt 12)) {
    throw "Node.js 22.12 or newer (or Node 24+) is required by Vite 8. Detected: $nodeVersionText"
}

$cliVersion = (& spacetime --version 2>&1 | Select-Object -First 1 | Out-String).Trim()
Write-Host "Node:     $nodeVersionText"
Write-Host "CLI:      $cliVersion"
Write-Host "WASM:     $($wasmBytes.Length) bytes"
Write-Host "SHA-256:  $((Get-FileHash -LiteralPath $Wasm -Algorithm SHA256).Hash)"

if (Test-Path -LiteralPath $Stage) {
    Remove-Item -LiteralPath $Stage -Recurse -Force
}
New-Item -ItemType Directory -Path $Stage -Force | Out-Null

Write-Host "`nGenerating TypeScript bindings from the exact built WASM..." -ForegroundColor Cyan
& spacetime generate --lang typescript --bin-path $Wasm --out-dir $Stage --no-config
if ($LASTEXITCODE -ne 0) { throw "spacetime generate failed with exit code $LASTEXITCODE" }
if (!(Test-Path -LiteralPath (Join-Path $Stage 'index.ts'))) {
    $generated = Get-ChildItem -LiteralPath $Stage -Recurse -Filter 'index.ts' -File | Select-Object -First 1
    if (!$generated) { throw "Generated TypeScript binding index.ts was not found in $Stage" }
    if ($generated.DirectoryName -ne $Stage) {
        $nested = $generated.DirectoryName
        $flatStage = Join-Path $Source 'module_bindings.__flat'
        if (Test-Path $flatStage) { Remove-Item $flatStage -Recurse -Force }
        New-Item -ItemType Directory -Path $flatStage -Force | Out-Null
        Get-ChildItem -LiteralPath $nested -Force | ForEach-Object { Move-Item -LiteralPath $_.FullName -Destination $flatStage }
        Remove-Item -LiteralPath $Stage -Recurse -Force
        Move-Item -LiteralPath $flatStage -Destination $Stage
    }
}

$indexText = Get-Content -LiteralPath (Join-Path $Stage 'index.ts') -Raw
foreach ($required in @('DbConnection', 'tables')) {
    if ($indexText -notmatch [regex]::Escape($required)) {
        throw "Generated index.ts does not appear to export $required. Inspect generated output before building."
    }
}

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$backup = $null
if (Test-Path -LiteralPath $Bindings) {
    New-Item -ItemType Directory -Path $BackupRoot -Force | Out-Null
    $backup = Join-Path $BackupRoot "ModuleBindings-$stamp"
    Move-Item -LiteralPath $Bindings -Destination $backup
    Write-Host "Previous web bindings backed up to: $backup" -ForegroundColor Yellow
}

try {
    Move-Item -LiteralPath $Stage -Destination $Bindings
    Push-Location $ProjectRoot
    try {
        Write-Host "`nInstalling website dependencies..." -ForegroundColor Cyan
        & npm install --no-audit --no-fund
        if ($LASTEXITCODE -ne 0) { throw "npm install failed with exit code $LASTEXITCODE" }

        Write-Host "`nBuilding the web application..." -ForegroundColor Cyan
        & npm run build
        if ($LASTEXITCODE -ne 0) { throw "npm run build failed with exit code $LASTEXITCODE" }
    }
    finally {
        Pop-Location
    }
}
catch {
    if (Test-Path -LiteralPath $Bindings) {
        $failed = Join-Path $BackupRoot "FailedBindings-$stamp"
        New-Item -ItemType Directory -Path $BackupRoot -Force | Out-Null
        Move-Item -LiteralPath $Bindings -Destination $failed
        Write-Warning "Generated bindings from this attempt were retained at: $failed"
    }
    if ($backup -and (Test-Path -LiteralPath $backup)) {
        Move-Item -LiteralPath $backup -Destination $Bindings
        Write-Warning 'The previous web bindings were restored.'
    }
    throw
}

Write-Host "`nWEB ADMIN STUDIO BUILD PASSED." -ForegroundColor Green
Write-Host "Website output: $(Join-Path $ProjectRoot 'dist')"
Write-Host 'No Game3D source files were changed.'
Write-Host 'No backend source files were changed.'
Write-Host 'No database was published or modified.'
Write-Host "Run .\Start-WebAdminStudio.ps1 to launch on http://127.0.0.1:4174"
