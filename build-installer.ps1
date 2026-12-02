param(
    [string]$Version = "1.0.0",
    [switch]$NoZip,
    [switch]$Bundled
)

$ErrorActionPreference = "Stop"
$repoDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$projectDir = Join-Path $repoDir "apps\windows\Energize"
$publishScript = Join-Path $projectDir "publish-unpackaged.ps1"
$issScript = Join-Path $repoDir "installer\Energize.iss"
$distDir = Join-Path $repoDir "dist"
$isccCandidates = @(
    (Join-Path $env:LOCALAPPDATA "Programs\Inno Setup 6\ISCC.exe"),
    "C:\Program Files (x86)\Inno Setup 6\ISCC.exe",
    "C:\Program Files\Inno Setup 6\ISCC.exe"
)

$distDirName = if ($Bundled) { "Energize-win-x64-bundled" } else { "Energize-win-x64" }
$outputSuffix = if ($Bundled) { "-Bundled" } else { "" }
if ($Bundled) { & $publishScript -Version $Version -Bundled -NoZip } else { & $publishScript -Version $Version -NoZip }
if ($LASTEXITCODE -ne 0) { throw "Application publish failed." }

$iscc = $isccCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) {
    throw "ISCC.exe was not found. Install Inno Setup 6 first."
}

Push-Location $repoDir
try {
    & $iscc "/DMyAppVersion=$Version" "/DMyDistDir=$distDirName" "/DMyOutputSuffix=$outputSuffix" $issScript
    if ($LASTEXITCODE -ne 0) { throw "Inno Setup compilation failed with exit code $LASTEXITCODE." }
}
finally {
    Pop-Location
}

$setup = Join-Path $distDir "Energize-Setup$outputSuffix-$Version-x64.exe"
if (-not (Test-Path $setup)) { throw "Installer was not produced: $setup" }

if (-not $NoZip) {
    $zip = Join-Path $distDir "$distDirName.zip"
    if (Test-Path $zip) { Remove-Item $zip -Force }
    Compress-Archive -Path (Join-Path $distDir "$distDirName\*") -DestinationPath $zip -CompressionLevel Optimal
}

$sizeMb = [math]::Round((Get-Item $setup).Length / 1MB, 1)
Write-Host "Installer: $setup ($sizeMb MB)"
if (-not $NoZip) { Write-Host "Portable ZIP: $zip" }
