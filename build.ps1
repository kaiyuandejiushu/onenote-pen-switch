# Build OneNotePenSwitch.exe with the .NET Framework 4.x compiler that ships with Windows.
# Usage:  powershell -ExecutionPolicy Bypass -File .\build.ps1
$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src  = Join-Path $root 'src\Program.cs'
$dist = Join-Path $root 'dist'
$out  = Join-Path $dist 'OneNotePenSwitch.exe'

if (-not (Test-Path $src)) { throw "source not found: $src" }
New-Item -ItemType Directory -Force -Path $dist | Out-Null

# --- locate csc.exe (64-bit first) ---
$csc = $null
foreach ($p in @(
    "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe",
    "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe")) {
    if (Test-Path $p) { $csc = $p; break }
}
if (-not $csc) { throw "csc.exe (.NET Framework 4.x) not found" }

# --- locate UI Automation / WindowsBase reference assemblies in the GAC ---
$gac = Join-Path $env:WINDIR 'Microsoft.NET\assembly\GAC_MSIL'
$refs = @('/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll')
foreach ($name in @('UIAutomationClient', 'UIAutomationTypes', 'WindowsBase')) {
    $dll = Get-ChildItem -Path (Join-Path $gac $name) -Filter "$name.dll" -Recurse -ErrorAction SilentlyContinue |
           Select-Object -First 1
    if (-not $dll) { throw "reference assembly not found in GAC: $name" }
    $refs += "/r:`"$($dll.FullName)`""
}

Write-Host "csc : $csc"
Write-Host "out : $out"
& $csc /nologo /target:winexe /optimize+ /codepage:65001 "/out:$out" $refs $src
if ($LASTEXITCODE -ne 0) { throw "compile failed ($LASTEXITCODE)" }

# ship the default config next to the exe
Copy-Item (Join-Path $root 'config\pens.ini') $dist -Force
Write-Host "done. run: $out"
