$ErrorActionPreference='Stop'
$server=Join-Path $PSScriptRoot 'OpenAHU.SharingServer.exe'
$name='OpenAHU Sharing LAN 18443'
$rule=Get-NetFirewallRule -DisplayName $name -ErrorAction SilentlyContinue
if($rule){$rule | Remove-NetFirewallRule}
New-NetFirewallRule -DisplayName $name -Direction Inbound -Action Allow -Program $server -Protocol TCP -LocalPort 18443 -RemoteAddress @('LocalSubnet','172.31.180.148') -Profile Any | Out-Null
Write-Host '已允许本地子网及指定电脑 172.31.180.148 访问 TCP 18443。' -ForegroundColor Green
Read-Host '按回车关闭'
