@echo off
chcp 65001 >nul
setlocal enabledelayedexpansion

rem ============================================================
rem  一键把服务端 ExcelConfig 配置整体同步到客户端
rem  源  ：本脚本所在目录\ExcelConfig（服务端配置，全量复制）
rem  目标：客户端 Mir2Res\MyRes\ExcelConfig
rem  不做备份（用版本库回退）
rem ============================================================

rem 解析源/目标为绝对路径（消除 ..\ 便于阅读）；!CD! 延迟展开，必须分多行
pushd "%~dp0ExcelConfig"
set "SRC=!CD!\"
popd
pushd "%~dp0..\Mir2Res\MyRes\ExcelConfig"
set "DST=!CD!\"
popd

if not defined SRC (
    echo [错误] 找不到服务端配置目录：%~dp0ExcelConfig
    pause
    exit /b 1
)
if not defined DST (
    echo [错误] 找不到客户端配置目录：%~dp0..\Mir2Res\MyRes\ExcelConfig
    pause
    exit /b 1
)

echo.
echo 原路径：%SRC%
echo 目标路径：%DST%
echo.
echo 正在覆盖配置（以下为实际复制的文件）：
xcopy "%SRC%*.*" "%DST%" /E /I /Y
if errorlevel 1 (
    echo [错误] 拷贝失败。
    pause
    exit /b 1
)

echo.
echo 全部完成。请重新构建/部署客户端资源后生效。
echo.
pause
