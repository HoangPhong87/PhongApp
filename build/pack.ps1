<#
.SYNOPSIS
    Builds a Velopack installer (Setup.exe) for one PhongApp edition.

.DESCRIPTION
    1. dotnet publish (Release, win-x64, self-contained) into publish/<Edition>
    2. vpk pack into Releases/<Edition>  ->  PhongApp.<Edition>-win-Setup.exe

    Requires the Velopack CLI:  dotnet tool install -g vpk

.EXAMPLE
    pwsh build/pack.ps1 -Edition Basic -Version 1.0.0
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidateSet('Personal', 'Basic')]
    [string] $Edition,

    [Parameter(Mandatory)]
    [ValidatePattern('^\d+\.\d+\.\d+(-[0-9A-Za-z][0-9A-Za-z.-]*)?$')]
    [string] $Version
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'src/PhongApp/PhongApp.csproj'
$icon = Join-Path $root 'src/PhongApp/Assets/phongapp.ico'
$publishDir = Join-Path $root "publish/$Edition"
$releaseDir = Join-Path $root "Releases/$Edition"
$packId = "PhongApp.$Edition"
$packTitle = "PhongApp $Edition"

# Fail before the (slow) publish when the packer is missing.
if (-not (Get-Command vpk -ErrorAction SilentlyContinue)) {
    throw "The Velopack CLI 'vpk' was not found. Install it with: dotnet tool install -g vpk"
}

function Invoke-Step {
    param([string] $Name, [scriptblock] $Command)
    Write-Host "==> $Name" -ForegroundColor Cyan
    & $Command
    if ($LASTEXITCODE -ne 0) {
        throw "$Name failed (exit code $LASTEXITCODE)."
    }
}

# A stale publish folder could ship files from an earlier build or the other edition.
if (Test-Path $publishDir) {
    Remove-Item -Recurse -Force $publishDir
}

Invoke-Step "dotnet publish ($Edition $Version)" {
    dotnet publish $project -c Release -r win-x64 --self-contained `
        "-p:Edition=$Edition" "-p:Version=$Version" -o $publishDir
}

Invoke-Step "vpk pack ($packId $Version)" {
    vpk pack --packId $packId --packVersion $Version --packDir $publishDir `
        --mainExe PhongApp.exe --packTitle $packTitle --icon $icon -o $releaseDir
}

$setup = Join-Path $releaseDir "$packId-win-Setup.exe"
if (-not (Test-Path $setup)) {
    throw "vpk finished but $setup was not found."
}

Write-Host "Created: $setup" -ForegroundColor Green
