param(
    [string]$Configuration = "Release",
    [string]$Version = "1.0.0",
    [switch]$NoZip,
    [switch]$Bundled
)

$ErrorActionPreference = "Stop"
$projectDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $projectDir))
$distRoot = Join-Path $repoRoot "dist"
$appDist = Join-Path $distRoot ($(if ($Bundled) { "Energize-win-x64-bundled" } else { "Energize-win-x64" }))
$tfm = "net10.0-windows10.0.26100.0"
$rid = "win-x64"
$binDir = Join-Path $projectDir "bin\$Configuration\$tfm\$rid"

if (Test-Path $appDist) { Remove-Item $appDist -Recurse -Force }
New-Item -ItemType Directory -Force -Path $appDist | Out-Null

Push-Location $projectDir
try {
    dotnet publish $projectDir `
        -c $Configuration `
        -r $rid `
        --self-contained $(if ($Bundled) { "true" } else { "false" }) `
        -p:WindowsPackageType=None `
        -p:WindowsAppSDKSelfContained=$(if ($Bundled) { "true" } else { "false" }) `
        -p:EnableMsixTooling=false `
        -p:PublishReadyToRun=false `
        -p:PublishTrimmed=false `
        -p:Version=$Version `
        -o $appDist

    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed with exit code $LASTEXITCODE" }

    # WinUI publish omits compiled XAML and the app PRI when building an
    # unpackaged project. Copy the runtime artifacts from the build output.
    Copy-Item (Join-Path $binDir "*.xbf") $appDist -Force
    Copy-Item (Join-Path $binDir "Energize.pri") $appDist -Force
    Copy-Item (Join-Path $binDir "Controls") $appDist -Recurse -Force
    Copy-Item (Join-Path $binDir "Pages") $appDist -Recurse -Force
    Copy-Item (Join-Path $repoRoot "README.md") (Join-Path $appDist "README.md") -Force

    $exe = Join-Path $appDist "Energize.exe"
    if (-not (Test-Path $exe)) { throw "Publish did not produce Energize.exe." }

    $sizeMb = [math]::Round(((Get-ChildItem $appDist -Recurse -File | Measure-Object Length -Sum).Sum / 1MB), 1)
    Write-Host "Runnable app: $appDist ($sizeMb MB)"

    if (-not $NoZip) {
        $zip = Join-Path $distRoot ($(if ($Bundled) { "Energize-win-x64-bundled.zip" } else { "Energize-win-x64.zip" }))
        if (Test-Path $zip) { Remove-Item $zip -Force }
        Compress-Archive -Path (Join-Path $appDist "*") -DestinationPath $zip -CompressionLevel Optimal
        Write-Host "ZIP: $zip"
    }
}
finally {
    Pop-Location
}
