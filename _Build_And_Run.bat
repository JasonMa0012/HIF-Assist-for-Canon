@echo off
setlocal EnableExtensions DisableDelayedExpansion
pushd "%~dp0" || exit /b 1
powershell.exe -NoLogo -NoProfile -ExecutionPolicy RemoteSigned -File "build\windows.ps1"
if not "%errorlevel%"=="0" goto :failed
"dist\HIF Assist for Canon\HIF Assist for Canon.exe" %*
if not "%errorlevel%"=="0" goto :failed
popd
exit /b 0

:failed
set "result=%errorlevel%"
popd
echo Build or launch failed. Check the error above. Run _Init.bat if build tools are missing.
pause
exit /b %result%
