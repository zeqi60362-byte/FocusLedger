<#
.SYNOPSIS
    专注实录 · FocusTrace 开发入口。默认只构建。
.DESCRIPTION
    run 启动 Debug 副本。probe 在终端显示实时窗口标题等信号。
    shots 用内存演示库离线渲染，不截取真实桌面。
    publish 生成独立的 Windows x64 目录，不覆盖已发布的副本。
    clean 使用 SDK 的清理目标，保留各开发副本的本地数据目录。
.EXAMPLE
    .\tools\dev.ps1 test
#>
[CmdletBinding()]
param(
    [ValidateSet('build','test','run','probe','shots','clean','publish','info')]
    [string]$Action = 'build'
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$solution = Join-Path $repo 'FocusLedger.sln'
$app = Join-Path $repo 'src\FocusLedger.App\FocusLedger.App.csproj'
$preview = Join-Path $repo 'tests\FocusTrace.Preview\FocusTrace.Preview.csproj'
$probe = Join-Path $PSScriptRoot 'Probe\Probe.csproj'
if (-not (Test-Path -LiteralPath $solution -PathType Leaf)) { throw '请从专注实录源码的 tools 目录运行脚本。' }

$candidates = @(
    (Join-Path $env:USERPROFILE '.dotnet\dotnet.exe')
    (Join-Path $env:ProgramFiles 'dotnet\dotnet.exe')
    (Get-Command dotnet.exe -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Source -First 1)
)
$dotnet = $null
foreach ($path in $candidates) {
    if ($path -and (Test-Path -LiteralPath $path -PathType Leaf)) {
        $sdks = & $path --list-sdks
        if ($sdks -match '^(?:[89]|[1-9]\d+)\.') { $dotnet = $path; break }
    }
}
if (-not $dotnet) { throw '请先安装 .NET 8 SDK。' }

# 子进程只继承本次命令所需的 SDK 配置，完成后恢复当前终端环境。
$oldRoot = $env:DOTNET_ROOT
$oldTelemetry = $env:DOTNET_CLI_TELEMETRY_OPTOUT
$exitCode = 0
Push-Location -LiteralPath $repo
try {
    $env:DOTNET_ROOT = Split-Path -Parent $dotnet
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    switch ($Action) {
        'info'  { & $dotnet --info }
        'build' { & $dotnet build $solution -c Debug }
        'test'  { & $dotnet test $solution -c Debug --nologo }
        'run'   { & $dotnet run --project $app -c Debug }
        'probe' { & $dotnet run --project $probe -c Release -- 20 2000 }
        'shots' {
            $output = Join-Path $repo ('artifacts\preview\' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))
            & $dotnet run --project $preview -c Release -- $output
            if ($LASTEXITCODE -eq 0) { Write-Host "演示图保存在 $output" }
        }
        'publish' {
            $output = Join-Path $repo 'dist\FocusTrace-win-x64'
            if (Test-Path -LiteralPath $output) {
                $output += '-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff')
            }
            if (Test-Path -LiteralPath $output) { throw '发布目录已存在，请稍后重试。' }
            & $dotnet publish $app -c Release -r win-x64 --self-contained true -p:PublishSingleFile=false -o $output
            if ($LASTEXITCODE -eq 0) { Write-Host "请保留完整目录。启动程序为 $output\FocusTrace.exe" }
        }
        'clean' {
            foreach ($configuration in 'Debug','Release') {
                & $dotnet clean $solution -c $configuration --nologo
                if ($LASTEXITCODE -ne 0) { break }
            }
        }
    }
    $exitCode = $LASTEXITCODE
}
finally {
    $env:DOTNET_ROOT = $oldRoot
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = $oldTelemetry
    Pop-Location
}
exit $exitCode
