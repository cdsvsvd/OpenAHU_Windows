@echo off
setlocal
set "OPENAHU_SERVER_DIR=%~dp0"
if "%~1"=="--check" goto check
"%SystemRoot%\System32\WindowsPowerShell\v1.0\powershell.exe" -NoProfile -Command "$ErrorActionPreference='Stop'; Start-Transcript -Path (Join-Path $env:OPENAHU_SERVER_DIR 'firewall-result.log') -Force; try { $principal=New-Object Security.Principal.WindowsPrincipal([Security.Principal.WindowsIdentity]::GetCurrent()); if(-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)){throw 'Right-click this CMD and select Run as administrator.'}; $exe=Join-Path $env:OPENAHU_SERVER_DIR 'OpenAHU.SharingServer.exe'; if(-not(Test-Path -LiteralPath $exe)){throw 'Server executable not found.'}; $name='OpenAHU Sharing LAN 18443'; if(-not(Get-NetFirewallRule -DisplayName $name -ErrorAction SilentlyContinue)){New-NetFirewallRule -DisplayName $name -Direction Inbound -Action Allow -Program $exe -Protocol TCP -LocalPort 18443 -RemoteAddress @('LocalSubnet','172.31.180.148') -Profile Any | Out-Null}; Write-Host 'SUCCESS: LAN TCP 18443 is allowed.' -ForegroundColor Green } catch {Write-Host $_.Exception.Message -ForegroundColor Red; exit 1} finally {Stop-Transcript}"
pause
exit /b
:check
echo CHECK_OK
exit /b
