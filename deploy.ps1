param(
    [string]$GameDir = "C:\Program Files (x86)\Steam\steamapps\common\Sephiria"
)

$ErrorActionPreference = "Stop"

$projectDir = $PSScriptRoot
$projectFile = Join-Path $projectDir "src\SephiriaAcheronMod.csproj"
$buildDir = Join-Path $projectDir "src\bin\Debug\netstandard2.1"
$packageDir = Join-Path $projectDir "package"

$modDir = Join-Path $GameDir "WorkshopLocal\acheron-weapon"
$modBinDir = Join-Path $modDir "bin"

# Check game directory
if (-not (Test-Path "$GameDir\Sephiria_Data\Managed\Assembly-CSharp.dll")) {
    throw "Invalid Sephiria installation path."
}

# Build DLL
Write-Host "[1/3] Building mod..." -ForegroundColor Cyan

dotnet build $projectFile -c Debug "-p:GameDir=$GameDir"

if ($LASTEXITCODE -ne 0) {
    throw "Build failed. Deployment cancelled."
}

# Create destination directory
Write-Host "[2/3] Preparing mod directory..." -ForegroundColor Cyan

New-Item -ItemType Directory -Force $modBinDir | Out-Null

# Copy mod files
Write-Host "[3/3] Deploying mod files..." -ForegroundColor Cyan

Copy-Item "$buildDir\SephiriaAcheronMod.dll" "$modBinDir\" -Force
Copy-Item "$packageDir\metadata.json" "$modDir\" -Force

Write-Host ""
Write-Host "[SUCCESS] Acheron Mod deployed." -ForegroundColor Green
Write-Host "Location: $modDir"