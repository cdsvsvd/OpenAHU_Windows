param([ValidateSet('SQLite','SqlServer')][string]$Mode = 'SQLite')
$ErrorActionPreference = 'Stop'
$folder = Split-Path -Parent $MyInvocation.MyCommand.Path
$config = Join-Path $folder 'appsettings.json'
Write-Host '请先关闭OpenAHU桌面软件，再修改数据库配置。'
if ($Mode -eq 'SqlServer') {
    $server = (Read-Host '请输入SSMS连接的SQL Server实例名（例：localhost 或 .\SQLEXPRESS）').Trim()
    if ([string]::IsNullOrWhiteSpace($server)) { throw '实例名不能为空。' }
    if ($server.Contains(';') -or $server.Contains('"') -or $server.Contains("`r") -or $server.Contains("`n")) {
        throw '实例名中含有非法字符。'
    }
    $settings = @{ OpenAHU = @{
        DatabaseProvider = 'SqlServer'
        SqlServerConnectionString = "Server=$server;Database=OpenAHU_CampusDemo;Integrated Security=True;Encrypt=True;TrustServerCertificate=True;"
    } }
    Write-Host '请确认已先在SSMS执行 ..\数据库\建库.sql，并给当前Windows账户授权。'
    Write-Host '证书信任选项仅用于本机开发演示，不应直接用于正式环境。'
} else {
    $settings = @{ OpenAHU = @{ DatabaseProvider = 'Sqlite' } }
}
if (Test-Path $config) {
    try {
        $existing = Get-Content -LiteralPath $config -Raw -Encoding UTF8 | ConvertFrom-Json
        if (-not $existing.OpenAHU) { throw '缺少OpenAHU设置节。' }
        Copy-Item -LiteralPath $config -Destination ($config+'.bak') -Force
    } catch { throw '原数据库配置无效，已停止修改以防覆盖。' }
}
$json = $settings | ConvertTo-Json -Depth 5
[System.IO.File]::WriteAllText($config,$json,[System.Text.UTF8Encoding]::new($false))
Write-Host "配置已切换为：$Mode"
Write-Host '现在可返回上一级目录运行 启动软件.cmd。'
