# Packages DOCTOR X Windows Desktop Application into dist/DoctorX-Windows
param(
    [string]$Configuration = "Release",
    [string]$Runtime = "win-x64",
    [switch]$SelfContained
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
$outDir = Join-Path $root "dist\DoctorX-Windows"

if (Test-Path $outDir) {
    Remove-Item $outDir -Recurse -Force
}

$scFlag = if ($SelfContained) { "--self-contained true" } else { "--self-contained false" }

Write-Host "Publishing DoctorX.Desktop ($Configuration, $Runtime) to $outDir ..."
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = "1"

dotnet publish "$root\DoctorX.Desktop\DoctorX.Desktop.csproj" `
    -c $Configuration `
    -r $Runtime `
    --no-restore `
    --disable-build-servers `
    -m:1 `
    -p:UseSharedCompilation=false `
    -p:SelfContained=$($SelfContained.IsPresent.ToString().ToLower()) `
    -o $outDir

Write-Host "Packaged successfully at: $outDir"
