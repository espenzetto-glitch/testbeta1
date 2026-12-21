$ErrorActionPreference = 'Stop'
$Root = Split-Path -Parent $MyInvocation.MyCommand.Path
$Config = Get-Content (Join-Path $Root 'config\settings.json') -Raw | ConvertFrom-Json
$Backend = $Config.backendRoot
$Project = Join-Path $Backend 'StdbModule.csproj'

Write-Host 'RiftWorld C# 15 Code Studio' -ForegroundColor Cyan
if (-not (Test-Path $Project)) {
    Write-Host "Backend project was not found: $Project" -ForegroundColor Red
    Write-Host 'Edit config\settings.json and set backendRoot to your actual spacetimedb folder.' -ForegroundColor Yellow
    exit 1
}
$Node = Get-Command node -ErrorAction SilentlyContinue
if (-not $Node) { throw 'Node.js is required. Install Node.js 18 or newer and retry.' }
$Version = (& node --version).Trim()
if ([version]($Version.TrimStart('v').Split('.')[0] + '.0') -lt [version]'18.0') { throw "Node.js 18+ is required. Found $Version" }
Write-Host "Backend: $Backend" -ForegroundColor Gray
Write-Host "Open: http://127.0.0.1:$($Config.port)" -ForegroundColor Green
Set-Location $Root
Write-Host 'When the server is ready, open the URL above in your browser. Press Ctrl+C to stop.' -ForegroundColor Gray
& node .\server.mjs
