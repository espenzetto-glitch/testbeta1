[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$ServerRoot,
    [Parameter(Mandatory = $true)]
    [string]$LocalNuGetFeed,
    [string]$PreviewPackageVersion = '2.17.0-net11.0-preview.1'
)
$ErrorActionPreference = 'Stop'

$Project = Join-Path $ServerRoot 'StdbModule.csproj'
$GlobalJson = Join-Path $ServerRoot 'global.json'
$NuGetConfig = Join-Path $ServerRoot 'NuGet.Config'
if (!(Test-Path -LiteralPath $Project)) { throw "StdbModule.csproj not found: $Project" }
if (!(Test-Path -LiteralPath $GlobalJson)) { throw "global.json not found: $GlobalJson" }
if (!(Test-Path -LiteralPath $LocalNuGetFeed)) { throw "Local NuGet feed not found: $LocalNuGetFeed" }
Push-Location $ServerRoot
try {
    $Sdk = (& dotnet --version | Out-String).Trim()
    $SdkExitCode = $LASTEXITCODE
}
finally { Pop-Location }
if ($SdkExitCode -ne 0 -or $Sdk -notmatch '^11\.') { throw "The server directory must select SDK 11. Current SDK: $Sdk" }

$BuildInfoPath = Join-Path $LocalNuGetFeed 'riftworld-net11-build-info.json'
if (!(Test-Path -LiteralPath $BuildInfoPath)) { throw 'Run Build-SpacetimeDB217-Net11.ps1 first. The local preview runtime package is not verified.' }
$BuildInfo = Get-Content -LiteralPath $BuildInfoPath -Raw | ConvertFrom-Json
if ($BuildInfo.PreviewPackageVersion -ne $PreviewPackageVersion) { throw 'Preview package version does not match the built runtime.' }

$Stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$BackupRoot = Join-Path $ServerRoot (Join-Path '_RiftWorldNet11Backups' $Stamp)
New-Item -ItemType Directory -Path $BackupRoot -Force | Out-Null
Copy-Item -LiteralPath $Project -Destination (Join-Path $BackupRoot 'StdbModule.csproj')
if (Test-Path -LiteralPath $NuGetConfig) {
    Copy-Item -LiteralPath $NuGetConfig -Destination (Join-Path $BackupRoot 'NuGet.Config')
}
if (Test-Path -LiteralPath (Join-Path $ServerRoot 'RiftWorldNet11\Net11UnionProbe.Module.cs')) {
    throw 'The Net11 union probe already exists. No project files were changed.'
}

$ProjectText = [System.IO.File]::ReadAllText($Project)
$ProjectText = $ProjectText.Replace("`r`n", "`n")
$TargetAnchor = '<TargetFramework>net10.0</TargetFramework>'
if (([regex]::Matches($ProjectText, [regex]::Escape($TargetAnchor))).Count -ne 1) {
    throw 'Expected exactly one <TargetFramework>net10.0</TargetFramework> in the backend project. No changes were written.'
}
$ProjectText = $ProjectText.Replace($TargetAnchor, '<TargetFramework>net11.0</TargetFramework>')
$ProjectText = $ProjectText.Replace('$(TargetFramework.StartsWith(''net10.''))', '$(TargetFramework.StartsWith(''net11.''))')
if ($ProjectText -notmatch '<LangVersion>15\.0</LangVersion>') {
    if ($ProjectText -match '<LangVersion>') { throw 'An existing LangVersion value is not 15.0. Review it manually.' }
    $ProjectText = $ProjectText.Replace('<TargetFramework>net11.0</TargetFramework>', "<TargetFramework>net11.0</TargetFramework>`n    <LangVersion>15.0</LangVersion>")
}

function Set-PackageVersion([string]$Text, [string]$PackageName, [string]$Version) {
    $Pattern = '(<PackageReference\s+Include="' + [regex]::Escape($PackageName) + '"\s+Version=")[^"]+("[^>]*/>)'
    $Matches = [regex]::Matches($Text, $Pattern)
    if ($Matches.Count -eq 0) {
        $Line = '  <ItemGroup><PackageReference Include="' + $PackageName + '" Version="' + $Version + '" /></ItemGroup>'
        $Index = $Text.LastIndexOf('</Project>')
        if ($Index -lt 0) { throw "Cannot append package ${PackageName}: missing </Project>." }
        return $Text.Insert($Index, $Line + "`n")
    }
    return [regex]::Replace($Text, $Pattern, ('$1' + $Version + '$2'))
}
$ProjectText = Set-PackageVersion $ProjectText 'SpacetimeDB.Runtime' $PreviewPackageVersion
$ProjectText = Set-PackageVersion $ProjectText 'SpacetimeDB.BSATN.Runtime' $PreviewPackageVersion

# Update existing LLVM package versions; append only missing references.
$LlvmA = 'Microsoft.DotNet.ILCompiler.LLVM'
$LlvmB = 'runtime.$(NETCoreSdkPortableRuntimeIdentifier).Microsoft.DotNet.ILCompiler.LLVM'
$MissingLlvm = @()
foreach ($Name in @($LlvmA, $LlvmB)) {
    $Pattern = '(<PackageReference\s+Include="' + [regex]::Escape($Name) + '"\s+Version=")[^"]+("[^>]*/>)'
    $Found = [regex]::Matches($ProjectText, $Pattern)
    if ($Found.Count -gt 1) { throw "Multiple references found for $Name. Review the module project manually before applying." }
    if ($Found.Count -eq 1) {
        $ProjectText = [regex]::Replace($ProjectText, $Pattern, ('$1' + '11.0.0-*' + '$2'))
    } else {
        $MissingLlvm += $Name
    }
}
# The runtime targets import ILCompiler.LLVM.targets through the Pkg... path property.
$ProjectText = [regex]::Replace(
    $ProjectText,
    '(<PackageReference\s+Include="Microsoft\.DotNet\.ILCompiler\.LLVM"\s+Version="11\.0\.0-\*")(\s*/>)',
    '$1 GeneratePathProperty="true"$2'
)
if ($MissingLlvm.Count -gt 0) {
    $LlvmLines = @()
    foreach ($Name in $MissingLlvm) {
        if ($Name -eq $LlvmA) {
            $LlvmLines += '    <PackageReference Include="Microsoft.DotNet.ILCompiler.LLVM" Version="11.0.0-*" GeneratePathProperty="true" />'
        } else {
            $LlvmLines += '    <PackageReference Include="runtime.$(NETCoreSdkPortableRuntimeIdentifier).Microsoft.DotNet.ILCompiler.LLVM" Version="11.0.0-*" />'
        }
    }
    $GroupStart = '  <ItemGroup Condition="' + "'`$(RuntimeIdentifier)' == 'wasi-wasm'" + '">'
    $LlvmGroup = $GroupStart + "`n" + ($LlvmLines -join "`n") + "`n  </ItemGroup>`n"
    $ProjectText = $ProjectText.Insert($ProjectText.LastIndexOf('</Project>'), $LlvmGroup)
}

# Build a NuGet.Config that preserves all existing sources/settings and adds the local preview feed.
$XmlSettings = New-Object System.Xml.XmlWriterSettings
$XmlSettings.Indent = $true
$XmlSettings.Encoding = New-Object System.Text.UTF8Encoding($false)
$XmlSettings.OmitXmlDeclaration = $false
if (Test-Path -LiteralPath $NuGetConfig) {
    [xml]$ConfigXml = [System.IO.File]::ReadAllText($NuGetConfig)
} else {
    $ConfigXml = New-Object System.Xml.XmlDocument
    $ConfigXml.AppendChild($ConfigXml.CreateXmlDeclaration('1.0', 'utf-8', $null)) | Out-Null
    $ConfigXml.AppendChild($ConfigXml.CreateElement('configuration')) | Out-Null
}
$Root = $ConfigXml.SelectSingleNode('/configuration')
$Sources = $Root.SelectSingleNode('packageSources')
if ($null -eq $Sources) { $Sources = $ConfigXml.CreateElement('packageSources'); $Root.AppendChild($Sources) | Out-Null }
$ExistingSource = $Sources.SelectSingleNode("add[@key='riftworld-net11-local']")
if ($null -eq $ExistingSource) { $ExistingSource = $ConfigXml.CreateElement('add'); $ExistingSource.SetAttribute('key','riftworld-net11-local'); $Sources.AppendChild($ExistingSource) | Out-Null }
$ExistingSource.SetAttribute('value', [System.IO.Path]::GetFullPath($LocalNuGetFeed))

$Mapping = $Root.SelectSingleNode('packageSourceMapping')
if ($null -ne $Mapping) {
    $LocalMapping = $Mapping.SelectSingleNode("packageSource[@key='riftworld-net11-local']")
    if ($null -eq $LocalMapping) { $LocalMapping = $ConfigXml.CreateElement('packageSource'); $LocalMapping.SetAttribute('key','riftworld-net11-local'); $Mapping.AppendChild($LocalMapping) | Out-Null }
    foreach ($Pattern in @('SpacetimeDB.Runtime','SpacetimeDB.BSATN.Runtime')) {
        if ($null -eq $LocalMapping.SelectSingleNode("package[@pattern='$Pattern']")) {
            $PackageNode = $ConfigXml.CreateElement('package'); $PackageNode.SetAttribute('pattern',$Pattern); $LocalMapping.AppendChild($PackageNode) | Out-Null
        }
    }
}

$ProbeDirectory = Join-Path $ServerRoot 'RiftWorldNet11'
New-Item -ItemType Directory -Path $ProbeDirectory -Force | Out-Null
$ProbeFile = Join-Path $ProbeDirectory 'Net11UnionProbe.Module.cs'
$ProbeSource = @'
using SpacetimeDB;

// This deliberately small probe compiles a native C# 15 union in the
// SpacetimeDB module. It adds no tables and does not change existing reducers.
internal sealed record RiftWorldNet11Allowed(string Message);
internal sealed record RiftWorldNet11Denied(string Message);
internal union RiftWorldNet11Decision(
    RiftWorldNet11Allowed,
    RiftWorldNet11Denied);

internal static class RiftWorldNet11UnionProbe
{
    internal static string Describe(RiftWorldNet11Decision decision) => decision switch
    {
        RiftWorldNet11Allowed allowed => allowed.Message,
        RiftWorldNet11Denied denied => denied.Message,
        _ => "Unknown gate decision"
    };
}

public static partial class Module
{
    [SpacetimeDB.Reducer]
    public static void RiftWorldNet11CSharp15UnionProbe(ReducerContext ctx, bool allow)
    {
        RiftWorldNet11Decision decision = allow
            ? new RiftWorldNet11Allowed("C# 15 union says gate admission allowed")
            : new RiftWorldNet11Denied("C# 15 union says gate admission denied");

        Log.Info(RiftWorldNet11UnionProbe.Describe(decision));
    }
}
'@

# Only after all validations and backups are complete do we write the module changes.
$Utf8 = New-Object System.Text.UTF8Encoding($false)
[System.IO.File]::WriteAllText($Project, $ProjectText, $Utf8)
$Writer = [System.Xml.XmlWriter]::Create($NuGetConfig, $XmlSettings)
try { $ConfigXml.Save($Writer) } finally { $Writer.Dispose() }
[System.IO.File]::WriteAllText($ProbeFile, $ProbeSource, $Utf8)

$Manifest = [ordered]@{
    ServerRoot = $ServerRoot
    AppliedUtc = [DateTime]::UtcNow.ToString('o')
    BackupRoot = $BackupRoot
    PreviewPackageVersion = $PreviewPackageVersion
    ProbeFile = $ProbeFile
}
[System.IO.File]::WriteAllText((Join-Path $BackupRoot 'riftworld-net11-config-manifest.json'), ($Manifest | ConvertTo-Json -Depth 4), $Utf8)
Write-Host 'RiftWorld server project configured for experimental net11.0.' -ForegroundColor Green
Write-Host "Backup: $BackupRoot"
Write-Host "Added C# 15 union probe: $ProbeFile"
Write-Host 'No existing reducers, tables, project references, or Game3D files were removed.'
