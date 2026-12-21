# Map the 8 shortcut buttons of a Gaomon tablet (tested: M5 + GaomonTablet 16.0.0.218)
# to keyboard keys F13..F20, which is what OneNotePenSwitch listens to.
#
# The Gaomon driver UI is drawn by DuiLib (no UI Automation at all), so this script
# clicks by coordinates relative to the driver window. It only works while the
# "Shortcut keys / 快捷键" page is shown and the driver window keeps its size.
#
# Usage:
#   powershell -ExecutionPolicy Bypass -File .\tools\Set-GaomonKeys.ps1
#   powershell -ExecutionPolicy Bypass -File .\tools\Set-GaomonKeys.ps1 -StartKey 13 -Names @('1 Tab','2 Copy') -DryRun
#   powershell -ExecutionPolicy Bypass -File .\tools\Set-GaomonKeys.ps1 -KeyIndex 4 -Names @('5 撤销')   # 只修第 5 个键 -> F17
param(
    [int]$StartKey = 13,          # first virtual key: F13 (0x7C)
    [int]$KeyIndex = -1,          # 0-based tablet button index; -1 = all buttons (0..Count-1)
    [int]$Count = 8,              # number of tablet buttons
    [string[]]$Names = @(),       # optional label for each button (any language)
    [switch]$V3,                  # pre-fill the default labels of OneNotePenSwitch v3
    [switch]$DryRun
)

if ($V3 -and $Names.Count -eq 0) {
    $Names = @('1 Esc','2 笔循环','3 笔/语音','4 截屏','5 撤销','6 复制','7 粘贴','8 Ctrl')
}

$ErrorActionPreference = 'Stop'

Add-Type @"
using System;
using System.Text;
using System.Runtime.InteropServices;
public struct RECT { public int L, T, R, B; }
public static class Win {
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int c);
    [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, IntPtr e);
    [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);

    // The main window may be hidden in the tray (MainWindowHandle == 0), so look it up by class name.
    public static IntPtr FindByClass(uint targetPid, string cls) {
        IntPtr found = IntPtr.Zero;
        EnumWindows((h, l) => {
            uint pid; GetWindowThreadProcessId(h, out pid);
            if (pid == targetPid) {
                var c = new StringBuilder(128); GetClassName(h, c, 128);
                if (c.ToString() == cls) { found = h; return false; }
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }
}
"@

$proc = Get-Process GaomonTablet -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $proc) { throw "GaomonTablet driver is not running" }

$hwnd = $proc.MainWindowHandle
if ($hwnd -eq [IntPtr]::Zero) { $hwnd = [Win]::FindByClass([uint32]$proc.Id, 'ZMainFrame') }
if ($hwnd -eq [IntPtr]::Zero) { throw "GaomonTablet window not found - open the driver from the tray icon first" }

[void][Win]::ShowWindow($hwnd, 9)   # SW_RESTORE
[void][Win]::SetForegroundWindow($hwnd)
Start-Sleep -Milliseconds 900

function Get-Rect {
    $r = New-Object RECT
    [void][Win]::GetWindowRect($hwnd, [ref]$r)
    return $r
}

function Click([int]$x, [int]$y, [int]$wait = 700) {
    if ($DryRun) { Write-Host ("  click {0},{1}" -f $x, $y); return }
    [void][Win]::SetCursorPos($x, $y)
    Start-Sleep -Milliseconds 130
    [Win]::mouse_event(0x0002, 0, 0, 0, [IntPtr]::Zero)
    Start-Sleep -Milliseconds 50
    [Win]::mouse_event(0x0004, 0, 0, 0, [IntPtr]::Zero)
    Start-Sleep -Milliseconds $wait
}

function Key([int]$vk, [bool]$up = $false) {
    [Win]::keybd_event([byte]$vk, 0, [uint32]$(if ($up) { 2 } else { 0 }), [UIntPtr]::Zero)
    Start-Sleep -Milliseconds 45
}

function Combo([int]$mod, [int]$vk) { Key $mod; Key $vk; Key $vk $true; Key $mod $true }

# --- geometry of the driver window (1200 x 836 client, tested at 100% DPI) ---
$DOT_X      = 330
$DOT_Y      = @(243, 295, 347, 400, 450, 501, 552, 604)
$REC_X      = 748     # "input key" recorder box
$REC_Y      = 404
$CLEAR_X    = 854     # the x button that clears the recorder
$CLEAR_Y    = 404
$NAME_X     = 705
$NAME_Y     = 297
$CLOSE_X    = 995
$CLOSE_Y    = 251

$r = Get-Rect
Write-Host ("driver window: {0},{1} - {2},{3}" -f $r.L, $r.T, $r.R, $r.B)
if (($r.R - $r.L) -ne 1200 -or ($r.B - $r.T) -ne 836) {
    Write-Warning "window is not 1200x836 - coordinates may be off, please verify one key first"
}

# Make sure the "Shortcut keys" page is active (clicking the tab is harmless if it already is).
Click ($r.L + 185) ($r.T + 90) 800

$indexes = if ($KeyIndex -ge 0) { @($KeyIndex) } else { @(0..($Count - 1)) }

for ($n = 0; $n -lt $indexes.Count; $n++) {
    $i = $indexes[$n]
    if ($i -lt 0 -or $i -ge $DOT_Y.Count) { throw "KeyIndex $i out of range 0..$($DOT_Y.Count - 1)" }
    $vk = 0x7C + $i                        # F13 + i
    $name = $null
    if ($Names.Count -gt $n) { $name = $Names[$n] }

    Write-Host ("key {0} -> F{1}" -f ($i + 1), ($StartKey + $i))
    Click ($r.L + $DOT_X) ($r.T + $DOT_Y[$i]) 900

    # clear the recorder, then feed it exactly one key
    Click ($r.L + $CLEAR_X) ($r.T + $CLEAR_Y) 400
    Click ($r.L + $REC_X)   ($r.T + $REC_Y)   400
    Key $vk; Key $vk $true
    Start-Sleep -Milliseconds 350

    if ($name) {
        $ok = $false
        for ($try = 0; $try -lt 6 -and -not $ok; $try++) {
            try { Set-Clipboard -Value $name; $ok = $true } catch { Start-Sleep -Milliseconds 350 }
        }
        if ($ok) {
            Click ($r.L + $NAME_X) ($r.T + $NAME_Y) 400
            Combo 0x11 0x41                    # Ctrl+A
            Start-Sleep -Milliseconds 150
            Combo 0x11 0x56                    # Ctrl+V
            Start-Sleep -Milliseconds 300
        } else {
            Write-Warning "clipboard is busy - label of key $($i + 1) was not changed"
        }
    }

    Click ($r.L + $CLOSE_X) ($r.T + $CLOSE_Y) 700   # closing the panel saves it
}

Write-Host "done. verify in the driver UI, then keep the driver minimized (do not close it)."
