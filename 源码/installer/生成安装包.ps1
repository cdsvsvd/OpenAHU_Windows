param([string]$Compiler='')
$ErrorActionPreference='Stop'
$project=Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
if(-not $Compiler){$command=Get-Command ISCC.exe -ErrorAction SilentlyContinue;if($command){$Compiler=$command.Source}}
if(-not $Compiler -or -not (Test-Path -LiteralPath $Compiler)){throw '请安装 Inno Setup 7，并通过 -Compiler 指定 ISCC.exe 路径。'}
$build=Join-Path $project '.build_tmp\installer'
$payload=Join-Path $build 'payload'
New-Item -ItemType Directory -Path $payload -Force | Out-Null
foreach($name in @('OpenAHU.Desktop.exe','OpenAHU.Api.exe')){Copy-Item -LiteralPath (Join-Path $project ('软件\'+$name)) -Destination (Join-Path $payload $name) -Force}
Copy-Item -LiteralPath (Join-Path $project '源码\src\OpenAHU.Desktop\Assets\openahu-app.ico') -Destination (Join-Path $payload 'OpenAHU.ico') -Force
Copy-Item -LiteralPath (Join-Path $project '源码\deploy\appsettings.sqlserver.example.json') -Destination (Join-Path $payload 'appsettings.json') -Force
Copy-Item -LiteralPath (Join-Path $project '软件\SQLServer测试说明.txt') -Destination $payload -Force
Copy-Item -LiteralPath (Join-Path $project '软件\测试记录.txt') -Destination $payload -Force
Copy-Item -LiteralPath (Join-Path $project '源码\sqlserver\01_Create_CampusDemo.sql') -Destination (Join-Path $payload '建库.sql') -Force
$sharingConfig=Join-Path $project '软件\sharing-server.json'
if(-not(Test-Path -LiteralPath $sharingConfig)){throw '缺少共享服务器配置，请从服务器复制 sharing-server.json。'}
Copy-Item -LiteralPath $sharingConfig -Destination (Join-Path $payload 'sharing-server.json') -Force
$bootstrapper=Join-Path $build 'MicrosoftEdgeWebview2Setup.exe'
if(-not (Test-Path -LiteralPath $bootstrapper)){Invoke-WebRequest -Uri 'https://go.microsoft.com/fwlink/p/?LinkId=2124703' -OutFile $bootstrapper}
$signature=Get-AuthenticodeSignature -LiteralPath $bootstrapper
if($signature.Status -ne 'Valid' -or $signature.SignerCertificate.Subject -notlike '*Microsoft Corporation*'){throw 'WebView2 安装器签名校验失败。'}
$setupOutput=Join-Path $build 'output'
New-Item -ItemType Directory -Path $setupOutput -Force | Out-Null
& $Compiler ('/DPayload='+$payload) ('/DBootstrapper='+$bootstrapper) ('/DWizardImages='+$PSScriptRoot) ('/O'+$setupOutput) '/FOpenAHU-Setup' (Join-Path $PSScriptRoot 'OpenAHU.iss')
if($LASTEXITCODE -ne 0){throw '安装包生成失败。'}
Copy-Item -LiteralPath (Join-Path $setupOutput 'OpenAHU-Setup.exe') -Destination (Join-Path $project '安大通-安装包.exe') -Force
Write-Host '已生成：安大通-安装包.exe'
