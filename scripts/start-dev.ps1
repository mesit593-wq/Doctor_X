# Starts the DOCTOR X full stack locally:
# 1. Python AI & RAG Service (http://127.0.0.1:8001)
# 2. ASP.NET Core Web API (http://127.0.0.1:5080)
# 3. WPF Windows Desktop App

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot

$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"
$env:DOTNET_SKIP_FIRST_TIME_EXPERIENCE = "1"

# Load .env file if present so backend keys stay out of code
$dotEnv = Join-Path $root ".env"
if (Test-Path $dotEnv) {
    Get-Content $dotEnv | ForEach-Object {
        $line = $_.Trim()
        if ($line -and -not $line.StartsWith("#") -and $line.Contains("=")) {
            $parts = $line.Split("=", 2)
            [Environment]::SetEnvironmentVariable($parts[0].Trim(), $parts[1].Trim(), "Process")
        }
    }
}

Write-Host "1/3 Starting DoctorX.AI (FastAPI) on http://127.0.0.1:8001 ..."
$aiProc = Start-Process -FilePath "$root\DoctorX.AI\.venv\Scripts\python.exe" `
    -ArgumentList "-m uvicorn app.main:app --host 127.0.0.1 --port 8001" `
    -WorkingDirectory "$root\DoctorX.AI" `
    -PassThru

Write-Host "2/3 Building DoctorX.API and DoctorX.Desktop sequentially (avoids NuGet lock collision)..."
dotnet build "$root\DoctorX.API\DoctorX.API.csproj" --no-restore --disable-build-servers -m:1 -p:UseSharedCompilation=false
dotnet build "$root\DoctorX.Desktop\DoctorX.Desktop.csproj" --no-restore --disable-build-servers -m:1 -p:UseSharedCompilation=false

Write-Host "Starting DoctorX.API (ASP.NET Core) on http://127.0.0.1:5080 ..."
$apiProc = Start-Process -FilePath "dotnet" `
    -ArgumentList "run --no-build --project `"$root\DoctorX.API\DoctorX.API.csproj`" --urls http://127.0.0.1:5080" `
    -WorkingDirectory $root `
    -PassThru

# Wait briefly for DoctorX.API to initialize LocalDB and listen on port 5080
Start-Sleep -Seconds 5

Write-Host "3/3 Launching DOCTOR X Desktop GUI..."
$env:DOCTORX_API_BASE_URL = "http://127.0.0.1:5080"
$desktopExe = Join-Path $root "DoctorX.Desktop\bin\Debug\net10.0-windows\DoctorX.Desktop.exe"
Start-Process -FilePath $desktopExe -WorkingDirectory (Split-Path -Parent $desktopExe)
Write-Host "DOCTOR X Desktop GUI launched! (AI PID: $($aiProc.Id), API PID: $($apiProc.Id))"
