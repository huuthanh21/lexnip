@echo off
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0Install.ps1" %*
if errorlevel 1 (
    echo.
    echo Lexnip could not be installed. Read the error above.
    pause
    exit /b 1
)
