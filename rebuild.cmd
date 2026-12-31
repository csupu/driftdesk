@echo off
rem For changes in src\. Quits the running copy, builds, runs the self-test, starts again.
cd /d "%~dp0"
set EXE=src\bin\Release\net8.0-windows10.0.19041.0\Driftdesk.exe
if exist %EXE% start "" /wait %EXE% --send "{\"cmd\":\"quit\"}"
ping -n 3 127.0.0.1 >nul
dotnet build src -c Release -v q || exit /b 1
start "" /wait %EXE% --selftest data\selftest.txt
if errorlevel 1 (type data\selftest.txt & exit /b 1)
start "" %EXE%
