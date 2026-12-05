@echo off
chcp 65001 >nul
cd /d "%~dp0"
powershell.exe -NoProfile -ExecutionPolicy Bypass -File "%~dp0数据库设置.ps1" -Mode SQLite
if errorlevel 1 pause
