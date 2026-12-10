# Install OneNotePenSwitch to %LOCALAPPDATA%\OneNotePenSwitch and enable auto start.
# Usage:  powershell -ExecutionPolicy Bypass -File .\install.ps1
#         powershell -ExecutionPolicy Bypass -File .\install.ps1 -Uninstall
param(
    [switch]$Uninstall
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$dst  = Join-Path $env:LOCALAPPDATA 'OneNotePenSwitch'
$runKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'
$runName = 'OneNotePenSwitch'

if ($Uninstall) {
    Get-Process OneNotePenSwitch -ErrorAction SilentlyContinue | Stop-Process -Force
    Remove-ItemProperty -Path $runKey -Name $runName -ErrorAction SilentlyContinue
    if (Test-Path $dst) { Remove-Item $dst -Recurse -Force }
    Write-Host "uninstalled. remember to restore your tablet button mappings in the driver."
    return
}

$exe = Join-Path $root 'dist\OneNotePenSwitch.exe'
if (-not (Test-Path $exe)) {
    throw "dist\OneNotePenSwitch.exe not found - run build.ps1 first"
}

New-Item -ItemType Directory -Force -Path $dst | Out-Null
Get-Process OneNotePenSwitch -ErrorAction SilentlyContinue | Stop-Process -Force
Start-Sleep -Milliseconds 400

Copy-Item $exe $dst -Force
$cfg = Join-Path $root 'config\pens.ini'
if ((Test-Path $cfg) -and -not (Test-Path (Join-Path $dst 'pens.ini'))) {
    Copy-Item $cfg $dst -Force
}

Set-ItemProperty -Path $runKey -Name $runName -Value ('"' + (Join-Path $dst 'OneNotePenSwitch.exe') + '"')
Start-Process -FilePath (Join-Path $dst 'OneNotePenSwitch.exe') -WorkingDirectory $dst

Write-Host "installed to $dst"
Write-Host "auto start : HKCU Run\$runName"
Write-Host "next step  : map your tablet buttons to F13..F20 in the driver (see README)"
