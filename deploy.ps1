param(
    [string]$GameDir = "C:\Program Files (x86)\Steam\steamapps\common\Sephiria"
)

$ErrorActionPreference = "Stop"
$projectRoot = $PSScriptRoot
$projectFile = Join-Path $projectRoot "src\SephiriaAcheronMod.csproj"
$buildOutput = Join-Path $projectRoot "src\bin\Debug\netstandard2.1\SephiriaAcheronMod.dll"
$metadataSource = Join-Path $projectRoot "package\metadata.json"
$assetsSource = Join-Path $projectRoot "package\assets"
$modDir = Join-Path $GameDir "WorkshopLocal\acheron-weapon"
$binDir = Join-Path $modDir "bin"
$assetsDestination = Join-Path $modDir "assets"

$requiredAssets = @(
    "sprites\acheron_icon.png",
    "sprites\acheron_combined.png",
    "sprites\acheron_blade.png",
    "sprites\acheron_scabbard.png",
    "sprites\acheron_flash.png",
    "hud\dream_fragment_normal.png",
    "hud\dream_fragment_ready.png",
    "hud\dream_fragment_flash.png",
    "hud\azusaka_mark.png"
)

# Existing basic/dash FX (18 frames).
$requiredAssets += @(0..4 | ForEach-Object { "fx\acheron_basic1_$_.png" })
$requiredAssets += @(0..5 | ForEach-Object { "fx\acheron_basic2_$_.png" })
$requiredAssets += @(0..6 | ForEach-Object { "fx\acheron_dash_$_.png" })

# Final combo FX (44 frames), validated before build/deploy.
foreach ($layer in @("rupture", "blackhole", "lightning", "shards")) {
    $requiredAssets += @(0..9 | ForEach-Object {
        "fx\final_combo\$layer\acheron_${layer}_{0:D2}.png" -f $_
    })
}
$requiredAssets += @(0..3 | ForEach-Object {
    "fx\final_combo\trails\acheron_trail_{0:D2}.png" -f $_
})

$requiredAssets += "fx\ultimate\acheron_ultimate_wave.bundle"
$requiredAssets += @(0..2 | ForEach-Object { "fx\ultimate\petals\acheron_petal_{0:D2}.png" -f $_ })
$requiredAssets += @(0..8 | ForEach-Object { "fx\ultimate\slashes\acheron_ultimate_slash_{0:D2}.png" -f $_ })
$requiredAssets += @(0..7 | ForEach-Object { "fx\ultimate\blooms\acheron_ultimate_bloom_{0:D2}.png" -f $_ })

# Final ultimate FX (42 frames). Preserve the already-built phase 9 bundle.
$requiredAssets += @(0..9 | ForEach-Object { "fx\ultimate\final_cut\acheron_final_cut_{0:D2}.png" -f $_ })
$requiredAssets += @(0..7 | ForEach-Object { "fx\ultimate\final_fracture\acheron_final_fracture_{0:D2}.png" -f $_ })
$requiredAssets += @(0..11 | ForEach-Object { "fx\ultimate\final_core\acheron_final_core_{0:D2}.png" -f $_ })
$requiredAssets += @(0..11 | ForEach-Object { "fx\ultimate\final_shards\acheron_final_shards_{0:D2}.png" -f $_ })

Write-Host ""
Write-Host "[INFO] Validating project files..." -ForegroundColor Cyan
if (-not (Test-Path -LiteralPath $GameDir -PathType Container)) {
    throw "Game directory not found: $GameDir"
}
foreach ($file in @($projectFile, $metadataSource)) {
    if (-not (Test-Path -LiteralPath $file -PathType Leaf)) {
        throw "Required project file not found: $file"
    }
}
foreach ($asset in $requiredAssets) {
    $path = Join-Path $assetsSource $asset
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Required asset not found: $path"
    }
    Write-Host "[OK] $asset" -ForegroundColor Green
}

Write-Host ""
Write-Host "[INFO] Building Acheron Mod..." -ForegroundColor Cyan
dotnet build $projectFile -c Debug "-p:GameDir=$GameDir"
if ($LASTEXITCODE -ne 0) {
    throw "Build failed. Deployment cancelled."
}
if (-not (Test-Path -LiteralPath $buildOutput -PathType Leaf)) {
    throw "Build output not found: $buildOutput"
}
Write-Host "[SUCCESS] Build completed." -ForegroundColor Green

New-Item -ItemType Directory -Path $binDir -Force | Out-Null
Copy-Item -LiteralPath $buildOutput -Destination $binDir -Force
Copy-Item -LiteralPath $metadataSource -Destination $modDir -Force
Write-Host "[SUCCESS] DLL and metadata deployed." -ForegroundColor Green

Write-Host ""
Write-Host "[INFO] Deploying weapon, HUD and FX assets..." -ForegroundColor Cyan
foreach ($asset in $requiredAssets) {
    $source = Join-Path $assetsSource $asset
    $destination = Join-Path $assetsDestination $asset
    $directory = Split-Path -Parent $destination
    New-Item -ItemType Directory -Path $directory -Force | Out-Null
    Copy-Item -LiteralPath $source -Destination $destination -Force
    Write-Host "[OK] Deployed: $asset" -ForegroundColor Green
}

Write-Host ""
Write-Host "========================================"
Write-Host "[SUCCESS] Acheron Mod deployed." -ForegroundColor Green
Write-Host "========================================"
Write-Host "Location: $modDir"
Write-Host ""
