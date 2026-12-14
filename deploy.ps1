param(
    [string]$GameDir = "C:\Program Files (x86)\Steam\steamapps\common\Sephiria"
)

$ErrorActionPreference = "Stop"

# ========================================
# Project paths
# ========================================

$projectRoot = $PSScriptRoot

$projectFile = Join-Path $projectRoot `
    "src\SephiriaAcheronMod.csproj"

$buildOutput = Join-Path $projectRoot `
    "src\bin\Debug\netstandard2.1\SephiriaAcheronMod.dll"

$metadataSource = Join-Path $projectRoot `
    "package\metadata.json"

$spriteSource = Join-Path $projectRoot `
    "package\assets\sprites"

# ========================================
# Deployment paths
# ========================================

$modDir = Join-Path $GameDir `
    "WorkshopLocal\acheron-weapon"

$binDir = Join-Path $modDir "bin"

$spriteDestination = Join-Path $modDir `
    "assets\sprites"

# ========================================
# Required sprite files
# ========================================

$requiredSprites = @(
    "acheron_icon.png",
    "acheron_combined.png",
    "acheron_blade.png",
    "acheron_scabbard.png",
    "acheron_flash.png"
)

# ========================================
# Validate paths
# ========================================

Write-Host ""
Write-Host "[INFO] Validating project files..." `
    -ForegroundColor Cyan

if (-not (Test-Path $GameDir -PathType Container)) {
    throw "Game directory not found: $GameDir"
}

if (-not (Test-Path $projectFile -PathType Leaf)) {
    throw "Project file not found: $projectFile"
}

if (-not (Test-Path $metadataSource -PathType Leaf)) {
    throw "Metadata file not found: $metadataSource"
}

if (-not (Test-Path $spriteSource -PathType Container)) {
    throw "Sprite directory not found: $spriteSource"
}

foreach ($sprite in $requiredSprites) {
    $spritePath = Join-Path $spriteSource $sprite

    if (-not (Test-Path $spritePath -PathType Leaf)) {
        throw "Required sprite not found: $spritePath"
    }

    Write-Host "[OK] $sprite" -ForegroundColor Green
}

# ========================================
# Build mod
# ========================================

Write-Host ""
Write-Host "[INFO] Building Acheron Mod..." `
    -ForegroundColor Cyan

dotnet build $projectFile `
    -c Debug `
    "-p:GameDir=$GameDir"

if ($LASTEXITCODE -ne 0) {
    throw "Build failed. Deployment cancelled."
}

if (-not (Test-Path $buildOutput -PathType Leaf)) {
    throw "Build output not found: $buildOutput"
}

Write-Host "[SUCCESS] Build completed." `
    -ForegroundColor Green

# ========================================
# Create deployment directories
# ========================================

Write-Host ""
Write-Host "[INFO] Preparing deployment directories..." `
    -ForegroundColor Cyan

New-Item -ItemType Directory `
    -Path $modDir -Force | Out-Null

New-Item -ItemType Directory `
    -Path $binDir -Force | Out-Null

New-Item -ItemType Directory `
    -Path $spriteDestination -Force | Out-Null

# ========================================
# Deploy DLL
# ========================================

Copy-Item -Path $buildOutput `
    -Destination $binDir `
    -Force

Write-Host "[SUCCESS] Mod DLL deployed." `
    -ForegroundColor Green

# ========================================
# Deploy metadata
# ========================================

Copy-Item -Path $metadataSource `
    -Destination $modDir `
    -Force

Write-Host "[SUCCESS] Metadata deployed." `
    -ForegroundColor Green

# ========================================
# Deploy sprite assets
# ========================================

Write-Host ""
Write-Host "[INFO] Deploying sprite assets..." `
    -ForegroundColor Cyan

foreach ($sprite in $requiredSprites) {
    $spritePath = Join-Path $spriteSource $sprite

    Copy-Item -Path $spritePath `
        -Destination $spriteDestination `
        -Force

    Write-Host "[OK] Deployed: $sprite" `
        -ForegroundColor Green
}

Write-Host "[SUCCESS] Sprite assets deployed." `
    -ForegroundColor Green

# ========================================
# Deployment completed
# ========================================

Write-Host ""
Write-Host "========================================"
Write-Host "[SUCCESS] Acheron Mod deployed." `
    -ForegroundColor Green
Write-Host "========================================"
Write-Host "Location: $modDir"
Write-Host ""
