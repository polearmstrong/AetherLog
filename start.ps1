param(
    [switch]$Rebuild,
    [switch]$WebOnly,
    [int]$Port = 5219
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$exe = Join-Path $root "src\Aion2Companion.Desktop\bin\Release\net10.0-windows\AetherLog.exe"

if ($Rebuild -or !(Test-Path $exe)) {
    Write-Host "Building AetherLog (Aion 2 Companion)..." -ForegroundColor Cyan
    dotnet build "$root\Aion2Companion.slnx" -c Release --nologo
}

if ($WebOnly) {
    $env:AION2_PORT = "$Port"
    Write-Host "Starting AetherLog Server only on http://127.0.0.1:$Port ..." -ForegroundColor Green
    dotnet run --project "$root\src\Aion2Companion.Server\Aion2Companion.Server.csproj" -c Release --no-build
} else {
    Write-Host "Starting AetherLog Desktop Client..." -ForegroundColor Magenta
    Start-Process -FilePath $exe
}
