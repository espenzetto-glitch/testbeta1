[CmdletBinding()]
param(
    [string]$RepoRoot = (Split-Path -Parent $PSScriptRoot),
    [string]$Game3DRoot = "",
    [string]$SpacetimeDbRoot = "",
    [string]$ServerProjectPath = "",
    [switch]$SkipServer,
    [switch]$DryRun
)

$installer = Join-Path $PSScriptRoot 'Install\Install-RiftWorldPlotGatePermissionEngine.ps1'
if (-not (Test-Path -LiteralPath $installer -PathType Leaf)) {
    throw "The package installer is missing: $installer"
}

$arguments = @{ RepoRoot = $RepoRoot }
if ($DryRun) { $arguments.DryRun = $true }
if (-not [string]::IsNullOrWhiteSpace($Game3DRoot)) { $arguments.Game3DRoot = $Game3DRoot }
if (-not [string]::IsNullOrWhiteSpace($SpacetimeDbRoot)) { $arguments.SpacetimeDbRoot = $SpacetimeDbRoot }
if (-not [string]::IsNullOrWhiteSpace($ServerProjectPath)) { $arguments.ServerProjectPath = $ServerProjectPath }
if ($SkipServer) { $arguments.SkipServer = $true }

& $installer @arguments
