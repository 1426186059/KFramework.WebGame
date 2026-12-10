@echo off
chcp 65001 >nul
REM Local asset server (dev only). This console window IS the server: close it to stop.
REM   root -> <repo>\Mir2Res
REM   url  -> http://127.0.0.1:5080/
REM   Client base address: WebGame.China.Mir2.Client/2026New/RemoteWebSetting.cs
REM Keep this file ASCII-only: cmd desyncs its read offset after chcp, and non-ASCII
REM bytes in REM/echo lines then get executed as commands. Chinese logs come from node.

setlocal
title Mir2 assets :5080

set "TOOLS=%~dp0"
set "RESROOT=%~dp0..\..\Mir2Res"

where node >nul 2>nul
if errorlevel 1 (
    echo [ERROR] node not found. Install Node.js, add it to PATH, then verify with: where node
    pause
    exit /b 1
)

if not exist "%RESROOT%\" (
    echo [ERROR] resource root not found: %RESROOT%
    pause
    exit /b 1
)

echo Starting asset server...
echo   root = %RESROOT%
echo   url  = http://127.0.0.1:5080/
echo Close this window to stop it.
echo.

node "%TOOLS%asset-server.js" --port 5080 --root "%RESROOT%"
set "RC=%errorlevel%"

echo.
if not "%RC%"=="0" (
    echo [ERROR] asset server exited with code %RC% . See the output above.
) else (
    echo Asset server stopped.
)
pause
