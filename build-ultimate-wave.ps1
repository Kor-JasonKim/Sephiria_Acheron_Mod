param(
    [string]$UnityVersion,
    [string]$UnityEditor,
    [string]$ReuseProject,
    [string]$PlayerLog = "$env:USERPROFILE\AppData\LocalLow\TEAMHORAY\Sephiria\Player.log"
)
$ErrorActionPreference = 'Stop'
$repo = $PSScriptRoot
if (-not $UnityVersion -and (Test-Path -LiteralPath $PlayerLog)) {
    $line = Select-String -LiteralPath $PlayerLog -Pattern 'Initialize engine version:\s*(\S+)' | Select-Object -Last 1
    if ($line) { $UnityVersion = $line.Matches[0].Groups[1].Value }
}
if (-not $UnityVersion) { throw 'Cannot detect game Unity version. Supply -UnityVersion (exact version from Player.log).' }
if ($UnityVersion -notmatch '^\d+\.\d+\.\d+[abfp]\d+[a-zA-Z0-9]*$') { throw "Invalid Unity version: $UnityVersion" }
if (-not $UnityEditor) { $UnityEditor = Join-Path $env:ProgramFiles "Unity\Hub\Editor\$UnityVersion\Editor\Unity.exe" }
if (-not (Test-Path -LiteralPath $UnityEditor -PathType Leaf)) { throw "Matching Unity Editor not found: $UnityEditor. Install $UnityVersion using Unity Hub or pass -UnityEditor." }
$source = Join-Path $repo 'tools\ultimate-wave'
$work = Join-Path ([System.IO.Path]::GetTempPath()) ("AcheronUltimateWave-" + $UnityVersion + '-' + [Guid]::NewGuid().ToString('N'))
if ($ReuseProject) {
    $work = (Resolve-Path -LiteralPath $ReuseProject).Path
    $projectVersionFile = Join-Path $work 'ProjectSettings\ProjectVersion.txt'
    if (-not (Test-Path -LiteralPath $projectVersionFile -PathType Leaf) -or
        -not ((Get-Content -LiteralPath $projectVersionFile -Raw) -match ('(?m)^m_EditorVersion:\s*' + [regex]::Escape($UnityVersion) + '\s*$'))) {
        throw "ReuseProject does not match Unity $UnityVersion."
    }
    if ((Split-Path -Leaf $work) -notlike "AcheronUltimateWave-$UnityVersion-*") { throw 'ReuseProject must be a previous Acheron wave build project.' }
}
$log = Join-Path $work ('Editor-' + [Guid]::NewGuid().ToString('N') + '.log')
$output = Join-Path $work 'Output'
$destination = Join-Path $repo 'package\assets\fx\ultimate'
New-Item -ItemType Directory -Path $work, $output -Force | Out-Null
foreach ($folder in @('Assets','Packages')) {
    $targetFolder = Join-Path $work $folder
    New-Item -ItemType Directory -Path $targetFolder -Force | Out-Null
    Get-ChildItem -LiteralPath (Join-Path $source $folder) -Force | ForEach-Object {
        Copy-Item -LiteralPath $_.FullName -Destination $targetFolder -Recurse -Force
    }
}
$built = Join-Path $output 'acheron_ultimate_wave.bundle'
if (Test-Path -LiteralPath $built) { Remove-Item -LiteralPath $built -Force }
$settings = Join-Path $work 'ProjectSettings'
New-Item -ItemType Directory -Path $settings -Force | Out-Null
Set-Content -LiteralPath (Join-Path $settings 'ProjectVersion.txt') -Value "m_EditorVersion: $UnityVersion" -Encoding ASCII
$oldOutput = $env:ACHERON_WAVE_OUTPUT
try {
    $env:ACHERON_WAVE_OUTPUT = $output
    Write-Host "Building Windows shader bundle using Unity $UnityVersion" -ForegroundColor Cyan
    Write-Host "Editor log: $log"
    $unityArgs = @('-batchmode', '-nographics', '-quit', '-buildTarget', 'Win64', '-projectPath', ('"' + $work + '"'), '-executeMethod', 'BuildWaveBundle.Build', '-logFile', ('"' + $log + '"'))
    $process = Start-Process -FilePath $UnityEditor -ArgumentList $unityArgs -PassThru
    $lastSize = -1
    while (-not $process.WaitForExit(1500)) {
        if (Test-Path -LiteralPath $log) {
            $size = (Get-Item -LiteralPath $log).Length
            if ($size -ne $lastSize) {
                Get-Content -LiteralPath $log -Encoding UTF8 -Tail 4
                $lastSize = $size
            }
        }
    }
    $process.WaitForExit()
    if ($process.ExitCode -ne 0 -or -not (Test-Path -LiteralPath $built -PathType Leaf)) {
        if (Test-Path -LiteralPath $log) { Get-Content -LiteralPath $log -Tail 50 }
        throw "Unity shader build failed ($($process.ExitCode)). See $log"
    }
    $verified = Select-String -LiteralPath $log -Pattern '\[AcheronWaveBuild\] Verified' | Select-Object -Last 1
    if (-not $verified) { throw "Bundle load validation not recorded. See $log" }
    Write-Host $verified.Line
    New-Item -ItemType Directory -Path $destination -Force | Out-Null
    Copy-Item -LiteralPath $built -Destination $destination -Force
    Write-Host "[SUCCESS] $(Join-Path $destination 'acheron_ultimate_wave.bundle')" -ForegroundColor Green
    Write-Host "Temporary Unity project (safe to delete after successful build): $work"
} finally {
    $env:ACHERON_WAVE_OUTPUT = $oldOutput
}
