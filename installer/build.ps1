param(
    [switch]$SkipAppBuild,
    [string]$Configuration = "Release"
)

$ErrorActionPreference = "Stop"

$root = $PSScriptRoot
$workspace = Split-Path $root -Parent
# 优先用仓库根的便携版 SDK；没有就退回系统 PATH 里的 dotnet。
$dotnet = Join-Path $workspace ".tools\dotnet\dotnet.exe"
if (Test-Path $dotnet) {
    $env:DOTNET_ROOT = Join-Path $workspace ".tools\dotnet"
} else {
    $dotnetCmd = Get-Command dotnet -ErrorAction SilentlyContinue
    if (-not $dotnetCmd) { throw "找不到 dotnet。请安装 .NET 8 SDK，或把便携版 SDK 放到 .tools\dotnet\ 下。" }
    $dotnet = $dotnetCmd.Source
}

$appDist = Join-Path $workspace "eDonkeyEgg\dist\eDonkeyEgg-2.9.1-win-x64"
$outDir = Join-Path $workspace "eDonkeyEgg\dist"
$setupExe = Join-Path $outDir "eDonkeyEgg-2.9.1-Setup.exe"

Write-Host "== 构建电驴蛋安装程序 =="

if (-not $SkipAppBuild) {
    Write-Host "-- 先构建应用程序 --"
    & powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $workspace "eDonkeyEgg\build.ps1")
    if ($LASTEXITCODE -ne 0) { throw "应用程序构建失败" }
}
if (-not (Test-Path (Join-Path $appDist "eDonkeyEgg.exe"))) {
    throw "找不到 $appDist\eDonkeyEgg.exe，请先运行 eDonkeyEgg\build.ps1 或去掉 -SkipAppBuild。"
}

Write-Host "-- 构建卸载程序 --"
$uninstallProj = Join-Path $root "src\Uninstall\Uninstall.csproj"
& $dotnet build $uninstallProj -c $Configuration -p:Platform=x64 -v q --nologo
if ($LASTEXITCODE -ne 0) { throw "卸载程序构建失败" }
$uninstallExe = Join-Path $root "src\Uninstall\bin\x64\$Configuration\net472\Uninstall.exe"
if (-not (Test-Path $uninstallExe)) { throw "找不到 Uninstall.exe：$uninstallExe" }

Write-Host "-- 准备安装载荷 --"
$stage = Join-Path $root "obj\payload"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force $stage | Out-Null
Copy-Item (Join-Path $appDist "*") $stage -Recurse -Force
Copy-Item $uninstallExe (Join-Path $stage "Uninstall.exe") -Force

$payload = Join-Path $root "src\Setup\payload.zip"
if (Test-Path $payload) { Remove-Item $payload -Force }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($stage, $payload, [System.IO.Compression.CompressionLevel]::Optimal, $false)
Write-Host ("   载荷：" + [math]::Round((Get-Item $payload).Length / 1MB, 1) + " MB")

Write-Host "-- 构建安装程序 --"
$setupProj = Join-Path $root "src\Setup\Setup.csproj"
& $dotnet build $setupProj -c $Configuration -p:Platform=x64 -v q --nologo
if ($LASTEXITCODE -ne 0) { throw "安装程序构建失败" }
$setupBuilt = Join-Path $root "src\Setup\bin\x64\$Configuration\net472\eDonkeyEgg-Setup.exe"
if (-not (Test-Path $setupBuilt)) { throw "找不到安装程序：$setupBuilt" }

New-Item -ItemType Directory -Force $outDir | Out-Null
Copy-Item $setupBuilt $setupExe -Force
Remove-Item $payload -Force -ErrorAction SilentlyContinue
Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue

Write-Host ""
Write-Host ("安装程序：" + $setupExe)
Write-Host ("大小：" + [math]::Round((Get-Item $setupExe).Length / 1MB, 1) + " MB")
Write-Host ""
Write-Host "静默安装：eDonkeyEgg-2.9.1-Setup.exe /S"
Write-Host "自定义目录：eDonkeyEgg-2.9.1-Setup.exe /S /D=C:\Program Files\eDonkeyEgg"
Write-Host '静默卸载："C:\Program Files\eDonkeyEgg\Uninstall.exe" /S'
