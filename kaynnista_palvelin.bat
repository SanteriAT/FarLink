@echo off
rem Kaynnistaa palvelimen jarjestelmanvalvojana (UAC-kysely).
cd /d "%~dp0"
net session >nul 2>&1
if %errorlevel% neq 0 (
    powershell -NoProfile -Command "Start-Process -Verb RunAs -FilePath cmd -WorkingDirectory (Get-Location) -ArgumentList '/k','python','server.py'"
    exit /b
)
python server.py
pause
