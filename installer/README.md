# 电驴蛋 安装程序

给 [电驴蛋](../eDonkeyEgg/README.md) 做的一个轻量安装向导：默认安装到 `C:\Program Files\eDonkeyEgg`，创建开始菜单 / 桌面快捷方式，并在“程序和功能”里登记卸载项。

![安装程序](screenshot-setup.png)

## 特性

- **默认装到 Program Files**：需要管理员权限（安装程序带 `requireAdministrator` 清单，启动时由系统提权）。
- **自包含载荷**：安装包内置完整程序（.NET 8 + Windows App SDK 1.7 + eMule 引擎），约 70 MB，不需要联网下载运行时。
- **开机自动启动（可选）**：勾选后给当前用户写一条登录启动项（`HKCU\Software\Microsoft\Windows\CurrentVersion\Run\eDonkeyEgg`），带 `--autostart` 参数，开机后程序直接缩到托盘继续下载，不会弹窗口。重新安装时如果检测到已经开过，会保持勾选；取消勾选或卸载都会删掉这条启动项。
- **只动程序文件**：配置、缓存、任务状态放在 `%LOCALAPPDATA%\eDonkeyEgg`，下载内容放在用户选择的目录；覆盖安装/卸载都不会碰这些内容。
- **卸载项**：自动写入 `HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\eDonkeyEgg`，在“设置 → 应用”和“控制面板 → 程序和功能”里可见。
- **静默安装 / 卸载**：方便脚本部署，支持指定开机自启动。
- **干净卸载**：卸载程序会先结束正在运行的电驴蛋 / 随包 eMule 引擎，再删除快捷方式、开机启动项、注册表项和安装目录（目录在进程退出后由系统删除）。

## 使用

双击 `eDonkeyEgg-2.0-Setup.exe`：

1. 确认安装位置（默认 `C:\Program Files\eDonkeyEgg`，可点「浏览…」更改）。
2. 选择是否创建桌面快捷方式、是否**开机自动启动**、安装完成后是否启动电驴蛋。
3. 点「安装」，等进度条走完即可。

卸载：开始菜单 → 电驴蛋 右键 → 卸载，或“设置 → 应用”里卸载，或直接运行 `C:\Program Files\eDonkeyEgg\Uninstall.exe`。

## 命令行

```powershell
# 静默安装到默认目录
eDonkeyEgg-2.0-Setup.exe /S

# 静默安装并设置开机自动启动
eDonkeyEgg-2.0-Setup.exe /S /autostart

# 静默安装但不创建桌面快捷方式、不自动启动开机项
eDonkeyEgg-2.0-Setup.exe /S /nodesktop /noautostart

# 静默安装到自定义目录（目录里不能有别的文件）
eDonkeyEgg-2.0-Setup.exe /S /D=C:\Program Files\eDonkeyEgg

# 静默安装并启动
eDonkeyEgg-2.0-Setup.exe /S /launch

# 静默卸载（保留配置与下载内容，同时删除开机启动项）
"C:\Program Files\eDonkeyEgg\Uninstall.exe" /S

# 静默卸载并删除配置、缓存和引擎数据
"C:\Program Files\eDonkeyEgg\Uninstall.exe" /S /DELETEDATA
```

安装/卸载过程的日志写在 `%TEMP%\eDonkeyEgg-setup.log`。

## 构建

前提：已构建好应用程序发布目录 `..\eDonkeyEgg\dist\eDonkeyEgg-2.0-win-x64\`。

```powershell
# 在 installer 目录下
powershell -ExecutionPolicy Bypass -File .\build.ps1

# 复用已有的应用发布目录，不重新发布应用
powershell -ExecutionPolicy Bypass -File .\build.ps1 -SkipAppBuild
```

脚本会：

1. 构建 `src\Uninstall`（生成 `Uninstall.exe`）；
2. 把应用发布目录 + `Uninstall.exe` 打成一个 zip 载荷；
3. 构建 `src\Setup`，把载荷作为嵌入资源打进 `eDonkeyEgg-Setup.exe`；
4. 输出到 `..\eDonkeyEgg\dist\eDonkeyEgg-2.0-Setup.exe`。

## 目录结构

```
installer/
  build.ps1              构建脚本
  src/
    Shared/InstallerCore.cs   安装/卸载/快捷方式/注册表/开机启动逻辑
    Setup/                 安装向导（net472 WPF，嵌入载荷）
    Uninstall/             卸载程序（net472 WPF）
  obj/payload/           构建时的临时载荷目录（构建后自动清理）
```
