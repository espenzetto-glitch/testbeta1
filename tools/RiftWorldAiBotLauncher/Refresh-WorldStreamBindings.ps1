[CmdletBinding()]
param(
    [string]$RepoRoot = 'E:\mmorpggo\testbeta1',
    [string]$BackendRoot = 'E:\Ny mappe (65)\my-spacetime-app\spacetimedb'
)

$ErrorActionPreference = 'Stop'
$Bindings = Join-Path $RepoRoot 'Ny mappe (49)\samples\Game3D\WorldStreamCSharpBindings'
$Stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$Backup = Join-Path $RepoRoot "_WorldStreamCSharpBindingsBackups\$Stamp\WorldStreamCSharpBindings"

if (!(Test-Path -LiteralPath (Join-Path $BackendRoot 'StdbModule.csproj'))) {
    throw "Backend project not found: $BackendRoot"
}
if (!(Test-Path -LiteralPath $Bindings)) {
    throw "Current bindings folder not found: $Bindings"
}

Write-Host ''
Write-Host 'REFRESH CURRENT WORLDSTREAM C# CLIENT BINDINGS' -ForegroundColor Cyan
Write-Host "Database: my-spacetime-app-xch90 (maincloud)"
Write-Host "Current bindings: $Bindings"
Write-Host "Backup destination: $Backup"
Write-Warning 'This replaces only the generated WorldStreamCSharpBindings folder. The complete old folder is moved to the timestamped backup first.'
$confirmation = Read-Host 'Type REGENERATE to continue'
if ($confirmation -cne 'REGENERATE') {
    Write-Host 'Cancelled. No files were changed.'
    return
}

New-Item -ItemType Directory -Path (Split-Path $Backup -Parent) -Force | Out-Null

$generateExit = 1
$originalBackendBuildFlag = $env:RiftWorldBackendBuild
$env:RiftWorldBackendBuild = 'true'
try {
    Move-Item -LiteralPath $Bindings -Destination $Backup
    New-Item -ItemType Directory -Path $Bindings -Force | Out-Null

    Push-Location $BackendRoot
    try {
        # backend-local global.json selects .NET SDK 10.0.403 for module codegen/build.
        spacetime generate my-spacetime-app-xch90 `
            --server maincloud `
            --lang csharp `
            --module-path . `
            --out-dir $Bindings `
            --dotnet-version 10
        $generateExit = $LASTEXITCODE
    }
    finally {
        Pop-Location
    }

    if ($generateExit -ne 0) {
        throw "spacetime generate failed with exit code $generateExit."
    }

    $occupantBinding = Get-ChildItem -LiteralPath $Bindings -Recurse -File -Filter '*WorldPlotGateOccupant*.cs' |
        Select-Object -First 1
    $blockBinding = Get-ChildItem -LiteralPath $Bindings -Recurse -File -Filter '*WorldPlotGateBlock*.cs' |
        Select-Object -First 1

    if ($null -eq $occupantBinding -or $null -eq $blockBinding) {
        throw 'Generated bindings do not contain both WorldPlotGateOccupant and WorldPlotGateBlock. The previous binding folder will be restored.'
    }

    Write-Host ''
    Write-Host 'WORLDSTREAM C# BINDINGS REFRESHED.' -ForegroundColor Green
    Write-Host "Occupant table: $($occupantBinding.FullName)"
    Write-Host "Block table:    $($blockBinding.FullName)"
    Write-Host "Backup kept at: $Backup"

    $presenceMatches = Get-ChildItem -LiteralPath $Bindings -Recurse -File -Filter '*.cs' |
        Select-String -Pattern 'Presence|Occupant' -List
    if ($presenceMatches) {
        Write-Host 'Presence/occupant API declarations found:'
        $presenceMatches | ForEach-Object { Write-Host "  $($_.Path)" }
    }
    else {
        Write-Warning 'No Presence/Occupant reducer declaration was found in generated source. The bot launcher will report this and will still test WorldStream movement and gate admission.'
    }
}
catch {
    Write-Warning $_.Exception.Message
    if (Test-Path -LiteralPath $Bindings) {
        Remove-Item -LiteralPath $Bindings -Recurse -Force
    }
    if (Test-Path -LiteralPath $Backup) {
        Move-Item -LiteralPath $Backup -Destination $Bindings
        Write-Host 'Previous WorldStreamCSharpBindings restored.' -ForegroundColor Yellow
    }
    throw
}
finally {
    if ($null -eq $originalBackendBuildFlag) {
        Remove-Item Env:RiftWorldBackendBuild -ErrorAction SilentlyContinue
    }
    else {
        $env:RiftWorldBackendBuild = $originalBackendBuildFlag
    }
}
