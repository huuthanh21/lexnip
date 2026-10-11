@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Run.ps1" %*
if errorlevel 1 (
    echo.
    echo Lexnip could not start. Read the error above.
    pause
    exit /b 1
)
