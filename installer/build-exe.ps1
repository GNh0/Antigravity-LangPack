# Builds dist/Antigravity-LanguagePack-Setup.exe. Needs Node.js and the .NET SDK.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$build = Join-Path $PSScriptRoot 'bin\Release\net472'

& node (Join-Path $root 'tools\build-assets.js') (Join-Path $root 'dist\assets')
if ($LASTEXITCODE -ne 0) { throw 'build-assets failed' }
& dotnet build (Join-Path $PSScriptRoot 'LanguagePackSetup.csproj') -c Release --nologo -v quiet
if ($LASTEXITCODE -ne 0) { throw 'dotnet build failed' }

$out = Join-Path $root 'dist\Antigravity-LanguagePack-Setup.exe'
Copy-Item (Join-Path $build 'Antigravity-LanguagePack-Setup.exe') $out -Force
'{0} ({1:N0} KB)' -f $out, ((Get-Item $out).Length / 1KB)
