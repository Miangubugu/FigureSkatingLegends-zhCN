@echo off
setlocal
powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "%~dp0Setup.ps1" -Uninstall
set "FSL_RESULT=%errorlevel%"
pause
exit /b %FSL_RESULT%
