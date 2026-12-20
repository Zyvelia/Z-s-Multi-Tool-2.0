@echo off
setlocal
cd /d "%~dp0"
if exist "ZMT-Windows" goto exists
if exist "ZMT-Merged-win-x64.zip" goto exists
copy /b ZMT.zip.part00+ZMT.zip.part01+ZMT.zip.part02+ZMT.zip.part03+ZMT.zip.part04+ZMT.zip.part05+ZMT.zip.part06+ZMT.zip.part07+ZMT.zip.part08+ZMT.zip.part09+ZMT.zip.part10+ZMT.zip.part11+ZMT.zip.part12+ZMT.zip.part13 "ZMT-Merged-win-x64.zip" >nul || goto fail
powershell.exe -NoProfile -Command "$ErrorActionPreference='Stop'; $z='ZMT-Merged-win-x64.zip'; if((Get-FileHash -Algorithm SHA256 -LiteralPath $z).Hash -ne '4bcc7608678e547271d053bce2c5df983aec1af2947aae70ccb692b0828460ca'){throw 'ZIP checksum mismatch'}; Expand-Archive -LiteralPath $z -DestinationPath 'ZMT-Windows'" || goto fail
start "" explorer.exe "%cd%\ZMT-Windows"
exit /b 0
:exists
echo Extract this download into an empty folder before running Extract.bat.
pause
exit /b 1
:fail
echo Extraction failed. Check the download and available disk space.
pause
exit /b 1
