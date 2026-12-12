[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)]
    [string]$SpacetimeDBSourceRoot,
    [switch]$DryRun
)
$ErrorActionPreference = 'Stop'

function Read-Normalized([string]$Path) {
    if (!(Test-Path -LiteralPath $Path)) { throw "Missing v2.17 source file: $Path" }
    $Text = [System.IO.File]::ReadAllText($Path)
    return $Text.Replace("`r`n", "`n")
}
function Replace-One([string]$Text, [string]$Old, [string]$New, [string]$Label) {
    $Count = ([regex]::Matches($Text, [regex]::Escape($Old))).Count
    if ($Count -ne 1) {
        throw "Patch anchor '$Label' expected exactly once, found $Count. No files have been written."
    }
    return $Text.Replace($Old, $New)
}
function Write-Utf8NoBom([string]$Path, [string]$Content) {
    $Utf8 = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($Path, $Content, $Utf8)
}

if (!(Test-Path -LiteralPath (Join-Path $SpacetimeDBSourceRoot '.git'))) {
    throw 'The supplied path is not a Git checkout.'
}
$Tag = (& git -C $SpacetimeDBSourceRoot describe --tags --exact-match HEAD 2>$null | Out-String).Trim()
if ($LASTEXITCODE -ne 0 -or $Tag -ne 'v2.17.0') {
    throw "This patch requires the exact SpacetimeDB v2.17.0 tag. Current tag: '$Tag'."
}

$RelativeFiles = @(
    'crates/cli/src/common_args.rs',
    'crates/cli/src/tasks/csharp.rs',
    'crates/cli/src/subcommands/init.rs',
    'crates/bindings-csharp/Runtime/Runtime.csproj',
    'crates/bindings-csharp/Runtime/build/SpacetimeDB.Runtime.targets',
    'crates/bindings-csharp/BSATN.Runtime/BSATN.Runtime.csproj',
    'modules/Directory.Build.props',
    'templates/basic-cs/spacetimedb/StdbModule.csproj'
)
$Plan = @{}
foreach ($Relative in $RelativeFiles) {
    $Plan[$Relative] = Read-Normalized (Join-Path $SpacetimeDBSourceRoot $Relative)
}

# 1. CLI common argument parsing: accept --dotnet-version 11.
$Relative = 'crates/cli/src/common_args.rs'
$P = $Plan[$Relative]
$P = Replace-One $P '.help("Target .NET SDK major version for C# projects (e.g. 8 or 10). Auto-detected when omitted.")' '.help("Target .NET SDK major version for C# projects (e.g. 8, 10, or 11). Auto-detected when omitted.")' 'common args SDK help'
$P = Replace-One $P 'Ok(version @ (8 | 10)) => Ok(version),' 'Ok(version @ (8 | 10 | 11)) => Ok(version),' 'common args SDK parser'
$P = Replace-One $P 'Unsupported --dotnet-version {version}. Supported values: 8, 10.' 'Unsupported --dotnet-version {version}. Supported values: 8, 10, 11.' 'common args validation message'
$P = Replace-One $P 'NativeAOT-LLVM in only supported on Windows and Linux (.NET 10).' 'NativeAOT-LLVM is experimental for .NET 11 in this v2.17 compatibility patch; Windows and Linux x64 only.' 'common args AOT message'
$Old = @'
        assert_eq!(parse_optional_dotnet_version(Some("10")).unwrap(), Some(10));
'@
$New = @'
        assert_eq!(parse_optional_dotnet_version(Some("10")).unwrap(), Some(10));
        assert_eq!(parse_optional_dotnet_version(Some("11")).unwrap(), Some(11));
'@
$P = Replace-One $P $Old $New 'common args SDK 11 test'
$Plan[$Relative] = $P

# 2. CLI C# build path: net11.0 NativeAOT-LLVM. SpacetimeDB host ABI remains 10.x.
$Relative = 'crates/cli/src/tasks/csharp.rs'
$P = $Plan[$Relative]
$Old = @'
        10 => Ok(r#"{"sdk":{"version":"10.0.100","rollForward":"latestMinor"}}"#.to_string()),
        _ => anyhow::bail!("Unsupported .NET SDK version: {major}. SpacetimeDB requires .NET SDK 8.0 or 10.0."),
'@
$New = @'
        10 => Ok(r#"{"sdk":{"version":"10.0.100","rollForward":"latestMinor"}}"#.to_string()),
        11 => Ok(r#"{"sdk":{"version":"11.0.100","rollForward":"latestPatch"}}"#.to_string()),
        _ => anyhow::bail!("Unsupported .NET SDK version: {major}. This experimental v2.17 path supports .NET SDK 8.0, 10.0, or 11.0."),
'@
$P = Replace-One $P $Old $New 'csharp CLI global.json version 11'
$Old = @'
    Net10Aot,
'@
$New = @'
    Net10Aot,
    /// .NET 11 NativeAOT-LLVM experimental path. Requires the 11.x LLVM packages.
    Net11Aot,
'@
$P = Replace-One $P $Old $New 'csharp build path enum'
$Old = @'
        // .NET 10: always use NativeAOT-LLVM, no flag needed.
'@
$New = @'
        // .NET 11: experimental NativeAOT-LLVM path, enabled only after package preflight.
        (Some(11), _) => CsharpBuildPath::Net11Aot,
        // .NET 10: always use NativeAOT-LLVM, no flag needed.
'@
$P = Replace-One $P $Old $New 'csharp CLI build selector'
$Old = @'
        CsharpBuildPath::Net10Aot => 10,
'@
$New = @'
        CsharpBuildPath::Net10Aot => 10,
        CsharpBuildPath::Net11Aot => 11,
'@
$P = Replace-One $P $Old $New 'csharp CLI selected SDK major'
$P = Replace-One $P 'matches!(build_path, CsharpBuildPath::Net8Aot | CsharpBuildPath::Net10Aot)' 'matches!(build_path, CsharpBuildPath::Net8Aot | CsharpBuildPath::Net10Aot | CsharpBuildPath::Net11Aot)' 'csharp NativeAOT host validation'
$P = Replace-One $P 'CsharpBuildPath::Net8Aot | CsharpBuildPath::Net10Aot =>' 'CsharpBuildPath::Net8Aot | CsharpBuildPath::Net10Aot | CsharpBuildPath::Net11Aot =>' 'csharp NativeAOT environment selection'
$Old = @'
        CsharpBuildPath::Net10Aot => ("net10.0", "native"),
'@
$New = @'
        CsharpBuildPath::Net10Aot => ("net10.0", "native"),
        CsharpBuildPath::Net11Aot => ("net11.0", "native"),
'@
$P = Replace-One $P $Old $New 'csharp target framework output path'
$P = Replace-One $P 'if matches!(build_path, CsharpBuildPath::Net10Aot) {' 'if matches!(build_path, CsharpBuildPath::Net10Aot | CsharpBuildPath::Net11Aot) {' 'csharp wasi-wasm RID selection'
$Plan[$Relative] = $P

# 3. CLI init/scaffolding: create net11 projects and default to SDK 11 if installed.
$Relative = 'crates/cli/src/subcommands/init.rs'
$P = $Plan[$Relative]
$P = Replace-One $P 'options.native_aot || dotnet_major == Some(10)' 'options.native_aot || dotnet_major == Some(10) || dotnet_major == Some(11)' 'init enables AOT for net11'
$P = Replace-One $P 'Target .NET SDK major version for C# projects (e.g. 8 or 10). Defaults to 10 except on macOS or when only .NET 8 is installed.' 'Target .NET SDK major version for C# projects (e.g. 8, 10, or 11). Defaults to 11 when installed on supported Windows/Linux hosts.' 'init CLI SDK help'
$Old = @'
    10
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
enum Dotnet8DefaultReason
'@
$New = @'
    if installed_majors.as_deref().is_some_and(|majors| majors.contains(&11)) {
        return 11;
    }

    10
}

#[derive(Debug, Clone, Copy, PartialEq, Eq)]
enum Dotnet8DefaultReason
'@
$P = Replace-One $P $Old $New 'init prefers SDK 11 when installed'
$Old = @'
        10 => "{\n  \"sdk\": {\n    \"version\": \"10.0.100\",\n    \"rollForward\": \"latestMinor\"\n  }\n}\n",
'@
$New = @'
        10 => "{\n  \"sdk\": {\n    \"version\": \"10.0.100\",\n    \"rollForward\": \"latestMinor\"\n  }\n}\n",
        11 => "{\n  \"sdk\": {\n    \"version\": \"11.0.100\",\n    \"rollForward\": \"latestPatch\"\n  }\n}\n",
'@
$P = Replace-One $P $Old $New 'init generated global.json SDK 11'
$Old = @'
        10 => "net10.0",
'@
$New = @'
        10 => "net10.0",
        11 => "net11.0",
'@
$P = Replace-One $P $Old $New 'init target framework mapping'
$Old = @'
    if content.contains("<TargetFrameworks>net8.0;net10.0</TargetFrameworks>") {
        return Ok(content.replace(
            "<TargetFrameworks>net8.0;net10.0</TargetFrameworks>",
            &target_framework_property,
        ));
    }
'@
$New = @'
    if content.contains("<TargetFrameworks>net8.0;net10.0;net11.0</TargetFrameworks>") {
        let selected = content.replace(
            "<TargetFrameworks>net8.0;net10.0;net11.0</TargetFrameworks>",
            &target_framework_property,
        );
        if dotnet_major == 11 {
            return Ok(selected.replace(
                "Version=\"2.17.*\"",
                "Version=\"2.17.0-net11.0-preview.1\"",
            ));
        }
        return Ok(selected);
    }
'@
$P = Replace-One $P $Old $New 'init TFM selection and preview package version'
$Old = @'
        assert!(csharp_global_json(10).contains("\"rollForward\": \"latestMinor\""));
'@
$New = @'
        assert!(csharp_global_json(10).contains("\"rollForward\": \"latestMinor\""));
        assert!(csharp_global_json(11).contains("\"version\": \"11.0.100\""));
        assert!(csharp_global_json(11).contains("\"rollForward\": \"latestPatch\""));
'@
$P = Replace-One $P $Old $New 'init SDK 11 global json tests'
$Old = @'
        assert_eq!(options.dotnet_version, Some(10));
'@
$New = @'
        assert_eq!(options.dotnet_version, Some(10));
        let matches = cli().try_get_matches_from(["init", "--dotnet-version", "11"]).unwrap();
        let options = InitOptions::from_args(&matches).unwrap();
        assert_eq!(options.dotnet_version, Some(11));
'@
$P = Replace-One $P $Old $New 'init CLI SDK 11 argument test'
$Plan[$Relative] = $P

# 4. Runtime package: add net11 managed and WASM runtime assets.
$Relative = 'crates/bindings-csharp/Runtime/Runtime.csproj'
$P = $Plan[$Relative]
$P = Replace-One $P '<TargetFrameworks>net8.0;net10.0</TargetFrameworks>' '<TargetFrameworks>net8.0;net10.0;net11.0</TargetFrameworks>' 'Runtime project target frameworks'
$Old = @'
    <None Include="buildTransitive/net10.0/*" Pack="true" PackagePath="buildTransitive/net10.0" />
'@
$New = @'
    <None Include="buildTransitive/net10.0/*" Pack="true" PackagePath="buildTransitive/net10.0" />
    <None Include="buildTransitive/net11.0/*" Pack="true" PackagePath="buildTransitive/net11.0" />
'@
$P = Replace-One $P $Old $New 'Runtime net11 buildTransitive package assets'
$P = Replace-One $P '<Target Name="PackWasmRuntime" Condition="''$(TargetFramework)'' == ''net10.0''">' '<Target Name="PackWasmRuntime" Condition="''$(TargetFramework)'' == ''net10.0'' Or ''$(TargetFramework)'' == ''net11.0''">' 'Runtime pack WASM target condition'
$P = Replace-One $P 'Properties="TargetFramework=net10.0;_SpacetimeDBWasmRuntime=true"' 'Properties="TargetFramework=$(TargetFramework);_SpacetimeDBWasmRuntime=true"' 'Runtime pack target framework propagation'
$P = Replace-One $P 'PackagePath="runtimes/wasi-wasm/lib/net10.0"' 'PackagePath="runtimes/wasi-wasm/lib/$(TargetFramework)"' 'Runtime pack WASM asset path'
$Plan[$Relative] = $P

# 5. Runtime MSBuild targets: net11 selects LLVM AOT; keep v2.17 host ABI.
$Relative = 'crates/bindings-csharp/Runtime/build/SpacetimeDB.Runtime.targets'
$P = $Plan[$Relative]
$P = Replace-One $P '<_UseNativeAotLlvm Condition="''$(_SpacetimeWasm)'' == ''true'' And ($(TargetFramework.StartsWith(''net10.'')) Or ''$(SPACETIMEDB_WASM_AOT)'' == ''1'')">true</_UseNativeAotLlvm>' '<_UseNativeAotLlvm Condition="''$(_SpacetimeWasm)'' == ''true'' And ($(TargetFramework.StartsWith(''net10.'')) Or $(TargetFramework.StartsWith(''net11.'')) Or ''$(SPACETIMEDB_WASM_AOT)'' == ''1'')">true</_UseNativeAotLlvm>' 'Runtime AOT condition for net11'
$P = Replace-One $P '<PropertyGroup Condition="$(TargetFramework.StartsWith(''net10.''))">' '<PropertyGroup Condition="$(TargetFramework.StartsWith(''net10.'')) Or $(TargetFramework.StartsWith(''net11.''))">' 'Runtime output type net11'
$P = Replace-One $P 'Condition="''$(_UseNativeAotLlvm)'' == ''true'' And $(TargetFramework.StartsWith(''net10.''))">' 'Condition="''$(_UseNativeAotLlvm)'' == ''true'' And ($(TargetFramework.StartsWith(''net10.'')) Or $(TargetFramework.StartsWith(''net11.'')))">' 'Runtime WASM project reference propagation for net11'
$Old = @'
      <WasiSdkVersion Condition="$(TargetFramework.StartsWith('net10.'))">29</WasiSdkVersion>
'@
$New = @'
      <WasiSdkVersion Condition="$(TargetFramework.StartsWith('net10.'))">29</WasiSdkVersion>
      <WasiSdkVersion Condition="$(TargetFramework.StartsWith('net11.'))">29</WasiSdkVersion>
      <WasiSdkVersion Condition="$(TargetFramework.StartsWith('net11.')) And '$(SPACETIMEDB_WASI_SDK_VERSION)' != ''">$(SPACETIMEDB_WASI_SDK_VERSION)</WasiSdkVersion>
'@
$P = Replace-One $P $Old $New 'Runtime net11 WASI SDK version'
if ($P -notmatch '<SpacetimeNamespace>spacetime_10\.0</SpacetimeNamespace>' -or $P -match 'spacetime_11\.') {
    throw 'Unexpected host ABI namespace change detected. No source files have been written.'
}
$Plan[$Relative] = $P

# 6. BSATN runtime, workspace props, and the basic C# module template.
$Relative = 'crates/bindings-csharp/BSATN.Runtime/BSATN.Runtime.csproj'
$P = $Plan[$Relative]
$P = Replace-One $P '<TargetFrameworks>netstandard2.1;net8.0;net10.0</TargetFrameworks>' '<TargetFrameworks>netstandard2.1;net8.0;net10.0;net11.0</TargetFrameworks>' 'BSATN Runtime net11 target'
$Plan[$Relative] = $P

$Relative = 'modules/Directory.Build.props'
$P = $Plan[$Relative]
$P = Replace-One $P '<TargetFrameworks>net8.0;net10.0</TargetFrameworks>' '<TargetFrameworks>net8.0;net10.0;net11.0</TargetFrameworks>' 'workspace module target frameworks'
$Old = @'
  <ItemGroup Condition="$(TargetFramework.StartsWith('net10.'))">
    <PackageReference Include="Microsoft.DotNet.ILCompiler.LLVM" Version="10.0.0-*" GeneratePathProperty="true" />
    <PackageReference Include="runtime.$(NETCoreSdkPortableRuntimeIdentifier).Microsoft.DotNet.ILCompiler.LLVM" Version="10.0.0-*" />
  </ItemGroup>
'@
$New = @'
  <ItemGroup Condition="$(TargetFramework.StartsWith('net10.'))">
    <PackageReference Include="Microsoft.DotNet.ILCompiler.LLVM" Version="10.0.0-*" GeneratePathProperty="true" />
    <PackageReference Include="runtime.$(NETCoreSdkPortableRuntimeIdentifier).Microsoft.DotNet.ILCompiler.LLVM" Version="10.0.0-*" />
  </ItemGroup>
  <ItemGroup Condition="$(TargetFramework.StartsWith('net11.'))">
    <PackageReference Include="Microsoft.DotNet.ILCompiler.LLVM" Version="11.0.0-*" GeneratePathProperty="true" />
    <PackageReference Include="runtime.$(NETCoreSdkPortableRuntimeIdentifier).Microsoft.DotNet.ILCompiler.LLVM" Version="11.0.0-*" />
  </ItemGroup>
'@
$P = Replace-One $P $Old $New 'workspace LLVM 11 packages'
$Plan[$Relative] = $P

$Relative = 'templates/basic-cs/spacetimedb/StdbModule.csproj'
$P = $Plan[$Relative]
$P = Replace-One $P '<TargetFrameworks>net8.0;net10.0</TargetFrameworks>' '<TargetFrameworks>net8.0;net10.0;net11.0</TargetFrameworks>' 'CSharp template target frameworks'
$P = Replace-One $P 'Condition="''$(RuntimeIdentifier)'' == ''wasi-wasm'' And ($(TargetFramework.StartsWith(''net10.'')) Or ''$(SPACETIMEDB_WASM_AOT)'' == ''1'')"' 'Condition="''$(RuntimeIdentifier)'' == ''wasi-wasm'' And ($(TargetFramework.StartsWith(''net10.'')) Or $(TargetFramework.StartsWith(''net11.'')) Or ''$(SPACETIMEDB_WASM_AOT)'' == ''1'')"' 'CSharp template WASM properties for net11'
# Keep the upstream 2.17.* runtime reference in the template. The init.csproj
# selector upgrades it to the local preview package only when net11.0 is selected.
$Old = @'
  <ItemGroup Condition="$(TargetFramework.StartsWith('net10.')) And '$(RuntimeIdentifier)' == 'wasi-wasm'">
    <PackageReference Include="Microsoft.DotNet.ILCompiler.LLVM" Version="10.0.0-*" />
    <PackageReference Include="runtime.$(NETCoreSdkPortableRuntimeIdentifier).Microsoft.DotNet.ILCompiler.LLVM" Version="10.0.0-*" />
  </ItemGroup>
'@
$New = @'
  <ItemGroup Condition="$(TargetFramework.StartsWith('net10.')) And '$(RuntimeIdentifier)' == 'wasi-wasm'">
    <PackageReference Include="Microsoft.DotNet.ILCompiler.LLVM" Version="10.0.0-*" />
    <PackageReference Include="runtime.$(NETCoreSdkPortableRuntimeIdentifier).Microsoft.DotNet.ILCompiler.LLVM" Version="10.0.0-*" />
  </ItemGroup>
  <ItemGroup Condition="$(TargetFramework.StartsWith('net11.')) And '$(RuntimeIdentifier)' == 'wasi-wasm'">
    <PackageReference Include="Microsoft.DotNet.ILCompiler.LLVM" Version="11.0.0-*" GeneratePathProperty="true" />
    <PackageReference Include="runtime.$(NETCoreSdkPortableRuntimeIdentifier).Microsoft.DotNet.ILCompiler.LLVM" Version="11.0.0-*" />
  </ItemGroup>
'@
$P = Replace-One $P $Old $New 'CSharp template LLVM 11 packages'
$Plan[$Relative] = $P

# Validate the plan before modifying any upstream source file.
foreach ($Relative in $RelativeFiles) {
    if ([string]::IsNullOrWhiteSpace($Plan[$Relative])) {
        throw "Patch plan unexpectedly emptied $Relative. No files have been written."
    }
}

$Net10Props = Join-Path $SpacetimeDBSourceRoot 'crates/bindings-csharp/Runtime/buildTransitive/net10.0/SpacetimeDB.Runtime.props'
$Net11Props = Join-Path $SpacetimeDBSourceRoot 'crates/bindings-csharp/Runtime/buildTransitive/net11.0/SpacetimeDB.Runtime.props'
if (!(Test-Path -LiteralPath $Net10Props)) {
    throw "Required upstream v2.17.0 net10 buildTransitive props file is missing: $Net10Props"
}
if (Test-Path -LiteralPath $Net11Props) {
    throw "Unexpected net11 buildTransitive props file already exists: $Net11Props. Review it before applying this patch."
}

if ($DryRun) {
    Write-Host 'DRY RUN PASSED: every v2.17.0 source anchor matched.' -ForegroundColor Green
    Write-Host ('Would patch ' + $RelativeFiles.Count + ' existing files and add the net11 buildTransitive props file.')
    Write-Host 'No files were changed.'
    return
}

# Back up every existing file before writing any patched file.
$Stamp = Get-Date -Format 'yyyyMMdd-HHmmss'
$BackupRoot = Join-Path $SpacetimeDBSourceRoot (Join-Path '_RiftWorldNet11PatchBackups' $Stamp)
New-Item -ItemType Directory -Path $BackupRoot -Force | Out-Null
foreach ($Relative in $RelativeFiles) {
    $SourcePath = Join-Path $SpacetimeDBSourceRoot $Relative
    $BackupPath = Join-Path $BackupRoot $Relative
    New-Item -ItemType Directory -Path (Split-Path -Parent $BackupPath) -Force | Out-Null
    Copy-Item -LiteralPath $SourcePath -Destination $BackupPath
}
foreach ($Relative in $RelativeFiles) {
    Write-Utf8NoBom (Join-Path $SpacetimeDBSourceRoot $Relative) $Plan[$Relative]
}

# The 2.17 runtime package scopes buildTransitive props by TFM. Carry the existing
# 2.17 props forward unchanged for net11, without editing the existing net10 asset.
New-Item -ItemType Directory -Path (Split-Path -Parent $Net11Props) -Force | Out-Null
Copy-Item -LiteralPath $Net10Props -Destination $Net11Props

$Manifest = [ordered]@{
    SpacetimeDBTag = 'v2.17.0'
    AppliedUtc = [DateTime]::UtcNow.ToString('o')
    BackupRoot = $BackupRoot
    Files = $RelativeFiles
    AddedFiles = @('crates/bindings-csharp/Runtime/buildTransitive/net11.0/SpacetimeDB.Runtime.props')
    AbiNamespacePreserved = 'spacetime_10.0 through spacetime_10.6'
    PreviewPackageVersion = '2.17.0-net11.0-preview.1'
    Warning = 'Experimental source patch. LLVM 11 packages and the resulting WASM ABI must pass local validation.'
}
Write-Utf8NoBom (Join-Path $BackupRoot 'net11-patch-manifest.json') ($Manifest | ConvertTo-Json -Depth 6)
Write-Host 'SpacetimeDB v2.17.0 source patch applied.' -ForegroundColor Green
Write-Host "Backups: $BackupRoot"
Write-Host 'The patched CLI has not been compiled and the module has not been published.'
