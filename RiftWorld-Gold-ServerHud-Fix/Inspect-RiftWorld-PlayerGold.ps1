[CmdletBinding()]
param(
    [string]$Database = 'my-spacetime-app-xch90',
    [string]$Server = 'maincloud',
    [string]$TableName = 'player_character'
)

$ErrorActionPreference = 'Stop'

Write-Host "`n--- LIVE DATABASE TABLE SCHEMA ---" -ForegroundColor Cyan
& spacetime describe $Database tables --server $Server
if ($LASTEXITCODE -ne 0) { throw 'Could not read database table schema.' }

Write-Host "`n--- PLAYER GOLD ROWS (READ ONLY) ---" -ForegroundColor Cyan
$query = "SELECT * FROM $TableName"
& spacetime sql $Database $query --server $Server --format json
if ($LASTEXITCODE -ne 0) {
    Write-Host "The read-only query did not succeed with table '$TableName'." -ForegroundColor Yellow
    Write-Host 'Check the exact SQL table name in the schema above, then retry:'
    Write-Host '  .\Inspect-RiftWorld-PlayerGold.ps1 -TableName <exact_sql_table_name>'
    exit $LASTEXITCODE
}
