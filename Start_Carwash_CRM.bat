@echo off
title Carwash CRM Launcher
set DESKTOP_EXE=%~dp0Carwash.Desktop\bin\Debug\net10.0-windows\Carwash.Desktop.exe
if not exist "%DESKTOP_EXE%" (
    echo Building Mycarwash solution first...
    dotnet build "%~dp0Mycarwash.slnx"
)
echo Launching Carwash Desktop App (with integrated API server)...
start "" "%DESKTOP_EXE%"
exit
