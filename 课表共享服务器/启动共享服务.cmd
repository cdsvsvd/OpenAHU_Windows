@echo off
setlocal
cd /d "%~dp0"
OpenAHU.SharingServer.exe --AdvertiseHost 172.31.115.69 --Port 18443
pause
