[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$RepoRoot
)

$ErrorActionPreference = 'Stop'
$Root = [IO.Path]::GetFullPath($RepoRoot)
$candidates = @(
    (Join-Path $Root 'Ny mappe (49)\samples\Game3D'),
    (Join-Path $Root 'samples\Game3D'),
    $Root
)
$Game3D = $null
foreach ($candidate in $candidates) {
    if ((Test-Path -LiteralPath (Join-Path $candidate 'Game3D.csproj') -PathType Leaf) -and
        (Test-Path -LiteralPath (Join-Path $candidate 'Program.cs') -PathType Leaf) -and
        (Test-Path -LiteralPath (Join-Path $candidate 'WorldPlotMultiplayerProbe.cs') -PathType Leaf)) {
        $Game3D = [IO.Path]::GetFullPath($candidate)
        break
    }
}
if ($null -eq $Game3D) {
    throw "Could not locate Game3D.csproj, Program.cs and WorldPlotMultiplayerProbe.cs under '$Root'."
}

$ProgramPath = Join-Path $Game3D 'Program.cs'
$ProbePath = Join-Path $Game3D 'WorldPlotMultiplayerProbe.cs'
$program = [IO.File]::ReadAllText($ProgramPath)
$probe = [IO.File]::ReadAllText($ProbePath)

# Keep the source's existing namespace intact; the user's evaluated Compile list
# already proves this file is included. Resolve its type directly from Program.cs.
if (-not $probe.Contains('namespace Game3D;') -or
    -not $probe.Contains('public static class WorldPlotMultiplayerProbe') -or
    -not $probe.Contains('public static void Draw(NetClient net)')) {
    throw "Probe source does not match the expected Game3D namespace/type. No files changed: $ProbePath"
}

$oldCall = 'WorldPlotMultiplayerProbe.Draw(net);'
$newCall = 'global::Game3D.WorldPlotMultiplayerProbe.Draw(net);'
$oldCount = ([regex]::Matches($program, [regex]::Escape($oldCall))).Count
$newCount = ([regex]::Matches($program, [regex]::Escape($newCall))).Count
if ($newCount -eq 1 -and $oldCount -eq 0) {
    Write-Host 'Program.cs already uses the fully-qualified Game3D probe type.' -ForegroundColor DarkYellow
    exit 0
}
if ($oldCount -ne 1 -or $newCount -ne 0) {
    throw "Expected exactly one unqualified probe call in Program.cs; found old=$oldCount new=$newCount. No files changed."
}

$backupRoot = Join-Path (Split-Path -Parent $Game3D) ('Backups\WorldPlotMultiplayerTest-Fix3-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
New-Item -ItemType Directory -Path $backupRoot -Force | Out-Null
Copy-Item -LiteralPath $ProgramPath -Destination (Join-Path $backupRoot 'Program.cs')

$updatedProgram = $program.Replace($oldCall, $newCall)
$bytes = [IO.File]::ReadAllBytes($ProgramPath)
$hasBom = $bytes.Length -ge 3 -and $bytes[0] -eq 0xEF -and $bytes[1] -eq 0xBB -and $bytes[2] -eq 0xBF
$encoding = New-Object System.Text.UTF8Encoding($hasBom)
[IO.File]::WriteAllText($ProgramPath, $updatedProgram, $encoding)

$verified = [IO.File]::ReadAllText($ProgramPath)
if (-not $verified.Contains($newCall)) {
    throw "Post-patch verification failed. Original Program.cs is backed up at $backupRoot"
}

Write-Host ''
Write-Host 'WORLD PLOT MULTIPLAYER PROBE REFERENCE REPAIR COMPLETE' -ForegroundColor Green
Write-Host "Project: $Game3D\Game3D.csproj"
Write-Host "Probe:   $ProbePath (namespace Game3D; source preserved)"
Write-Host "Call:    $newCall"
Write-Host "Backup:  $backupRoot"
Write-Host 'Only the probe call in Program.cs was changed. The probe source, project file, and all existing integrations remain intact.'
