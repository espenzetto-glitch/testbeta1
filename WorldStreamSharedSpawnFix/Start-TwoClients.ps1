$ErrorActionPreference = 'Stop'
$runScript = Join-Path $PSScriptRoot 'Run-SharedClient.ps1'
if (-not (Test-Path -LiteralPath $runScript -PathType Leaf)) { throw "Missing launcher: $runScript" }

# Open two independent PowerShell windows. Each gets its own client profile/token.
$windowsPowerShell = Join-Path $PSHOME 'powershell.exe'
if (-not (Test-Path -LiteralPath $windowsPowerShell)) { $windowsPowerShell = 'powershell.exe' }
$quotedScript = '"' + $runScript + '"'
Start-Process -FilePath $windowsPowerShell -ArgumentList "-NoExit -ExecutionPolicy Bypass -File $quotedScript -Profile A"
Start-Sleep -Milliseconds 700
Start-Process -FilePath $windowsPowerShell -ArgumentList "-NoExit -ExecutionPolicy Bypass -File $quotedScript -Profile B"
Write-Host 'Started two client windows: A and B.' -ForegroundColor Green
