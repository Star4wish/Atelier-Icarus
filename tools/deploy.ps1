# ASCII-only deploy helper. Only writes BepInEx\plugins\Atelier-Icarus (backs up previous files inside that folder).
param(
    [string]$GameDir = ''
)
$ErrorActionPreference = 'Stop'
if (-not $GameDir) {
    if ($env:DSP_GAME_DIR) {
        $GameDir = $env:DSP_GAME_DIR
    }
    elseif (Test-Path -LiteralPath 'C:\Program Files (x86)\Steam\steamapps\common\Dyson Sphere Program\DSPGAME_Data\Managed') {
        $GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Dyson Sphere Program'
    }
    else {
        $GameDir = 'C:\Games\Steam\steamapps\common\Dyson Sphere Program'
    }
}
$root = Split-Path -Parent $PSScriptRoot
$release = Join-Path $root 'src\Atelier-Icarus\bin\Release'
$dst = Join-Path $GameDir 'BepInEx\plugins\Atelier-Icarus'
if (-not (Test-Path -LiteralPath (Join-Path $GameDir 'BepInEx\plugins'))) { throw "Game BepInEx plugins folder not found: $GameDir" }
New-Item -ItemType Directory -Force -Path $dst | Out-Null
foreach ($name in @('Atelier-Icarus.dll','Atelier-Icarus.Core.dll')) {
    $src = Join-Path $release $name
    if (-not (Test-Path -LiteralPath $src)) { throw "Build output missing: $src" }
    $target = Join-Path $dst $name
    if (Test-Path -LiteralPath $target) {
        $bak = Join-Path $dst ($name + '.prev')
        Copy-Item -LiteralPath $target -Destination $bak -Force
    }
    Copy-Item -LiteralPath $src -Destination $target -Force
    Get-FileHash -Algorithm SHA256 -LiteralPath $target | Select-Object Hash,Path
}
# Optional DSPM model/texture assets (silent when absent): <plugin dir>\Assets\Models\<modelKey>\...
$modelsSrc = Join-Path $root 'src\Atelier-Icarus\Assets\Models'
if (Test-Path -LiteralPath $modelsSrc) {
    $modelsDst = Join-Path $dst 'Assets\Models'
    if (-not (Test-Path -LiteralPath $modelsDst)) { New-Item -ItemType Directory -Force -Path $modelsDst | Out-Null }
    Get-ChildItem -LiteralPath $modelsSrc -Recurse -File | ForEach-Object {
        $rel = $_.FullName.Substring($modelsSrc.Length).TrimStart('\')
        $target = Join-Path $modelsDst $rel
        $targetDir = Split-Path -Parent $target
        if (-not (Test-Path -LiteralPath $targetDir)) { New-Item -ItemType Directory -Force -Path $targetDir | Out-Null }
        Copy-Item -LiteralPath $_.FullName -Destination $target -Force
        Get-FileHash -Algorithm SHA256 -LiteralPath $target | Select-Object Hash,Path
    }
}
Write-Host 'DEPLOY_OK'
