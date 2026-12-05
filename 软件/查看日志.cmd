@echo off
chcp 65001 >nul
cd /d "%~dp0"
echo 请先关闭桌面软件，再运行本诊断工具。
if not exist "OpenAHU.Api.exe" (
  echo [错误] 缺少 OpenAHU.Api.exe。
  pause
  exit /b 1
)
"%~dp0OpenAHU.Api.exe"
pause
