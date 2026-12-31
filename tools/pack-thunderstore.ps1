# Pure-ASCII Thunderstore packer for Atelier-Icarus (Windows PowerShell 5.1 compatible).
# Stages manifest/README/CHANGELOG/icon plus plugins\Atelier-Icarus\*.dll and zips the package.
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$thunderstore = Join-Path $root 'thunderstore'
$manifestPath = Join-Path $thunderstore 'manifest.json'

# The plugin project sets AppendTargetFrameworkToOutputPath=false, so the Release assemblies normally
# live directly in bin\Release. Accept bin\Release\net472 as well for SDK defaults.
$releaseCandidates = @(
    (Join-Path $root 'src\Atelier-Icarus\bin\Release\net472'),
    (Join-Path $root 'src\Atelier-Icarus\bin\Release')
)
$releaseDir = $null
foreach ($candidate in $releaseCandidates) {
    if ((Test-Path -LiteralPath (Join-Path $candidate 'Atelier-Icarus.dll')) -and
        (Test-Path -LiteralPath (Join-Path $candidate 'Atelier-Icarus.Core.dll'))) {
        $releaseDir = $candidate
        break
    }
}
if (-not $releaseDir) {
    throw 'Release build output not found. Run tools\build-and-test.ps1 first. Expected Atelier-Icarus.dll and Atelier-Icarus.Core.dll under src\Atelier-Icarus\bin\Release\net472 or src\Atelier-Icarus\bin\Release.'
}
Write-Host ('Using Release output: ' + $releaseDir)

foreach ($name in @('manifest.json', 'README.md', 'CHANGELOG.md', 'icon.png')) {
    $path = Join-Path $thunderstore $name
    if (-not (Test-Path -LiteralPath $path)) { throw ('Missing Thunderstore file: ' + $path) }
}

$manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
$version = [string]$manifest.version_number
if ([string]::IsNullOrWhiteSpace($version)) { throw 'manifest.json has no version_number.' }

$distDir = Join-Path $root 'dist'
if (-not (Test-Path -LiteralPath $distDir)) { New-Item -ItemType Directory -Force -Path $distDir | Out-Null }
$zipPath = Join-Path $distDir ('Atelier-Icarus-' + $version + '.zip')

$stageRoot = Join-Path ([System.IO.Path]::GetTempPath()) ('atelier-icarus-thunderstore-' + [guid]::NewGuid().ToString('N'))
try {
    $pluginsDir = Join-Path $stageRoot 'plugins\Atelier-Icarus'
    New-Item -ItemType Directory -Force -Path $pluginsDir | Out-Null

    foreach ($name in @('manifest.json', 'README.md', 'CHANGELOG.md', 'icon.png')) {
        Copy-Item -LiteralPath (Join-Path $thunderstore $name) -Destination (Join-Path $stageRoot $name) -Force
    }
    foreach ($name in @('Atelier-Icarus.dll', 'Atelier-Icarus.Core.dll')) {
        Copy-Item -LiteralPath (Join-Path $releaseDir $name) -Destination (Join-Path $pluginsDir $name) -Force
    }

    if (Test-Path -LiteralPath $zipPath) { Remove-Item -LiteralPath $zipPath -Force }
    Compress-Archive -Path (Join-Path $stageRoot '*') -DestinationPath $zipPath -Force

    $zip = Get-Item -LiteralPath $zipPath
    $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $zipPath).Hash
    Write-Host ('ZIP: ' + $zip.FullName)
    Write-Host ('SIZE: ' + $zip.Length + ' bytes')
    Write-Host ('SHA256: ' + $hash)
    Write-Host 'ENTRIES:'
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $archive = [System.IO.Compression.ZipFile]::OpenRead($zipPath)
    try {
        foreach ($entry in $archive.Entries) {
            Write-Host ('  ' + $entry.FullName + ' (' + $entry.Length + ' bytes)')
        }
    }
    finally {
        $archive.Dispose()
    }
}
finally {
    if (Test-Path -LiteralPath $stageRoot) { Remove-Item -LiteralPath $stageRoot -Recurse -Force }
}
