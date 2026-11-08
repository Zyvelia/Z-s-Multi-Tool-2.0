@echo off
setlocal
cd /d "%~dp0\.."
py -3 scripts\push_marketplace.py %*
set EC=%ERRORLEVEL%
if not "%EC%"=="0" pause
exit /b %EC%
