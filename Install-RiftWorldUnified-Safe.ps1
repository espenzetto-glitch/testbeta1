[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$PackageRoot,

    [Parameter(Mandatory = $true)]
    [string]$RepoRoot,

    [Parameter(Mandatory = $true)]
    [string]$BackendRoot
)

$ErrorActionPreference = 'Stop'

function Get-RelativePathCompat {
    param([string]$FromDirectory, [string]$ToPath)
    $from = [IO.Path]::GetFullPath($FromDirectory).TrimEnd('\') + '\'
    $to = [IO.Path]::GetFullPath($ToPath)
    $fromUri = [Uri]$from
    $toUri = [Uri]$to
    return [Uri]::UnescapeDataString($fromUri.MakeRelativeUri($toUri).ToString()).Replace('/', '\')
}

function Test-ProjectReferenceExists {
    param([string]$ProjectFile, [string]$ReferencedProject)
    [xml]$xml = Get-Content -LiteralPath $ProjectFile -Raw
    $projectDirectory = Split-Path -Parent $ProjectFile
    $target = [IO.Path]::GetFullPath($ReferencedProject)
    foreach ($node in $xml.SelectNodes("//*[local-name()='ProjectReference']")) {
        $include = $node.GetAttribute('Include')
        if ([string]::IsNullOrWhiteSpace($include)) { continue }
        $candidate = [IO.Path]::GetFullPath((Join-Path $projectDirectory $include))
        if ([string]::Equals($candidate, $target, [StringComparison]::OrdinalIgnoreCase)) {
            return $true
        }
    }
    return $false
}

function Add-ProjectReferenceSafely {
    param(
        [string]$ProjectFile,
        [string]$ReferencedProject,
        [string]$BackupRoot
    )

    if (Test-ProjectReferenceExists -ProjectFile $ProjectFile -ReferencedProject $ReferencedProject) {
        Write-Host "Reference already present: $ProjectFile" -ForegroundColor DarkYellow
        return
    }

    $relative = Get-RelativePathCompat -FromDirectory (Split-Path -Parent $ProjectFile) -ToPath $ReferencedProject
    $escaped = [System.Security.SecurityElement]::Escape($relative)
    $text = Get-Content -LiteralPath $ProjectFile -Raw
    if ($text -notmatch '</Project>\s*$') {
        throw "Could not find closing </Project> in $ProjectFile"
    }

    $backupFile = Join-Path $BackupRoot (([IO.Path]::GetFileName($ProjectFile)) + '.before')
    Copy-Item -LiteralPath $ProjectFile -Destination $backupFile -Force

    $referenceXml = "  <ItemGroup>`r`n    <ProjectReference Include=`"$escaped`" />`r`n  </ItemGroup>`r`n"
    $updated = [regex]::Replace($text, '</Project>\s*$', ($referenceXml + '</Project>'))
    Set-Content -LiteralPath $ProjectFile -Value $updated -Encoding UTF8
    Write-Host "Added reference: $ProjectFile -> $relative" -ForegroundColor Green
}

$PackageRoot = [IO.Path]::GetFullPath($PackageRoot)
$RepoRoot = [IO.Path]::GetFullPath($RepoRoot)
$BackendRoot = [IO.Path]::GetFullPath($BackendRoot)

$SourceProject = Join-Path $PackageRoot 'src\RiftWorld.Unified\RiftWorld.Unified.csproj'
$GameProject = Join-Path $RepoRoot 'Ny mappe (49)\samples\Game3D\Game3D.csproj'
$BackendProject = Join-Path $BackendRoot 'StdbModule.csproj'
$InstallRoot = Join-Path $RepoRoot 'RiftWorldUnified-CSharp15'

foreach ($required in @($PackageRoot, $SourceProject, $GameProject, $BackendProject)) {
    if (-not (Test-Path -LiteralPath $required)) {
        throw "Required path not found: $required"
    }
}

# Preflight every packaged file before changing anything. Existing files are
# accepted only when byte-identical. Different files are reported and left alone.
$packageFiles = @(Get-ChildItem -LiteralPath $PackageRoot -Recurse -File)
$conflicts = New-Object System.Collections.Generic.List[string]
$missing = New-Object System.Collections.Generic.List[object]
$same = 0

if (Test-Path -LiteralPath $InstallRoot) {
    foreach ($sourceFile in $packageFiles) {
        $relativePath = $sourceFile.FullName.Substring($PackageRoot.TrimEnd('\').Length).TrimStart('\')
        $destinationFile = Join-Path $InstallRoot $relativePath
        if (Test-Path -LiteralPath $destinationFile -PathType Leaf) {
            $sourceHash = (Get-FileHash -LiteralPath $sourceFile.FullName -Algorithm SHA256).Hash
            $destinationHash = (Get-FileHash -LiteralPath $destinationFile -Algorithm SHA256).Hash
            if ($sourceHash -eq $destinationHash) {
                $same++
            }
            else {
                $conflicts.Add($destinationFile)
            }
        }
        elseif (Test-Path -LiteralPath $destinationFile) {
            $conflicts.Add("Destination path exists but is not a file: $destinationFile")
        }
        else {
            $missing.Add([PSCustomObject]@{ Source = $sourceFile.FullName; Destination = $destinationFile })
        }
    }

    if ($conflicts.Count -gt 0) {
        Write-Host "Existing installation has conflicting files. No files or project files were changed." -ForegroundColor Red
        $conflicts | ForEach-Object { Write-Host "CONFLICT: $_" -ForegroundColor Red }
        throw 'Resolve the listed conflicts or provide a fresh package destination before installing.'
    }
}
else {
    foreach ($sourceFile in $packageFiles) {
        $relativePath = $sourceFile.FullName.Substring($PackageRoot.TrimEnd('\').Length).TrimStart('\')
        $missing.Add([PSCustomObject]@{ Source = $sourceFile.FullName; Destination = (Join-Path $InstallRoot $relativePath) })
    }
}

$stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$backupRoot = Join-Path $RepoRoot "_RiftWorldUnifiedInstallBackups\$stamp"
New-Item -ItemType Directory -Path $backupRoot -Force | Out-Null

# Copy only missing files. Never overwrite a file already in the destination.
foreach ($entry in $missing) {
    $destinationDirectory = Split-Path -Parent $entry.Destination
    New-Item -ItemType Directory -Path $destinationDirectory -Force | Out-Null
    Copy-Item -LiteralPath $entry.Source -Destination $entry.Destination
}

$UnifiedProject = Join-Path $InstallRoot 'src\RiftWorld.Unified\RiftWorld.Unified.csproj'
if (-not (Test-Path -LiteralPath $UnifiedProject)) {
    throw "Unified project not found after safe copy: $UnifiedProject"
}

Add-ProjectReferenceSafely -ProjectFile $GameProject -ReferencedProject $UnifiedProject -BackupRoot $backupRoot
Add-ProjectReferenceSafely -ProjectFile $BackendProject -ReferencedProject $UnifiedProject -BackupRoot $backupRoot

Write-Host "`nRiftWorld unified core safe-install completed." -ForegroundColor Green
Write-Host "Existing byte-identical files skipped: $same"
Write-Host "New files copied: $($missing.Count)"
Write-Host "Install root: $InstallRoot"
Write-Host "Project-file backups: $backupRoot"
Write-Host 'No existing source file was overwritten.'
Write-Host 'No database was published.'
