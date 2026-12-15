[CmdletBinding()]
param(
    [string]$BackendRoot = 'E:\Ny mappe (65)\my-spacetime-app\spacetimedb',
    [string]$Database = 'my-spacetime-app-xch90',
    [string]$Server = 'maincloud'
)

$ErrorActionPreference = 'Stop'
$entryFile = Join-Path $BackendRoot 'MmoWorldEntry.cs'
$projectFile = Join-Path $BackendRoot 'StdbModule.csproj'
$wasmFile = Join-Path $BackendRoot 'bin\Release\net10.0\wasi-wasm\publish\StdbModule.wasm'

if (-not (Test-Path -LiteralPath $entryFile)) { throw "Missing backend source: $entryFile" }
if (-not (Test-Path -LiteralPath $projectFile)) { throw "Missing project: $projectFile" }
$entry = [System.IO.File]::ReadAllText($entryFile)
if (-not [regex]::IsMatch($entry, '(?m)^\s*Gold\s*=\s*1000(?:UL)?\s*,\s*$')) {
    throw 'MmoWorldEntry.cs does not contain the expected Gold = 1000 initializer. Run the installer first.'
}

Push-Location $BackendRoot
try {
    Write-Host "`nBuilding the .NET 10 WASI/WASM backend..." -ForegroundColor Cyan
    # The backend csproj does not default net10.0 to wasi-wasm. Pass the RID
    # explicitly so publish regenerates StdbModule.wasm instead of only managed DLLs.
    & dotnet publish .\StdbModule.csproj -c Release -f net10.0 -r wasi-wasm -p:RiftWorldBackendBuild=true
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }

    if (-not (Test-Path -LiteralPath $wasmFile)) {
        throw "Expected WASM artifact was not created: $wasmFile"
    }

    $wasm = Get-Item -LiteralPath $wasmFile
    $source = Get-Item -LiteralPath $entryFile
    if ($wasm.LastWriteTimeUtc -lt $source.LastWriteTimeUtc) {
        throw ('WASM is older than MmoWorldEntry.cs even after a wasi-wasm publish. Refusing to publish. ' +
            'Check the publish output above and confirm the active project/source paths.')
    }

    if ($wasm.Length -lt 1048576) { throw "WASM artifact is unexpectedly small ($($wasm.Length) bytes). Refusing to publish." }

    Write-Host "`nArtifact: $($wasm.FullName)" -ForegroundColor Green
    Write-Host "Artifact size: $($wasm.Length) bytes"
    Write-Host "Artifact UTC: $($wasm.LastWriteTimeUtc.ToString('u'))"
    Write-Host "Source UTC:   $($source.LastWriteTimeUtc.ToString('u'))"

    $confirm = Read-Host "Type MAIN to publish to $Server / $Database"
    if ($confirm -cne 'MAIN') {
        Write-Host 'Publish cancelled. No server changes were made.' -ForegroundColor Yellow
        return
    }

    & spacetime publish $Database --server $Server --bin-path $wasm.FullName
    if ($LASTEXITCODE -ne 0) { throw "spacetime publish failed with exit code $LASTEXITCODE" }
    Write-Host "`nPUBLISH COMMAND COMPLETED. Confirm the CLI printed 'Updated database with name: $Database'." -ForegroundColor Green
}
finally {
    Pop-Location
}
