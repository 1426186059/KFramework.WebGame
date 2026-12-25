@echo off
chcp 65001 >nul
REM Generic AOT publish WITH client logging enabled (debug player).
REM Keep this file ASCII-only: cmd desyncs its read offset after chcp, and non-ASCII
REM bytes in REM/echo lines then get executed as commands. Chinese build output from
REM dotnet still renders correctly because of the 65001 code page above.
REM
REM Portable: cd to this script's folder and auto-detect the single *.csproj next to it.
REM Extra arguments passed to this script are forwarded to dotnet publish.
REM
REM Why a separate script:
REM   PrintTool.Log / LogError / Assert are annotated
REM     [Conditional(MacroConst.DEBUG)] [Conditional(MacroConst.PrintLog)]
REM   (MacroConst.DEBUG = "DEBUG", MacroConst.PrintLog = "PrintLog").
REM   A plain Release publish defines neither, so the compiler drops every client
REM   PrintTool call. Passing -p:DefineConstants=PrintLog defines only the dedicated
REM   log macro for this build, keeping all client logs in the published player
REM   without turning on DEBUG-only code paths.
REM
REM Output: bin\Release\publish-log (kept separate so it never overwrites the clean
REM         build produced by publish-aot.bat).
REM
REM AOT switches: PublishTrimmed / TrimMode=link / RunAOTCompilation.

setlocal
cd /d "%~dp0"

set "CSPROJ="
set "PROJCOUNT=0"
for %%f in ("*.csproj") do (
    set "CSPROJ=%%~nxf"
    set /a PROJCOUNT+=1
)

if "%PROJCOUNT%"=="0" (
    echo [ERROR] no .csproj found in %~dp0
    pause
    exit /b 1
)
if not "%PROJCOUNT%"=="1" (
    echo [ERROR] expected exactly one .csproj in %~dp0, found %PROJCOUNT%:
    for %%f in ("*.csproj") do echo   %%~nxf
    pause
    exit /b 1
)

echo.
echo === Publish AOT WITH LOGS : %CSPROJ%  (Release, DefineConstants=PrintLog) ===
echo.

dotnet publish "%CSPROJ%" -c Release -o "bin\Release\publish-log" -p:PublishTrimmed=true -p:TrimMode=link -p:RunAOTCompilation=true -p:DefineConstants=PrintLog %*
set "RC=%errorlevel%"

if not "%RC%"=="0" goto :failed

echo.
echo === Done. Output ===
echo   %~dp0bin\Release\publish-log
echo.
pause
exit /b 0

:failed
echo.
echo *** FAILED (exit code %RC%) ***
echo.
pause
exit /b %RC%
