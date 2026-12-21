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

# v3 不再需要 pens.ini：settings.json 由程序首次运行自动生成（保留已有设置）
Copy-Item $exe $dst -Force

# 附带的工具与说明（驱动按键一键恢复脚本、图文说明）
$toolsSrc = Join-Path $root 'tools'
if (Test-Path $toolsSrc) {
    New-Item -ItemType Directory -Force -Path (Join-Path $dst 'tools') | Out-Null
    Copy-Item (Join-Path $toolsSrc '*') (Join-Path $dst 'tools') -Force
}
$docSrc = Join-Path $root 'docs\使用说明.md'
if (Test-Path $docSrc) { Copy-Item $docSrc (Join-Path $dst '使用说明.txt') -Force }

Set-ItemProperty -Path $runKey -Name $runName -Value ('"' + (Join-Path $dst 'OneNotePenSwitch.exe') + '"')
Start-Process -FilePath (Join-Path $dst 'OneNotePenSwitch.exe') -WorkingDirectory $dst

Write-Host "installed to $dst"
Write-Host "auto start : HKCU Run\$runName"
Write-Host "next step  : map your tablet buttons to F13..F20 in the driver (see README)"
Write-Host "tool       : $dst\tools\Restore-DriverKeys.bat (restore tablet buttons if deleted by mistake)"
