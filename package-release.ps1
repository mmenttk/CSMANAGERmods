param(
    [string]$Version = "0.2.0",
    [switch]$SkipBuild
)

$ErrorActionPreference = "Stop"
$ProgressPreference = "SilentlyContinue"
Add-Type -AssemblyName System.IO.Compression.FileSystem
$Root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $Root

$Mods = @(
    "TournamentExpansion",
    "BetterRatingsAndAwards",
    "BetterTransfers",
    "MatchEngineFixesAndBalance",
    "MR15Mode",
    "PlayerBiographies",
    "ShotgunArsenal",
    "EsportsHistory",
    "ProRegenNames",
    "PlayerTraits",
    "ModSettingsTab",
    "SmartEventScheduler",
    "PlayerRetraining",
    "DynamicRivalries",
    "EconomyRebalancer",
    "GodModeObserver"
)

if (-not $SkipBuild) {
    Write-Host "Building CSManagerMods.sln (Release)..." -ForegroundColor Cyan
    & dotnet build "$Root\CSManagerMods.sln" -c Release --no-restore -m:1
    if ($LASTEXITCODE -ne 0) {
        throw "Build failed with exit code $LASTEXITCODE"
    }
}

foreach ($mod in $Mods) {
    $dll = Join-Path $Root "$mod\bin\Release\netstandard2.1\$mod.dll"
    if (-not (Test-Path $dll)) {
        throw "Missing compiled DLL: $dll (run without -SkipBuild first)"
    }
}

$ReleaseDir = Join-Path $Root "release"
if (Test-Path $ReleaseDir) {
    Remove-Item -Recurse -Force $ReleaseDir
}
New-Item -ItemType Directory -Force -Path $ReleaseDir | Out-Null

$InstallerBat = Join-Path $Root "installer\Install.bat"
$ReadmeTxt = Join-Path $Root "installer\README-INSTALL.txt"
$ExampleJson = Join-Path $Root "tournament_extensions.example.json"

# 1. Stage & zip All-in-One bundle
$AllName = "CSManagerMods-v$Version-All"
$AllDir = Join-Path $ReleaseDir $AllName
New-Item -ItemType Directory -Force -Path $AllDir | Out-Null

Copy-Item $InstallerBat -Destination $AllDir -Force
Copy-Item $ReadmeTxt -Destination $AllDir -Force
if (Test-Path $ExampleJson) {
    Copy-Item $ExampleJson -Destination $AllDir -Force
}

foreach ($mod in $Mods) {
    $destModDir = Join-Path $AllDir "BepInEx\plugins\$mod"
    New-Item -ItemType Directory -Force -Path $destModDir | Out-Null
    Copy-Item (Join-Path $Root "$mod\bin\Release\netstandard2.1\$mod.dll") -Destination $destModDir -Force
    $assetsDir = Join-Path $Root "$mod\assets"
    if (Test-Path $assetsDir) {
        Copy-Item $assetsDir -Destination (Join-Path $destModDir "assets") -Recurse -Force
    }
}

function Get-ModVersion([string]$modName, [string]$fallbackVersion) {
    $pluginCs = Join-Path $Root "$modName\src\Plugin.cs"
    if (Test-Path $pluginCs) {
        $content = Get-Content -Path $pluginCs -Raw
        if ($content -match 'PluginVersion\s*=\s*"([^"]+)"') {
            return $Matches[1]
        }
    }
    return $fallbackVersion
}

$AllZip = Join-Path $ReleaseDir "$AllName.zip"
if (Test-Path $AllZip) { Remove-Item -Force $AllZip }
[System.IO.Compression.ZipFile]::CreateFromDirectory($AllDir, $AllZip, [System.IO.Compression.CompressionLevel]::Optimal, $false)
if (Test-Path $AllDir) {
    Remove-Item -Recurse -Force $AllDir
}

# 2. Stage & zip each individual mod
$TempDir = Join-Path $ReleaseDir "_tmp_stage"
foreach ($mod in $Mods) {
    $modVer = Get-ModVersion -modName $mod -fallbackVersion $Version
    $modZipName = "$mod-v$modVer.zip"
    $modStage = Join-Path $TempDir $mod
    if (Test-Path $modStage) {
        Remove-Item -Recurse -Force $modStage
    }
    $destModDir = Join-Path $modStage "BepInEx\plugins\$mod"
    New-Item -ItemType Directory -Force -Path $destModDir | Out-Null

    Copy-Item $InstallerBat -Destination $modStage -Force
    Copy-Item $ReadmeTxt -Destination $modStage -Force
    if ($mod -eq "TournamentExpansion" -and (Test-Path $ExampleJson)) {
        Copy-Item $ExampleJson -Destination $modStage -Force
    }
    Copy-Item (Join-Path $Root "$mod\bin\Release\netstandard2.1\$mod.dll") -Destination $destModDir -Force
    $assetsDir = Join-Path $Root "$mod\assets"
    if (Test-Path $assetsDir) {
        Copy-Item $assetsDir -Destination (Join-Path $destModDir "assets") -Recurse -Force
    }

    $modZipPath = Join-Path $ReleaseDir $modZipName
    if (Test-Path $modZipPath) { Remove-Item -Force $modZipPath }
    [System.IO.Compression.ZipFile]::CreateFromDirectory($modStage, $modZipPath, [System.IO.Compression.CompressionLevel]::Optimal, $false)
}

if (Test-Path $TempDir) {
    Remove-Item -Recurse -Force $TempDir
}

Write-Host ""
Write-Host "Release artifacts ready in: $ReleaseDir" -ForegroundColor Green
Get-ChildItem $ReleaseDir -File | Sort-Object Name | Select-Object Name, @{Name="SizeKB";Expression={[math]::Round($_.Length / 1KB, 1)}} | Format-Table -AutoSize
