[CmdletBinding()]
param(
    [string]$BackendRoot = 'E:\Ny mappe (65)\my-spacetime-app\spacetimedb',
    [string]$Game3DRoot = 'E:\mmorpggo\testbeta1\Ny mappe (49)\samples\Game3D'
)

$ErrorActionPreference = 'Stop'

function Read-TextFile([string]$Path) {
    if (-not (Test-Path -LiteralPath $Path -PathType Leaf)) {
        throw "Required file not found: $Path"
    }
    return [System.IO.File]::ReadAllText($Path)
}

function Require-Pattern([string]$Text, [string]$Pattern, [string]$Description) {
    if (-not [regex]::IsMatch($Text, $Pattern, [System.Text.RegularExpressions.RegexOptions]::Singleline)) {
        throw "Preflight failed: expected $Description. No source files were changed."
    }
}

$entryFile = Join-Path $BackendRoot 'MmoWorldEntry.cs'
$netFile = Join-Path $Game3DRoot 'NetClient.cs'
$uiFile = Join-Path $Game3DRoot 'GameUi.cs'
$programFile = Join-Path $Game3DRoot 'Program.cs'
$auctionFile = Join-Path $Game3DRoot 'RiftWorldTownAuctionClient.cs'

Write-Host "`nRIFTWORLD SERVER GOLD / HUD FIX - PREFLIGHT" -ForegroundColor Cyan

# Read and validate all client files before changing anything.
$entry = Read-TextFile $entryFile
$net = Read-TextFile $netFile
$ui = Read-TextFile $uiFile
$program = Read-TextFile $programFile
$auction = Read-TextFile $auctionFile

Require-Pattern $net '\.SubscribeToAllTables\s*\(' 'NetClient subscription to all database tables'
Require-Pattern $net 'public\s+PlayerCharacter\?\s+Me\s*\(' 'NetClient.Me() accessor'
Require-Pattern $net 'Conn\.Db\.PlayerCharacter\.Iter\s*\(' 'Me() reading PlayerCharacter from the database cache'
Require-Pattern $net 'p\.Identity\.ToString\(\)\s*==\s*Identity' 'Me() matching the authenticated identity'
Require-Pattern $ui 'DrawPlayerFrame\s*\(\s*PlayerCharacter\s+me\s*\)' 'player HUD drawing from PlayerCharacter'
Require-Pattern $ui 'me\.Gold' 'player HUD displaying the PlayerCharacter.Gold field'
Require-Pattern $program 'RiftWorldTownAuctionClient\.DrawPlayerHud\s*\(\s*net\s*\)' 'existing player gold HUD call'
Require-Pattern $auction 'player\.Me\(\)\?\.Gold' 'town HUD reading gold from the server-backed player row'

Write-Host '[OK] Game3D subscription is database-backed.' -ForegroundColor Green
Write-Host '[OK] NetClient.Me() reads the PlayerCharacter row for the authenticated identity.' -ForegroundColor Green
Write-Host '[OK] Existing player HUD displays me.Gold.' -ForegroundColor Green
Write-Host '[OK] Town HUD displays player.Me()?.Gold.' -ForegroundColor Green
Write-Host '[INFO] No Game3D source or generated bindings need to be replaced.' -ForegroundColor Yellow

# Patch only the initial Gold field in MmoWorldEntry.cs.
$already1000 = [regex]::Matches($entry, '(?m)^\s*Gold\s*=\s*1000(?:UL)?\s*,\s*$')
$zeroGold = [regex]::Matches($entry, '(?m)^\s*Gold\s*=\s*0(?:UL)?\s*,\s*$')

if ($already1000.Count -eq 1 -and $zeroGold.Count -eq 0) {
    Write-Host '[OK] New-character initializer is already Gold = 1000. No backend edit needed.' -ForegroundColor Green
}
elseif ($already1000.Count -eq 0 -and $zeroGold.Count -eq 1) {
    $backupRoot = Join-Path $BackendRoot ('Backups\RiftWorld-GoldServerHudFix-' + (Get-Date -Format 'yyyyMMdd-HHmmss'))
    New-Item -ItemType Directory -Path $backupRoot -Force | Out-Null
    Copy-Item -LiteralPath $entryFile -Destination (Join-Path $backupRoot 'MmoWorldEntry.cs')

    $updated = [regex]::Replace(
        $entry,
        '(?m)^(\s*)Gold\s*=\s*0(?:UL)?\s*,\s*$',
        '${1}Gold = 1000,',
        [System.Text.RegularExpressions.RegexOptions]::None
    )
    [System.IO.File]::WriteAllText($entryFile, $updated, [System.Text.UTF8Encoding]::new($false))
    Write-Host '[SUCCESS] Changed the new-character initializer to Gold = 1000.' -ForegroundColor Green
    Write-Host "Backup: $backupRoot" -ForegroundColor Yellow
}
else {
    throw "Safe patch stopped. Found Gold=1000: $($already1000.Count); Gold=0: $($zeroGold.Count). Inspect MmoWorldEntry.cs manually; no automatic edit was made."
}

Write-Host "`nINSTALL CHECK COMPLETE" -ForegroundColor Green
Write-Host 'The HUD remains connected to the subscribed PlayerCharacter.Gold field.'
Write-Host 'Next: run .\Publish-RiftWorld-GoldServerHudFix.ps1'
