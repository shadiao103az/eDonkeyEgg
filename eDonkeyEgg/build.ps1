param(
    # 只重新生成 dist 里的源码包（把 installer 的源码一起带上），不做编译。
    [switch]$SourceOnly
)

$ErrorActionPreference = "Stop"

$root = $PSScriptRoot
$workspace = Split-Path $root -Parent
# 优先用仓库根的便携版 SDK；没有就退回系统 PATH 里的 dotnet。
$dotnet = Join-Path $workspace ".tools\dotnet\dotnet.exe"
if (-not (Test-Path $dotnet)) {
    $dotnetCmd = Get-Command dotnet -ErrorAction SilentlyContinue
    if (-not $dotnetCmd) { throw "找不到 dotnet。请安装 .NET 8 SDK，或把便携版 SDK 放到 .tools\dotnet\ 下。" }
    $dotnet = $dotnetCmd.Source
}
$distRoot = Join-Path $root "dist"
$appDir = Join-Path $distRoot "eDonkeyEgg-3.0.0-win-x64"
$zip = Join-Path $distRoot "eDonkeyEgg-3.0.0-win-x64.zip"
$sourceZip = Join-Path $distRoot "eDonkeyEgg-3.0.0-source.zip"

if (-not $SourceOnly) {
    Write-Host "== 发布电驴蛋 eDonkeyEgg =="
    if (Test-Path $appDir) { Remove-Item $appDir -Recurse -Force }
    New-Item -ItemType Directory -Force $distRoot | Out-Null

    & $dotnet publish (Join-Path $root "src\eDonkeyEgg.csproj") `
        -c Release -p:Platform=x64 -r win-x64 --self-contained true `
        -p:WindowsAppSDKSelfContained=true -o $appDir -v q --nologo
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish 失败" }

    # WinUI 的 *.xbf 是编译后的 XAML，publish 不会自动带过去，必须手动拷贝。
    $binDir = Join-Path $root "src\bin\x64\Release\net8.0-windows10.0.19041.0\win-x64"
    Copy-Item (Join-Path $binDir "*.xbf") $appDir -Force

    # csproj 已经把 engine 目录随 publish 输出过去了；只有缺失时才补拷贝，避免出现 engine\engine 嵌套。
    $engineTarget = Join-Path $appDir "engine"
    if (Test-Path (Join-Path $engineTarget "emule.exe")) {
        Write-Host "engine 已随 publish 输出"
    } else {
        New-Item -ItemType Directory -Force $engineTarget | Out-Null
        Copy-Item (Join-Path $root "engine\*") $engineTarget -Recurse -Force
    }
    Copy-Item (Join-Path $root "licenses") (Join-Path $appDir "licenses") -Recurse -Force
    Copy-Item (Join-Path $root "README.md") $appDir
    Get-ChildItem $root -Filter "screenshot-*.png" | Copy-Item -Destination $appDir

    if (Test-Path $zip) { Remove-Item $zip -Force }
    Compress-Archive -Path (Join-Path $appDir "*") -DestinationPath $zip -CompressionLevel Optimal
}

Write-Host ""
Write-Host "-- 打包源码 --"
$stage = Join-Path $root "obj\source"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
$srcRoot = Join-Path $stage "eDonkeyEgg-3.0.0-source"
$appSource = Join-Path $srcRoot "eDonkeyEgg"
New-Item -ItemType Directory -Force $appSource | Out-Null

# 源码包按工作区结构摆放：eDonkeyEgg\ 与 installer\ 并列，
# installer 里的相对路径（..\..\..\eDonkeyEgg\src\app.ico）刚好还能用。
Copy-Item (Join-Path $root "src") (Join-Path $appSource "src") -Recurse -Force
Copy-Item (Join-Path $root "engine") (Join-Path $appSource "engine") -Recurse -Force
Copy-Item (Join-Path $root "licenses") (Join-Path $appSource "licenses") -Recurse -Force
Copy-Item (Join-Path $root "testdata") (Join-Path $appSource "testdata") -Recurse -Force -ErrorAction SilentlyContinue
Copy-Item (Join-Path $root "tools") (Join-Path $appSource "tools") -Recurse -Force -ErrorAction SilentlyContinue
Copy-Item (Join-Path $root "build.ps1") $appSource
Copy-Item (Join-Path $root "README.md") $appSource

$installerRoot = Join-Path $workspace "installer"
if (Test-Path $installerRoot) {
    $installerSource = Join-Path $srcRoot "installer"
    New-Item -ItemType Directory -Force $installerSource | Out-Null
    Copy-Item (Join-Path $installerRoot "src") (Join-Path $installerSource "src") -Recurse -Force
    Copy-Item (Join-Path $installerRoot "build.ps1") $installerSource
    Copy-Item (Join-Path $installerRoot "README.md") $installerSource -ErrorAction SilentlyContinue
    if (Test-Path (Join-Path $installerRoot "screenshot-setup.png")) {
        Copy-Item (Join-Path $installerRoot "screenshot-*.png") $installerSource
    }
}

# 源码包里不要编译产物和本机调试截图。
Get-ChildItem $srcRoot -Recurse -Directory -Include bin, obj, dist | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
Get-ChildItem $srcRoot -Recurse -File -Include *.png |
    Where-Object { $_.FullName -notmatch '\\Assets\\' -and $_.FullName -notmatch '\\installer\\' } |
    Remove-Item -Force -ErrorAction SilentlyContinue

if (Test-Path $sourceZip) { Remove-Item $sourceZip -Force }
Compress-Archive -Path (Join-Path $srcRoot "*") -DestinationPath $sourceZip -CompressionLevel Optimal
Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue

Write-Host ""
if (-not $SourceOnly) {
    Write-Host ("发布目录：" + $appDir)
    Write-Host ("压缩包：" + $zip)
}
Write-Host ("源码包：" + $sourceZip + "  " + [math]::Round((Get-Item $sourceZip).Length / 1MB, 1) + " MB")
if (-not $SourceOnly) {
    Get-ChildItem $appDir -File | Where-Object { $_.Name -like "eDonkeyEgg*" } | Select-Object Name, Length | Format-Table -AutoSize | Out-String | Write-Host
}
