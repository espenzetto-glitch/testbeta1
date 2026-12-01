[CmdletBinding()]
param(
    [string]$GameRoot = "E:\mmorpggo\testbeta1\Ny mappe (49)",
    [switch]$CopyCoreProjectReference
)
$ErrorActionPreference = 'Stop'
$source = Join-Path $PSScriptRoot 'Core'
$target = Join-Path $GameRoot 'WorldPlotSystem\Core'
if (-not (Test-Path -LiteralPath $GameRoot)) { throw "Game root not found: $GameRoot" }
if (Test-Path -LiteralPath $target) { throw "Target already exists; refusing to overwrite: $target" }
New-Item -ItemType Directory -Path (Split-Path $target -Parent) -Force | Out-Null
Copy-Item -LiteralPath $source -Destination $target -Recurse
Write-Host "Copied additive WorldPlotSystem core to $target" -ForegroundColor Green
Write-Host "No existing source, project file, generated binding, or database was modified."
if ($CopyCoreProjectReference) {
    $gameProject = Join-Path $GameRoot 'samples\Game3D\Game3D.csproj'
    if (-not (Test-Path -LiteralPath $gameProject)) { throw "Game3D project not found: $gameProject" }
    [xml]$xml = Get-Content -LiteralPath $gameProject -Raw
    $existing = $xml.Project.ItemGroup.ProjectReference | Where-Object { $_.Include -match 'WorldPlotSystem' }
    if ($existing) { Write-Host 'WorldPlotSystem project reference already exists; left unchanged.' }
    else {
        $group = $xml.CreateElement('ItemGroup')
        $reference = $xml.CreateElement('ProjectReference')
        $reference.SetAttribute('Include', '..\..\WorldPlotSystem\Core\WorldPlotSystem.csproj')
        [void]$group.AppendChild($reference)
        [void]$xml.Project.AppendChild($group)
        $backup = "$gameProject.worldplots.bak.$(Get-Date -Format yyyyMMddHHmmss)"
        Copy-Item -LiteralPath $gameProject -Destination $backup
        $xml.Save($gameProject)
        Write-Host "Added project reference. Backup: $backup" -ForegroundColor Green
    }
}
