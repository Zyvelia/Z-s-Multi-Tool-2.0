@echo off
setlocal
cd /d "%~dp0"
if "%~1"=="10" (
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0ZMT.ps1" -QuickRelease
) else (
    powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0ZMT.ps1"
)
set "RC=%ERRORLEVEL%"
if not "%RC%"=="0" pause
exit /b %RC%
