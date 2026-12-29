@echo off
setlocal EnableExtensions DisableDelayedExpansion
pushd "%~dp0" || exit /b 1
powershell.exe -NoLogo -NoProfile -ExecutionPolicy RemoteSigned -File "build\windows.ps1" -Initialize
set "result=%errorlevel%"
popd
if not "%result%"=="0" (
    echo Initialization failed. Check the error above. If Windows requires a restart, restart and rerun _Init.bat.
    pause
    exit /b %result%
)
echo Initialization and build completed. Run _Build_And_Run.bat to start HIF Assist for Canon.
exit /b 0
