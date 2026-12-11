# 电驴蛋 eDonkeyEgg

把 **eD2k、BT 种子和磁力链接** 收进一个窗口的 Windows 下载工具。界面用 WinUI 3（Windows App SDK 1.7）重写，Windows 11 上是云母（Mica）背景，Windows 10 上自动使用亚克力（Acrylic），浅色 / 深色都支持。

![启动界面](eDonkeyEgg/screenshot-empty.png)

> 当前源码版本：**3.0.0**（Windows 10 1809+ / x64，自包含发布）

## 功能概览

- 一条输入框通吃 `magnet:?xt=...`、`ed2k://|file|...` 和 40 位 info hash，也可以拖入 `.torrent`
- BT（MonoTorrent）与 eD2k（内置 eMule 0.50a 引擎）任务统一列表、统一操作
- 完成后计算 SHA1 / MD5，eD2k 任务额外计算 MD4 并与链接中的哈希比对
- 下载历史、托盘后台运行、剪贴板监听、完成通知
- 不做吸血客户端：上传槽常开，完成后继续做种 / 共享

完整说明见 **[eDonkeyEgg/README.md](eDonkeyEgg/README.md)**，安装程序见 **[installer/README.md](installer/README.md)**。

## 目录结构

```
eDonkeyEgg/
  src/          WinUI 3 应用（Core/ 为与界面无关的下载引擎层）
  engine/       随包的 eMule 0.50a 引擎
  licenses/     MonoTorrent / ReusableTasks / eMule 许可
  tools/        开发与自测脚本
  build.ps1     发布脚本
  README.md     功能、使用与构建说明
installer/
  src/          安装 / 卸载程序（WPF, .NET Framework 4.7.2）
  build.ps1     安装包构建脚本
  README.md     安装器说明
```

## 构建

需要 .NET 8 SDK。未全局安装时，可把便携版 SDK 放到仓库根的 `.tools\dotnet\`，构建脚本会自动使用。

构建应用并打包（输出到 `eDonkeyEgg\dist\`）：

```powershell
cd eDonkeyEgg
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

只重新生成源码包：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1 -SourceOnly
```

构建安装程序（复用上一步的发布目录）：

```powershell
cd ..\installer
powershell -ExecutionPolicy Bypass -File .\build.ps1 -SkipAppBuild
```

## 运行环境

- Windows 10 1809（build 17763）及以上，x64
- 发布包为自包含部署，无需另外安装 .NET 或 Windows App Runtime
- 不支持 Windows 7 / 8.1（WinUI 3 的最低要求）

## 许可

- 本程序使用 [MonoTorrent](https://github.com/alanmcgovern/monotorrent)（MIT）与 [ReusableTasks](https://github.com/alanmcgovern/ReusableTasks)（MIT）
- eD2k 引擎为随包的 eMule 0.50a，遵循 GPLv2；相关内容见 `eDonkeyEgg/licenses/`

## 制作

本软件由 B 站 UP 主 **沙雕幺零三**（UID:1014355041）和 **BSOD-Winme**（UID:1175873768）使用 DeepSeek Harness 制作。
