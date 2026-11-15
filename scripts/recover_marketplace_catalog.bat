@echo off
setlocal
cd /d "%~dp0\.."
py -3 scripts\recover_marketplace_catalog.py %*
set EC=%ERRORLEVEL%
if not "%EC%"=="0" pause
exit /b %EC%
