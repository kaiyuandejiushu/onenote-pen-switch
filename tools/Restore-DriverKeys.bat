@echo off
rem Restore the 8 tablet shortcut buttons of a Gaomon tablet to F13..F20
rem (and the OneNotePenSwitch v3 labels). Double-click to run.
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File "%~dp0Set-GaomonKeys.ps1" -V3
echo.
echo If all 8 rows now show F13..F20 in the Gaomon driver, you are done.
pause
