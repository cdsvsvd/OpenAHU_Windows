$ErrorActionPreference = 'Stop'
$folder = Split-Path -Parent $MyInvocation.MyCommand.Path
$src = Join-Path $folder '源码'
$run = Join-Path $folder '软件'
New-Item -ItemType Directory -Path $run -Force | Out-Null
$tmp = Join-Path $folder '.build_tmp'
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw '没有找到.NET SDK。重新编译需要.NET 10 SDK，直接运行已有EXE不需要。'
}
$version = (& dotnet --version)
Write-Host "检测到.NET SDK: $version"
if ([int]($version.Split('.')[0]) -lt 10) { throw '重新编译需要.NET 10 SDK或更高版本。' }
if (Test-Path $tmp) { Remove-Item $tmp -Recurse -Force }
New-Item -ItemType Directory -Path $tmp -Force | Out-Null
$flags = @('-c','Release','-r','win-x64','--self-contained','true',
           '-p:PublishSingleFile=true','-p:PublishTrimmed=false',
           '-p:EnableCompressionInSingleFile=true','-p:DebugType=None','-p:DebugSymbols=false',
           '-p:InvariantGlobalization=false',
           '-p:IncludeNativeLibrariesForSelfExtract=true')
try {
    $desktop = Join-Path $src 'src/OpenAHU.Desktop/OpenAHU.Desktop.csproj'
    $api = Join-Path $src 'src/OpenAHU.Api/OpenAHU.Api.csproj'
    & dotnet publish $desktop @flags '-o' (Join-Path $tmp 'desktop')
    if ($LASTEXITCODE -ne 0) { throw '桌面程序编译失败。' }
    & dotnet publish $api @flags '-o' (Join-Path $tmp 'api')
    if ($LASTEXITCODE -ne 0) { throw '后端程序编译失败。' }
    foreach ($entry in @(@('desktop','OpenAHU.Desktop.exe'),@('api','OpenAHU.Api.exe'))) {
        $from = Join-Path (Join-Path $tmp $entry[0]) $entry[1]
        if (-not (Test-Path $from)) { throw "找不到编译产物: $from" }
        Copy-Item -LiteralPath $from -Destination (Join-Path $run $entry[1]) -Force
    }
    Write-Host '重新编译成功，EXE已更新至 软件 文件夹。' -ForegroundColor Green
} finally {
    if (Test-Path $tmp) { Remove-Item $tmp -Recurse -Force }
}
