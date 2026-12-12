param(
    [string]$WorkingDirectory = (Join-Path $env:TEMP ('RiftWorld-SpacetimeDB-Net11-LlvmProbe-' + [Guid]::NewGuid().ToString('N')))
)
$ErrorActionPreference = 'Stop'

$Sdk = (& dotnet --version | Out-String).Trim()
if ($LASTEXITCODE -ne 0 -or $Sdk -notmatch '^11\.') {
    throw "This check must run with .NET SDK 11.0. Current SDK: $Sdk"
}

if (Test-Path -LiteralPath $WorkingDirectory) {
    throw "The probe folder already exists; choose a fresh WorkingDirectory: $WorkingDirectory"
}
New-Item -ItemType Directory -Path $WorkingDirectory -Force | Out-Null

$Project = @'
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net11.0</TargetFramework>
    <RuntimeIdentifier>wasi-wasm</RuntimeIdentifier>
    <MSBuildEnableWorkloadResolver>false</MSBuildEnableWorkloadResolver>
    <RestoreAdditionalProjectSources>https://pkgs.dev.azure.com/dnceng/public/_packaging/dotnet-experimental/nuget/v3/index.json;https://api.nuget.org/v3/index.json;$(RestoreAdditionalProjectSources)</RestoreAdditionalProjectSources>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.DotNet.ILCompiler.LLVM" Version="11.0.0-*" />
    <PackageReference Include="runtime.$(NETCoreSdkPortableRuntimeIdentifier).Microsoft.DotNet.ILCompiler.LLVM" Version="11.0.0-*" />
  </ItemGroup>
</Project>
'@

$Config = @'
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="dotnet-experimental" value="https://pkgs.dev.azure.com/dnceng/public/_packaging/dotnet-experimental/nuget/v3/index.json" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="dotnet-experimental">
      <package pattern="Microsoft.DotNet.ILCompiler.LLVM" />
      <package pattern="runtime.*" />
    </packageSource>
    <packageSource key="nuget.org">
      <package pattern="*" />
    </packageSource>
  </packageSourceMapping>
</configuration>
'@

[System.IO.File]::WriteAllText((Join-Path $WorkingDirectory 'LlvmProbe.csproj'), $Project, (New-Object System.Text.UTF8Encoding($false)))
[System.IO.File]::WriteAllText((Join-Path $WorkingDirectory 'NuGet.Config'), $Config, (New-Object System.Text.UTF8Encoding($false)))

Write-Host "Checking .NET 11 LLVM packages with SDK $Sdk ..."
dotnet restore (Join-Path $WorkingDirectory 'LlvmProbe.csproj') --configfile (Join-Path $WorkingDirectory 'NuGet.Config') --force --verbosity minimal
if ($LASTEXITCODE -ne 0) {
    Write-Host 'NOT AVAILABLE: the required LLVM 11 packages did not restore.' -ForegroundColor Red
    throw 'Stop here. A CLI version-check patch alone cannot provide a .NET 11 WASM compiler.'
}

Write-Host 'LLVM 11 package restore succeeded.' -ForegroundColor Green
$AssetsPath = Join-Path $WorkingDirectory 'obj\project.assets.json'
$Assets = Get-Content -LiteralPath $AssetsPath -Raw
if ($Assets -notmatch 'Microsoft\.DotNet\.ILCompiler\.LLVM/11\.' -or $Assets -notmatch 'runtime\.[^/]+\.Microsoft\.DotNet\.ILCompiler\.LLVM/11\.') {
    throw 'Restore returned, but project.assets.json does not contain both LLVM 11 packages. Stop.'
}
Write-Host 'Both LLVM 11 packages are confirmed in project.assets.json.' -ForegroundColor Green
