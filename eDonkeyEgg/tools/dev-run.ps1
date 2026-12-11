# 开发用：停掉正在运行的实例 → 构建 → 启动 → 截图。
# 用法：
#   powershell -ExecutionPolicy Bypass -File tools\dev-run.ps1 -shot shot-1.png
#   powershell -ExecutionPolicy Bypass -File tools\dev-run.ps1 -SkipBuild -SkipRun
param(
    [string]$shot = "",
    [switch]$SkipBuild,
    [switch]$SkipRun,
    [int]$wait = 8
)

$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
$ws = Split-Path $root -Parent
$env:DOTNET_ROOT = Join-Path $ws ".tools\dotnet"
$dotnet = Join-Path $env:DOTNET_ROOT "dotnet.exe"
$exe = Join-Path $root "src\bin\x64\Release\net8.0-windows10.0.19041.0\win-x64\eDonkeyEgg.exe"

function Stop-App {
    Get-Process eDonkeyEgg -ErrorAction SilentlyContinue | ForEach-Object {
        try { $_.Kill(); $_.WaitForExit(4000) } catch { }
    }
    Get-Process emule -ErrorAction SilentlyContinue | ForEach-Object {
        try {
            $path = $_.MainModule.FileName
            if ($path -and $path.IndexOf("eDonkeyEgg", [StringComparison]::OrdinalIgnoreCase) -ge 0) {
                $_.Kill(); $_.WaitForExit(3000)
            }
        } catch { }
    }
    Start-Sleep -Milliseconds 600
}

Stop-App

if (-not $SkipBuild) {
    & $dotnet build (Join-Path $root "src\eDonkeyEgg.csproj") -c Release -p:Platform=x64 -v q --nologo
    if ($LASTEXITCODE -ne 0) { throw "构建失败" }
}

if ($SkipRun) { return }

Start-Process -FilePath $exe
Start-Sleep -Seconds $wait

if ($shot) {
    $out = Join-Path $root $shot
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $root "tools\uitest.ps1") -action shot -arg $out
}
