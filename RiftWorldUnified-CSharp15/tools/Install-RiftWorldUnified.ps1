[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$RepoRoot,

    [Parameter(Mandatory = $true)]
    [string]$BackendRoot
)

$ErrorActionPreference = 'Stop'
$RepoRoot = [IO.Path]::GetFullPath($RepoRoot)
$BackendRoot = [IO.Path]::GetFullPath($BackendRoot)
$PackageRoot = Split-Path -Parent $PSScriptRoot
$SourceProject = Join-Path $PackageRoot 'src\RiftWorld.Unified\RiftWorld.Unified.csproj'
$GameProject = Join-Path $RepoRoot 'Ny mappe (49)\samples\Game3D\Game3D.csproj'
$BackendProject = Join-Path $BackendRoot 'StdbModule.csproj'
$InstallRoot = Join-Path $RepoRoot 'RiftWorldUnified-CSharp15'

foreach ($Required in @($RepoRoot, $BackendRoot, $SourceProject, $GameProject, $BackendProject)) {
    if (-not (Test-Path -LiteralPath $Required)) {
        throw "Required path not found: $Required"
    }
}

if (Test-Path -LiteralPath $InstallRoot) {
    throw "Destination already exists: $InstallRoot. Move it aside or choose a clean destination; existing code will not be overwritten."
}

$Stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$BackupRoot = Join-Path $RepoRoot "_RiftWorldUnifiedInstallBackups\$Stamp"
New-Item -ItemType Directory -Path $BackupRoot -Force | Out-Null

New-Item -ItemType Directory -Path $InstallRoot -Force | Out-Null
Get-ChildItem -LiteralPath $PackageRoot -Force | Copy-Item -Destination $InstallRoot -Recurse -Force

function Add-ProjectReferenceSafely {
    param(
        [Parameter(Mandatory = $true)][string]$ProjectFile,
        [Parameter(Mandatory = $true)][string]$ReferencedProject
    )

    $Text = Get-Content -LiteralPath $ProjectFile -Raw
    $ProjectUri = [Uri]((Split-Path -Parent $ProjectFile).TrimEnd('\') + '\')
    $TargetUri = [Uri]$ReferencedProject
    $Relative = [Uri]::UnescapeDataString($ProjectUri.MakeRelativeUri($TargetUri).ToString()).Replace('/', '\')
    $Escaped = [System.Security.SecurityElement]::Escape($Relative)
    $Needle = [regex]::Escape($Escaped)

    $ReferencePattern = '<ProjectReference\s+Include="{0}"' -f $Needle
    if ($Text -match $ReferencePattern) {
        Write-Host "Reference already present: $ProjectFile" -ForegroundColor DarkYellow
        return
    }

    Copy-Item -LiteralPath $ProjectFile -Destination (Join-Path $BackupRoot ((Split-Path $ProjectFile -Leaf) + '.before'))
    $Reference = "  <ItemGroup>`r`n    <ProjectReference Include=`"$Escaped`" />`r`n  </ItemGroup>`r`n"
    $Updated = [regex]::Replace($Text, '</Project>\s*$', ($Reference + '</Project>'))
    if ($Updated -eq $Text) { throw "Could not find closing </Project> in $ProjectFile" }
    Set-Content -LiteralPath $ProjectFile -Value $Updated -Encoding UTF8
    Write-Host "Added reference: $ProjectFile -> $Relative" -ForegroundColor Green
}

Add-ProjectReferenceSafely -ProjectFile $GameProject -ReferencedProject (Join-Path $InstallRoot 'src\RiftWorld.Unified\RiftWorld.Unified.csproj')
Add-ProjectReferenceSafely -ProjectFile $BackendProject -ReferencedProject (Join-Path $InstallRoot 'src\RiftWorld.Unified\RiftWorld.Unified.csproj')

Write-Host "`nRiftWorld C# 15 unified core installed additively." -ForegroundColor Green
Write-Host "Installed source: $InstallRoot"
Write-Host "Project-file backups: $BackupRoot"
Write-Host 'No existing C# source files were replaced.'
Write-Host 'No database was published.'
