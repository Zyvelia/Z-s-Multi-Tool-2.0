@echo off
setlocal
REM Fixes Python SyntaxWarning: invalid escape sequence under CUE4Parse/ACL vendor scripts.
REM Run from the Dev App folder, or pass that folder as the first argument.

set "ROOT=%~1"
if "%ROOT%"=="" set "ROOT=%cd%"

where python >nul 2>nul
if errorlevel 1 (
    echo Python is not on PATH.
    pause
    exit /b 1
)

python "%~dp0fix_invalid_escape_warnings.py" "%ROOT%"
set "ERR=%ERRORLEVEL%"
echo.
pause
exit /b %ERR%
