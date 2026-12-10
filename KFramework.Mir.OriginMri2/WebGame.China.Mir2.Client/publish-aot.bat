@echo off
chcp 65001 >nul
REM AOT publish helper for this client project.
REM Keep this file ASCII-only: cmd desyncs its read offset after chcp, and non-ASCII
REM bytes in REM/echo lines then get executed as commands. Chinese build output from
REM dotnet still renders correctly because of the 65001 code page above.
REM
REM Usage: double-click it, or run from any directory (it cds to its own folder).
REM
REM Properties passed on purpose:
REM   PublishTrimmed=true     trim unused code (smaller output)
REM   TrimMode=link           trim per linked assembly (more aggressive than copy)
REM   RunAOTCompilation=true  ahead-of-time compile (faster startup, much slower build)
REM The csproj already sets RunAOTCompilation, passing it again is a harmless no-op.
REM
REM The TS engine (jsengine) needs no manual step: the csproj BuildTypeScript target runs
REM npm run build:release for Release and SyncJsEngine copies the result into wwwroot.

setlocal
cd /d "%~dp0"

set "CSPROJ=WebGame.China.Mir2.Client.csproj"

if not exist "%CSPROJ%" (
    echo [ERROR] project file not found: %~dp0%CSPROJ%
    pause
    exit /b 1
)

echo.
echo === Publish AOT : %CSPROJ%  (Configuration=Release) ===
echo.

dotnet publish "%CSPROJ%" -c Release -p:PublishTrimmed=true -p:TrimMode=link -p:RunAOTCompilation=true
set "RC=%errorlevel%"

if not "%RC%"=="0" goto :failed

echo.
echo === Done. Output ===
for /d %%d in ("bin\Release\*\publish") do echo   %%~fd
for /d %%d in ("bin\Release\*\*\publish") do echo   %%~fd
echo.
pause
exit /b 0

:failed
echo.
echo *** FAILED (exit code %RC%) ***
echo.
pause
exit /b %RC%
