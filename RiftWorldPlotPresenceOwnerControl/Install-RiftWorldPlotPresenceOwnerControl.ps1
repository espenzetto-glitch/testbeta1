[CmdletBinding()]
param(
    [string]$RepoRoot = (Split-Path -Parent $PSScriptRoot),
    [string]$Game3DRoot = "",
    [string]$SpacetimeDbRoot = "",
    [string]$ServerProjectPath = "",
    [switch]$DryRun
)

$installer = Join-Path $PSScriptRoot 'Install\Install-RiftWorldPlotPresenceOwnerControl.ps1'
if (-not (Test-Path -LiteralPath $installer -PathType Leaf)) {
    throw "The package installer is missing: $installer"
}

$invokeArgs = @{ RepoRoot = $RepoRoot }
if (-not [string]::IsNullOrWhiteSpace($Game3DRoot)) { $invokeArgs.Game3DRoot = $Game3DRoot }
if (-not [string]::IsNullOrWhiteSpace($SpacetimeDbRoot)) { $invokeArgs.SpacetimeDbRoot = $SpacetimeDbRoot }
if (-not [string]::IsNullOrWhiteSpace($ServerProjectPath)) { $invokeArgs.ServerProjectPath = $ServerProjectPath }
if ($DryRun) { $invokeArgs.DryRun = $true }

& $installer @invokeArgs
