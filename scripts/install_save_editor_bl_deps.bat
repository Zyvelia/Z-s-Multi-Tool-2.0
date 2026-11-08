@echo off
REM Install Save Editor Borderlands packages into Marketplace dependencies.
REM Quit Z's Multi Tool first if install from settings keeps failing.

set "TARGET=%APPDATA%\ZsMultiTool\marketplace\dependencies"
echo Installing into %TARGET%
py -3 -m pip install --disable-pip-version-check --target "%TARGET%" ^
  "bl3-cli-saveedit>=1.18.0" ^
  "ttwl-cli-saveedit>=1.0.0" ^
  "setuptools>=65.0.0" ^
  "git+https://github.com/apocalyptech/borderlands2.git"
if errorlevel 1 (
  echo.
  echo pip failed. Install Python 3 from python.org with pip, then retry.
  pause
  exit /b 1
)
echo.
echo Done. Restart Z's Multi Tool and open a BL3 .sav again.
pause
