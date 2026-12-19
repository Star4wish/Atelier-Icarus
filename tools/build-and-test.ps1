# ASCII-only build/test helper for Atelier-Icarus.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$testProj = Join-Path $root 'tests\Atelier-Icarus.Core.Tests\Atelier-Icarus.Core.Tests.csproj'
$pluginProj = Join-Path $root 'src\Atelier-Icarus\Atelier-Icarus.csproj'
Write-Host '=== Core tests (Release) ==='
dotnet run --project $testProj -c Release --nologo
if ($LASTEXITCODE -ne 0) { throw "Core tests failed: $LASTEXITCODE" }
Write-Host '=== Plugin build (Release, net472) ==='
dotnet build $pluginProj -c Release -v:minimal --nologo
if ($LASTEXITCODE -ne 0) { throw "Plugin build failed: $LASTEXITCODE" }
Write-Host 'BUILD_AND_TEST_OK'
