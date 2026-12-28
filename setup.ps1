# Builds Ben 10: Alien Force for PC from your own disc image (US version, SLUS-21815).
#   powershell -ExecutionPolicy Bypass -File .\setup.ps1 -Iso "C:\Games\Ben 10.iso" [-Version 120-wide|120|60] [-PrepareOnly]
# -PrepareOnly stops before the build tools are downloaded: it only fetches and patches the engine.
# -EngineSource takes another place to clone the engine from, such as a copy on this PC.
param(
    [Parameter(Mandatory = $true)][string]$Iso,
    [ValidateSet('120-wide', '120', '60')][string]$Version = '120-wide',
    [switch]$PrepareOnly,
    [string]$EngineSource = 'https://github.com/exoteric33/ps2-native-recomp'
)
$ErrorActionPreference = 'Stop'
$commit = '8e7b63b14a41a3b0996bb54e551362510e2cef4e'   # the engine version these patches were made for
$root = $PSScriptRoot
$engine = Join-Path $root 'engine'
$gamePatches = Join-Path $root 'game-patches'

function Invoke-Step([string]$What, [scriptblock]$Command) {
    Write-Host "== $What"
    & $Command
    if ($LASTEXITCODE -ne 0) { throw "$What failed (exit code $LASTEXITCODE). The lines above say why." }
}

if (-not (Test-Path -LiteralPath $Iso -PathType Leaf)) { throw "There is no file $Iso" }
$Iso = (Resolve-Path -LiteralPath $Iso).ProviderPath
if (-not (Get-Command git -ErrorAction SilentlyContinue)) { throw 'Git for Windows is missing: https://git-scm.com/download/win' }

# 1. The engine, at the version the patches fit
if (-not (Test-Path -LiteralPath (Join-Path $engine '.git'))) {
    Invoke-Step 'Downloading the engine' { git clone --config core.autocrlf=false --no-checkout $EngineSource $engine }
    Invoke-Step 'Choosing the engine version' { git -C $engine checkout --quiet --detach $commit }
}
$enginePatch = Join-Path $root 'engine-patches\refresh-120.patch'
if (Select-String -LiteralPath (Join-Path $engine 'host\main.cpp') -Pattern '"--refresh"' -SimpleMatch -Quiet) {
    Write-Host '== The engine is patched already'
} else {
    Invoke-Step 'Patching the engine' { git -C $engine apply $enginePatch }
}
if ($PrepareOnly) { Write-Host 'The engine is ready. Nothing was built.'; exit 0 }

# 2. The build tools
Invoke-Step 'Downloading the build tools' {
    powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $engine 'scripts\portable.ps1')
}

# 3. The widescreen patch for the 3D view, from PCSX2's collection
$python = Join-Path $engine 'tools\portable\python\python.exe'
$communityDir = Join-Path $engine 'isos\patches'
Invoke-Step 'Downloading the widescreen patch' {
    & $python -I -X utf8 (Join-Path $engine 'scripts\pnach.py') fetch $Iso --out $communityDir
}
$community = Join-Path $communityDir 'SLUS-21815_DB2DE310.pnach'
if (-not (Test-Path -LiteralPath $community)) {
    throw 'This disc image is not the US version these patches were made for (SLUS-21815, CRC DB2DE310).'
}

# 4. The game
$patches = @{
    '120-wide' = @('ben10-120fps.pnach', 'ben10-widescreen-2d.pnach')
    '120'      = @('ben10-120fps.pnach')
    '60'       = @('ben10-60fps.pnach')
}[$Version]
$refresh = if ($Version -eq '60') { 60 } else { 120 }
$title = @{ '120-wide' = 'Play 120 FPS Widescreen'; '120' = 'Play 120 FPS'; '60' = 'Play 60 FPS' }[$Version]
$name = "ben10-$Version"
$arguments = @('scripts/port.sh', $name, $Iso.Replace('\', '/'), '--native-only', '--no-explore')
foreach ($file in $patches) { $arguments += '--pnach', (Join-Path $gamePatches $file).Replace('\', '/') }
$arguments += '--pnach', $community.Replace('\', '/'), '--pnach-section', 'Widescreen 16:9'
Push-Location $engine
try {
    Invoke-Step 'Building the game (this takes several minutes)' {
        & {  # a scope of its own: env.ps1 sets $root and $name, which this script uses too
            . (Join-Path $engine 'tools\portable\env.ps1') -Quiet
            & (Join-Path $engine 'tools\portable\mingit\usr\bin\bash.exe') @arguments
        }
    }
} finally { Pop-Location }

# 5. Something to double-click
# On the same drive the build links the disc image into the engine folder; on another drive the game reads your file where it is.
$disc = "games/$name/disc.iso"
if (-not (Test-Path -LiteralPath (Join-Path $engine "games\$name\disc.iso"))) { $disc = $Iso.Replace('%', '%%') }
@"
@echo off
title Ben 10 Alien Force (keep this window open while you play)
cd /d "%~dp0engine"
build\native-$name\ps2run.exe games/$name/patched/SLUS_218.15 --disc "$disc" --window --game-dir games/$name --memcard games/$name/ben10.ps2 --widescreen --refresh $refresh --patches games/$name/patches.txt
if errorlevel 1 (echo. & echo The game stopped with an error. The lines above say why. & pause)
"@ | Set-Content -LiteralPath (Join-Path $root "$title.bat") -Encoding Oem
Write-Host "Done. Double-click `"$title.bat`" to play."
