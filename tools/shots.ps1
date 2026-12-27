<#
.SYNOPSIS
    通过 FocusTrace.Preview 和内存演示数据导出中英文界面预览。
.DESCRIPTION
    输出到源码目录下的 artifacts\preview\时间戳。
    无需启动桌面版，不读取使用记录或捕获屏幕。
#>
[CmdletBinding()]
param()
$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'dev.ps1') shots
exit $LASTEXITCODE
