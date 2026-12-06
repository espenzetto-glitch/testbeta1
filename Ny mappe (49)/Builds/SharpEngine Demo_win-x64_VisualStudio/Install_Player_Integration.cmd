@echo off
setlocal
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install_Player_Integration.ps1"
if errorlevel 1 (
    echo.
    echo Installation did not complete. Read the message above; existing source files were not overwritten.
    pause
    exit /b 1
)
echo.
pause
endlocal
