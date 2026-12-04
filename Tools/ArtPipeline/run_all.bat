@echo off
chcp 65001 >nul
cd /d "%~dp0"

set PY=C:\Users\congy\Desktop\ComfyUI-aki-v3.2\ComfyUI-aki-v3.2\python\python.exe

if not exist "%PY%" (
    echo [x] 找不到 ComfyUI 自带的 python: %PY%
    echo     改一下本文件里的 PY 变量再跑。
    pause
    exit /b 1
)

echo ========================================
echo  1/3  扫描 .asset 生成表格
echo ========================================
"%PY%" build_manifest.py --force
if errorlevel 1 goto :fail

echo.
echo ========================================
echo  2/3  批量出图（参数透传给 comfy_batch.py）
echo ========================================
"%PY%" comfy_batch.py %*
if errorlevel 1 goto :fail

echo.
echo ========================================
echo  3/3  去背 + 输出到 Unity
echo ========================================
"%PY%" postprocess.py --out "..\..\Assets\Art\Generated" --contact-sheet
if errorlevel 1 goto :fail

echo.
echo [OK] 全部完成。去 Unity 点 Campus/美术/① 设置导入格式并绑定贴图
pause
exit /b 0

:fail
echo.
echo [x] 中途出错，看上面的日志。
pause
exit /b 1
