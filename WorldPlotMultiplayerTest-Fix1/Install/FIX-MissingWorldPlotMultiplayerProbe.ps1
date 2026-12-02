[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$RepoRoot
)

$ErrorActionPreference = 'Stop'
$Root = [IO.Path]::GetFullPath($RepoRoot)

# Accept either the repository root (testbeta1) or the nested game root (Ny mappe (49)).
$candidates = @(
    (Join-Path $Root 'Ny mappe (49)\samples\Game3D'),
    (Join-Path $Root 'samples\Game3D'),
    $Root
)
$Game3D = $null
foreach ($candidate in $candidates) {
    if ((Test-Path -LiteralPath (Join-Path $candidate 'Game3D.csproj') -PathType Leaf) -and
        (Test-Path -LiteralPath (Join-Path $candidate 'Program.cs') -PathType Leaf)) {
        $Game3D = [IO.Path]::GetFullPath($candidate)
        break
    }
}
if ($null -eq $Game3D) {
    throw "Could not locate Game3D.csproj and Program.cs under '$Root'. Pass E:\mmorpggo\testbeta1 or E:\mmorpggo\testbeta1\Ny mappe (49)."
}

$ProgramPath = Join-Path $Game3D 'Program.cs'
$ProjectPath = Join-Path $Game3D 'Game3D.csproj'
$Destination = Join-Path $Game3D 'WorldPlotMultiplayerProbe.cs'
$Source = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\Source\WorldPlotMultiplayerProbe.cs'))

foreach ($required in @($ProgramPath, $ProjectPath, $Source)) {
    if (-not (Test-Path -LiteralPath $required -PathType Leaf)) {
        throw "Required file not found: $required"
    }
}

$programText = [IO.File]::ReadAllText($ProgramPath)
if (-not $programText.Contains('WorldPlotMultiplayerProbe.Draw(net);')) {
    throw "Program.cs does not contain the expected probe call. No files were changed. The call may not have been installed, or the project path is not the intended one: $ProgramPath"
}

$probeText = [IO.File]::ReadAllText($Source)
if (-not $probeText.Contains('namespace Game3D;') -or
    -not $probeText.Contains('public static class WorldPlotMultiplayerProbe')) {
    throw 'The packaged probe source failed its namespace/type check. No files were changed.'
}

if (Test-Path -LiteralPath $Destination -PathType Leaf) {
    $existing = [IO.File]::ReadAllText($Destination)
    if ($existing.Contains('namespace Game3D;') -and $existing.Contains('public static class WorldPlotMultiplayerProbe')) {
        Write-Host "The probe source already exists at: $Destination" -ForegroundColor DarkYellow
    }
    else {
        throw "A different file already exists at '$Destination'. It was not overwritten. No files were changed. Inspect it before choosing a safe additive filename."
    }
}
else {
    $backupRoot = Join-Path (Split-Path -Parent $Game3D) ('Backups\WorldPlotMultiplayerTest-Fix1-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
    New-Item -ItemType Directory -Path $backupRoot -Force | Out-Null
    Copy-Item -LiteralPath $ProgramPath -Destination (Join-Path $backupRoot 'Program.cs')
    Copy-Item -LiteralPath $ProjectPath -Destination (Join-Path $backupRoot 'Game3D.csproj')
    Copy-Item -LiteralPath $Source -Destination $Destination
    Write-Host "Added the missing probe source: $Destination" -ForegroundColor Green
    Write-Host "Backup of Program.cs and Game3D.csproj: $backupRoot" -ForegroundColor DarkGray
}

$check = [IO.File]::ReadAllText($Destination)
if (-not $check.Contains('public static class WorldPlotMultiplayerProbe')) {
    throw "Probe class declaration not found in installed source: $Destination"
}
Write-Host ''
Write-Host 'WORLD PLOT MULTIPLAYER PROBE SOURCE REPAIR COMPLETE' -ForegroundColor Green
Write-Host "Game3D project: $ProjectPath"
Write-Host "Probe source:  $Destination"
Write-Host 'No existing source files, integrations, database tables, reducers, or connections were removed.'
