[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$ProjectRoot = $PSScriptRoot
$Index = Join-Path $ProjectRoot 'dist\index.html'

if (!(Test-Path -LiteralPath $Index)) {
    throw "Built website not found. Run .\Build-WebAdminStudio.ps1 first."
}

$node = Get-Command node -ErrorAction SilentlyContinue
if (!$node) { throw 'Node.js was not found.' }

Write-Host 'Starting RiftWorld Web Admin Studio...' -ForegroundColor Cyan
Write-Host 'Local URL: http://127.0.0.1:4174'
Write-Host 'Database:  my-spacetime-app-xch90 (Maincloud)'
Write-Host 'Token:     existing local Game3D profile token; never printed'
Write-Host 'Local-only: server binds to 127.0.0.1, not your LAN or public internet.'
Write-Host 'Press Ctrl+C in this window to stop the local website server.'

$previousOpenBrowser = $env:RIFTWORLD_WEB_ADMIN_OPEN_BROWSER
$env:RIFTWORLD_WEB_ADMIN_OPEN_BROWSER = '1'
Push-Location $ProjectRoot
try {
    & node .\server.mjs
    if ($LASTEXITCODE -ne 0) { throw "Web server exited with code $LASTEXITCODE" }
}
finally {
    Pop-Location
    if ($null -eq $previousOpenBrowser) {
        Remove-Item Env:RIFTWORLD_WEB_ADMIN_OPEN_BROWSER -ErrorAction SilentlyContinue
    }
    else {
        $env:RIFTWORLD_WEB_ADMIN_OPEN_BROWSER = $previousOpenBrowser
    }
}
