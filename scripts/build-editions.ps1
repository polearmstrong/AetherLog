<#
.SYNOPSIS
    Builds AetherLog User Client (public release) and/or Admin Client (full endpoint & protocol access).
.EXAMPLE
    .\scripts\build-editions.ps1 -Edition Both
    .\scripts\build-editions.ps1 -Edition Admin
    .\scripts\build-editions.ps1 -Edition User -SelfContained
#>
param(
    [ValidateSet('User', 'Admin', 'Both')]
    [string]$Edition = 'Both',
    [switch]$SelfContained
)

$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$proj = Join-Path $repoRoot 'src\Aion2Companion.Desktop\Aion2Companion.Desktop.csproj'
$wwwroot = Join-Path $repoRoot 'src\Aion2Companion.Server\wwwroot'
$selfContainedFlag = if ($SelfContained) { 'true' } else { 'false' }

function Publish-Edition([string]$ed) {
    $outDir = if ($ed -eq 'Admin') {
        Join-Path $repoRoot 'dist\AetherLog-Admin'
    } else {
        Join-Path $repoRoot 'dist\AetherLog'
    }

    Write-Host "`n=== Publishing AetherLog [$ed Edition] -> $outDir ===" -ForegroundColor Cyan
    dotnet publish $proj `
        -c Release `
        -r win-x64 `
        --self-contained $selfContainedFlag `
        -p:AetherLogEdition=$ed `
        -p:DebugType=none `
        -p:DebugSymbols=false `
        -o $outDir `
        --nologo

    if ($LASTEXITCODE -ne 0) {
        throw "dotnet publish failed for $ed edition (exit $LASTEXITCODE)"
    }

    Copy-Item -Path "$wwwroot\*" -Destination (Join-Path $outDir 'wwwroot') -Recurse -Force
    Write-Host "Built $ed edition cleanly at $outDir\AetherLog.exe" -ForegroundColor Green
}

if ($Edition -eq 'Both' -or $Edition -eq 'User') { Publish-Edition 'User' }
if ($Edition -eq 'Both' -or $Edition -eq 'Admin') { Publish-Edition 'Admin' }
