<#
.SYNOPSIS
    仅打包专注实录的源码、工程、测试与内置资源。
.DESCRIPTION
    在源码树的 artifacts\backup 生成独立 ZIP。不会读取版本历史、设置、
    使用记录、截图或本地音乐。新增源代码文件时请同步更新 backup-files.txt。
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$manifest = Join-Path $PSScriptRoot 'backup-files.txt'
$files = @(Get-Content -LiteralPath $manifest -Encoding UTF8)

# 按清单逐个核对路径，不递归收集临时文件或沿目录链接读取其他位置。
foreach ($relative in $files) {
    if ($relative -notmatch '^(?:FocusLedger\.sln|LICENSE|(?:src|tests|tools)\\[\w.\\-]+\.(?:cs|xaml|csproj|ps1)|tools\\backup-files\.txt|src\\FocusLedger\.App\\Assets\\app\.ico)$' -or
        $relative -match '(^|\\)(?:\.{1,2}|bin|obj|本地数据|artifacts|dist)(?:\\|$)') {
        throw "不支持的备份条目 $relative"
    }
    $path = $repo
    foreach ($component in $relative.Split('\')) {
        $path = Join-Path $path $component
        $item = Get-Item -LiteralPath $path -Force
        if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "跳过外部链接 $relative，请核对清单。" }
    }
    if ($item.PSIsContainer) { throw "清单应仅包含文件 $relative" }
}

Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
$local = $repo
foreach ($dir in 'artifacts','backup') {
    $local = Join-Path $local $dir
    if (-not (Test-Path -LiteralPath $local)) { [void][IO.Directory]::CreateDirectory($local) }
    if ((Get-Item -LiteralPath $local -Force).Attributes -band [IO.FileAttributes]::ReparsePoint) {
        throw '备份目录不能是链接。'
    }
}
$output = Join-Path $local ('FocusTrace-source-' + (Get-Date -Format 'yyyyMMdd-HHmmss-fff') + '.zip')
$zip = [IO.Compression.ZipFile]::Open($output, [IO.Compression.ZipArchiveMode]::Create)
try {
    foreach ($relative in $files) {
        $path = Join-Path $repo $relative
        [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $path, $relative.Replace('\','/'))
    }
}
finally { $zip.Dispose() }

Write-Host "已保存 $($files.Count) 个项目文件到 $output"
Write-Host ('SHA-256  ' + (Get-FileHash -LiteralPath $output -Algorithm SHA256).Hash)
