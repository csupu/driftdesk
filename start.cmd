@echo off
rem Starts Driftdesk, building it first if needed. If it is already running, this raises it over your windows.
cd /d "%~dp0"
if not exist "src\bin\Release\net8.0-windows10.0.19041.0\Driftdesk.exe" dotnet build src -c Release -v q || pause
start "" "src\bin\Release\net8.0-windows10.0.19041.0\Driftdesk.exe"
