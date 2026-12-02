[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$RepoRoot
)

$ErrorActionPreference = 'Stop'
$Root = [IO.Path]::GetFullPath($RepoRoot)

# Accept repository root, Ny mappe (49), or the Game3D project folder.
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
    throw "Could not locate Game3D.csproj and Program.cs under '$Root'."
}

$ProjectPath = Join-Path $Game3D 'Game3D.csproj'
$ProgramPath = Join-Path $Game3D 'Program.cs'
$ProbePath = Join-Path $Game3D 'WorldPlotMultiplayerProbe.cs'
$PackagedProbe = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\Source\WorldPlotMultiplayerProbe.cs'))

foreach ($required in @($ProjectPath, $ProgramPath, $PackagedProbe)) {
    if (-not (Test-Path -LiteralPath $required -PathType Leaf)) {
        throw "Required file not found: $required"
    }
}

$program = [IO.File]::ReadAllText($ProgramPath)
if (-not $program.Contains('WorldPlotMultiplayerProbe.Draw(net);')) {
    throw "Program.cs does not contain the expected probe call. No files were changed: $ProgramPath"
}

if (Test-Path -LiteralPath $ProbePath -PathType Leaf) {
    $probe = [IO.File]::ReadAllText($ProbePath)
    if (-not $probe.Contains('namespace Game3D;') -or
        -not $probe.Contains('public static class WorldPlotMultiplayerProbe') -or
        -not $probe.Contains('public static void Draw(NetClient net)')) {
        throw "The existing probe file is not the expected compilable source. It was not overwritten: $ProbePath"
    }
    Write-Host "Probe source already exists: $ProbePath" -ForegroundColor DarkYellow
}
else {
    Copy-Item -LiteralPath $PackagedProbe -Destination $ProbePath
    Write-Host "Added missing probe source: $ProbePath" -ForegroundColor Green
}

$projectText = [IO.File]::ReadAllText($ProjectPath)
$marker = 'WorldPlotMultiplayerProbe explicit Compile inclusion'
if ($projectText.Contains($marker)) {
    if (-not $projectText.Contains('<Compile Remove="WorldPlotMultiplayerProbe.cs" />') -or
        -not $projectText.Contains('<Compile Include="WorldPlotMultiplayerProbe.cs" />')) {
        throw "The existing explicit-compile marker is incomplete. Inspect $ProjectPath; no project changes were made."
    }
    Write-Host 'Explicit probe Compile inclusion already exists.' -ForegroundColor DarkYellow
}
else {
    $closingTag = '</Project>'
    $closingCount = ([regex]::Matches($projectText, [regex]::Escape($closingTag))).Count
    if ($closingCount -ne 1) {
        throw "Expected one </Project> element in Game3D.csproj; found $closingCount. No project changes were made."
    }

    $itemGroup = @'
  <ItemGroup Label="WorldPlotMultiplayerProbe explicit Compile inclusion">
    <!-- Remove the implicit glob item first, then include this source exactly once. -->
    <Compile Remove="WorldPlotMultiplayerProbe.cs" />
    <Compile Include="WorldPlotMultiplayerProbe.cs" />
  </ItemGroup>
'@
    $updatedProject = $projectText.Replace($closingTag, $itemGroup + $closingTag)

    $backupRoot = Join-Path (Split-Path -Parent $Game3D) ('Backups\WorldPlotMultiplayerTest-Fix2-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
    New-Item -ItemType Directory -Path $backupRoot -Force | Out-Null
    Copy-Item -LiteralPath $ProjectPath -Destination (Join-Path $backupRoot 'Game3D.csproj')

    # Preserve an existing UTF-8 BOM if the project file uses one.
    $bytes = [IO.File]::ReadAllBytes($ProjectPath)
    $hasUtf8Bom = $bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF
    $encoding = New-Object System.Text.UTF8Encoding($hasUtf8Bom)
    [IO.File]::WriteAllText($ProjectPath, $updatedProject, $encoding)

    Write-Host 'Added explicit Compile inclusion for WorldPlotMultiplayerProbe.cs.' -ForegroundColor Green
    Write-Host "Game3D.csproj backup: $backupRoot" -ForegroundColor DarkGray
}

# Validate the final project XML and both Compile item declarations.
[xml]$validatedProject = Get-Content -LiteralPath $ProjectPath -Raw
$projectTextAfter = [IO.File]::ReadAllText($ProjectPath)
if (-not $projectTextAfter.Contains('<Compile Remove="WorldPlotMultiplayerProbe.cs" />') -or
    -not $projectTextAfter.Contains('<Compile Include="WorldPlotMultiplayerProbe.cs" />')) {
    throw 'The project file did not retain both required Compile declarations.'
}

Write-Host ''
Write-Host 'WORLD PLOT MULTIPLAYER PROBE PROJECT-INCLUSION FIX COMPLETE' -ForegroundColor Green
Write-Host "Project: $ProjectPath"
Write-Host "Probe:   $ProbePath"
Write-Host 'No existing source files, integrations, database tables, reducers, connections, or subscriptions were removed.'
