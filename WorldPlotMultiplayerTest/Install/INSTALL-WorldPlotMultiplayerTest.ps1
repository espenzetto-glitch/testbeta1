[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$RepoRoot
)

$ErrorActionPreference = 'Stop'
$RepoRoot = [IO.Path]::GetFullPath($RepoRoot)
$GameRoot = Join-Path $RepoRoot 'Ny mappe (49)'
$Game3D = Join-Path $GameRoot 'samples\Game3D'
$ProgramPath = Join-Path $Game3D 'Program.cs'
$ProbePath = Join-Path $Game3D 'WorldPlotMultiplayerProbe.cs'
$SourcePath = Join-Path $PSScriptRoot '..\Source\WorldPlotMultiplayerProbe.cs'

foreach ($required in @($ProgramPath, $SourcePath, (Join-Path $Game3D 'Game3D.csproj'))) {
    if (-not (Test-Path -LiteralPath $required -PathType Leaf)) {
        throw "Required file not found: $required"
    }
}

$program = [IO.File]::ReadAllText($ProgramPath)
$marker = 'WorldPlotMultiplayerProbe.Draw(net);'
$anchor = '    ui.Frame(net);'
$programChanged = $false

if ($program.Contains($marker)) {
    Write-Host 'Program.cs already calls the multiplayer probe.' -ForegroundColor DarkYellow
}
else {
    $count = ([regex]::Matches($program, [regex]::Escape($anchor))).Count
    if ($count -ne 1) {
        throw "Safe patch stopped: expected exactly one '$anchor' anchor in Program.cs; found $count. No source files were changed."
    }
    $program = $program.Replace($anchor, $anchor + "`r`n    " + $marker)
    $programChanged = $true
}

$probeSource = [IO.File]::ReadAllText([IO.Path]::GetFullPath($SourcePath))
if (Test-Path -LiteralPath $ProbePath -PathType Leaf) {
    $existingProbe = [IO.File]::ReadAllText($ProbePath)
    if ($existingProbe -ne $probeSource) {
        throw "Safe patch stopped: $ProbePath already exists with different content. It was not overwritten. No source files were changed."
    }
    Write-Host 'WorldPlotMultiplayerProbe.cs already installed.' -ForegroundColor DarkYellow
}

$timestamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$Backup = Join-Path $GameRoot "Backups\WorldPlotMultiplayerTest-$timestamp"
if ($programChanged) {
    New-Item -ItemType Directory -Path $Backup -Force | Out-Null
    Copy-Item -LiteralPath $ProgramPath -Destination (Join-Path $Backup 'Program.cs')
    $utf8 = New-Object System.Text.UTF8Encoding($false)
    [IO.File]::WriteAllText($ProgramPath, $program, $utf8)
    Write-Host "Patched Program.cs. Backup: $Backup" -ForegroundColor Green
}

if (-not (Test-Path -LiteralPath $ProbePath -PathType Leaf)) {
    Copy-Item -LiteralPath ([IO.Path]::GetFullPath($SourcePath)) -Destination $ProbePath
    Write-Host 'Added WorldPlotMultiplayerProbe.cs.' -ForegroundColor Green
}

Write-Host ''
Write-Host 'WORLD PLOTS MULTIPLAYER TEST INSTALLED' -ForegroundColor Green
Write-Host 'F8 toggles the in-game Multiplayer Sync Test panel.'
Write-Host 'The probe reads the existing player connection and writes local per-profile snapshots only.'
Write-Host 'No tables, reducers, subscriptions, database connections, or existing integration code were removed or added.'
