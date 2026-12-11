# 电驴蛋 eDonkeyEgg

把 eD2k、BT 种子和磁力链接收进一个窗口的 Windows 下载工具。界面用 WinUI 3（Windows App SDK）重写，Fluent 风格，窗口背景是云母（Windows 11）/ 亚克力（Windows 10）材质，标题栏也是自绘的 WinUI 3 标题栏，浅色 / 深色都支持，主窗口默认只有一个弹窗大小。

![启动界面](screenshot-empty.png)

![深色模式](screenshot-dark.png)

## 功能

- **一条输入框通吃**：`magnet:?xt=...`、`ed2k://|file|...`、40 位 info hash 直接粘贴添加；`.torrent` 可点「种子」选择、拖进窗口，或用命令行/“打开方式”打开。
- **WinUI 3 自绘标题栏**：图标和名称由应用自己画，右侧的最小化 / 最大化 / 关闭按钮仍由系统绘制，配色跟着深浅色走，拖动、双击最大化、右键窗口菜单都照常可用。
- **云母 / 亚克力窗口背景**：Windows 11 上用 Mica（云母），Windows 10 或系统不支持时自动退到 Acrylic（亚克力）；下拉菜单同样是亚克力材质，能透出一点后面的内容。
- **深色模式**：设置里可选 浅色 / 深色 / 跟随系统，切换即时生效；“跟随系统”会盯着系统的应用主题，系统一变界面跟着变。
- **统一任务列表**：BT、磁力、eD2k 三种任务在同一列表里显示进度、速度、来源与状态（`BT / 磁力 / eD2k` 小标签）。
- **新建 / 暂停 / 取消**：图标按钮操作；暂停可随时继续；取消只移除任务，已下载的数据保留。
- **不做吸血**：BT 上传槽常开（20 个）、上下行限速 0、完成后继续做种；eD2k 引擎上传不限速，完成后继续共享；界面里没有“关闭上传”的开关。
- **完成后计算 SHA1 + MD5**：多文件任务可以选「整体」或单个文件，哈希可一键复制；eD2k 任务额外计算 MD4 并与原始链接中的哈希比对。
- **下载历史**：完成的任务自动进「历史记录」，能看到原始链接、保存位置和 SHA1 / MD5 / MD4；右键菜单提供**复制下载链接、重新下载、打开文件所在的位置、详细信息**。
- **剪切板监听 + 主窗口置顶**：复制了 `magnet:` 或 `ed2k://` 链接后，程序会先把整个主窗口提到前台，再弹窗问要不要下载（可在设置里关掉）。
- **先问下载目录**：从输入框添加链接、以及在剪切板提醒弹窗里，都会先问下载到哪个文件夹，默认是系统的 Downloads，点「更改…」可以换；选好的目录会记住，界面上「保存到」跟着更新。
- **下载完成系统通知**：任务下载完成后从托盘弹出气泡通知，Windows 10 和 Windows 11 上效果一致，点一下气泡就打开主界面；设置页里有「发送一条测试通知」可以自查。
- **后台运行**：关闭主窗口时可以选「后台运行」留在托盘继续下载，也可以选「关闭程序」；弹窗里有「记住我的选择」，设置里也能改默认行为。开机自启时同样直接待在托盘，不会闪出一个窗口。
- **托盘菜单**：右键托盘图标可选「打开主界面 / 退出程序」；退出时如果有没下完的任务，会问「继续下载（留在后台）」还是「暂停并退出」。
- **菜单**：顶部菜单栏是 文件 / 视图 / **设置** / **关于** / 帮助 —— 设置和关于直接是顶级菜单项，点一下就打开对应页面，不用再绕进“视图”。
- **每个页面都有返回箭头**：历史记录、设置、关于页的左上角都有「‹」按钮，一键回到主界面。
- **关闭透明效果**：设置里可以关掉窗口的云母 / 亚克力材质，改用纯色背景（菜单也跟着变纯色）；系统在“个性化 → 颜色”里关掉透明效果时，程序也会自动切纯色。
- **关于页**：软件名、版本号、GitHub 仓库链接（点一下用浏览器打开），以及本 README 的说明文字和制作署名。

![三个协议混排的任务列表](screenshot-tasks.png)

![下载历史](screenshot-history.png)

![历史记录 · 右键菜单](screenshot-contextmenu.png)

![下载详情与校验信息](screenshot-detail.png)

![剪切板里的下载链接（会先置顶主窗口、再问存到哪）](screenshot-clipboard.png)

![从输入框加链接时先问下载目录](screenshot-adddialog.png)

![设置](screenshot-settings.png)

![深色模式下的设置](screenshot-dark-settings.png)

![后台运行确认](screenshot-close.png)

![关于](screenshot-about.png)

## 下载速度

这一版针对 MiniGet 上“下载慢”的几个真实原因做了调整，BT 引擎（MonoTorrent）和 eD2k 引擎（eMule）共用同一套改进：

- **磁力链自动补公共 tracker**：磁力链经常只带一个、甚至完全不带 tracker，以前只能靠 DHT 慢慢找 peer，极端情况下会一直停在“获取元数据…”。现在添加磁力任务（包括重启后恢复的任务）会自动合并一份公共 tracker 列表，拿元数据和找 peer 明显更快。私有种子不会补。
- **连接数上调**：引擎总连接 120 → 220，半开连接 16 → 60，单任务连接 80 → 120；握手超时 20s → 12s，不响应的 peer 会被更快换掉。
- **上传槽 12 → 20**：多做上传换排队位置，同时也是“不吸血”的一部分。
- **DHT 节点缓存**：退出时把 DHT 路由表保存到 `dht_nodes.bin`，下次启动直接加载，不必每次重新从 `router.bittorrent.com` 引导；DHT 就绪后会给已在下载的任务补发一次 announce。
- **Have 抑制**：只把 Have 发给还没有该分片的 peer，大种子多连接时消息开销更小。
- **eD2k 找源/连接放宽**：`MaxSourcesPerFile=500`、`MaxConnectionsPerFiveSeconds=40`、`MaxHalfConnections=100`，上传下载都不限速。
- **Windows App SDK 1.7**：修掉了 1.6 上偶发的启动堆损坏（0xc0000374）崩溃，长路径下也不再随机闪退。

## 系统要求

- Windows 10 1809（build 17763）及以上，x64。
- 发布包为**自包含**部署（.NET 8 + Windows App SDK 1.7 运行时都在包内），不需要另外安装 .NET 或 Windows App Runtime。
- 不支持 Windows 7 / 8.1（WinUI 3 的最低要求）。

## 使用

**安装版（推荐）**：双击 `eDonkeyEgg-3.0.0-Setup.exe`，按向导安装到 `C:\Program Files\eDonkeyEgg`，自动创建开始菜单 / 桌面快捷方式，并在“程序和功能”里登记卸载项（需要管理员权限）。安装向导里的「开机自动启动」会给当前用户写入登录启动项，开机后程序直接待在托盘里继续下载，不会弹出主窗口。

```powershell
# 静默安装
eDonkeyEgg-3.0.0-Setup.exe /S

# 静默安装并设置开机自启动
eDonkeyEgg-3.0.0-Setup.exe /S /autostart
```

卸载：设置 → 应用 → 电驴蛋 eDonkeyEgg，或运行安装目录下的 `Uninstall.exe`。卸载不会删除配置和已下载的文件。

**绿色版**：解压 `eDonkeyEgg-3.0.0-win-x64.zip`，直接运行 `eDonkeyEgg.exe`。

1. 首次运行 Windows 会弹防火墙放行提示，建议允许（BT/eD2k 的连接质量更好）。
2. 粘贴磁力链或 eD2k 链接后点「添加」，也可以把 `.torrent` 拖进窗口。

## 快捷键与操作

| 操作 | 说明 |
| --- | --- |
| 输入框回车 | 添加链接 |
| 关闭窗口 | 按设置：每次询问 / 后台运行 / 退出程序 |
| 托盘左键 | 打开主界面 |
| 托盘右键 | 打开主界面 / 退出程序 |
| 历史记录右键 | 复制链接 / 重新下载 / 打开位置 / 详细信息 |

## 构建

需要 .NET 8 SDK（或本仓库 `.tools\dotnet` 下的捆绑 SDK）：

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

脚本会执行 `dotnet publish`（win-x64、自包含），把引擎、许可和截图一起放进
`dist\eDonkeyEgg-3.0.0-win-x64\`，并打包成同名 zip，最后生成源码包 `eDonkeyEgg-3.0.0-source.zip`。

安装程序单独在 `installer\` 下构建（会复用上面的发布目录）：

```powershell
cd ..\installer
powershell -ExecutionPolicy Bypass -File .\build.ps1 -SkipAppBuild
```

开发运行需要设置 `DOTNET_ROOT` 指向 SDK（本机没有全局 dotnet 时）：

```powershell
$env:DOTNET_ROOT = "..\.tools\dotnet"
dotnet build src\eDonkeyEgg.csproj -c Release -p:Platform=x64
```

`tools\dev-run.ps1` 会构建并在本地启动程序，`tools\uitest.ps1` / `tools\click-rel.ps1` 用来截图和点击，方便自查界面。

## 目录结构

```
eDonkeyEgg/
  src/             WinUI 3 应用（Core/ 是与 UI 无关的下载引擎层）
  engine/          随包的 eMule 0.50a 引擎
  licenses/        MonoTorrent / ReusableTasks / eMule 许可
  tools/           开发与自测脚本
  build.ps1        发布脚本
```

`src\Core` 里的 `TorrentService`、`Ed2k\Ed2kService` 负责两套引擎，`HistoryService` 负责下载历史，
`AppSettings` 保存关闭行为与剪切板开关；界面侧的 `TrayIcon` 用 Win32 `Shell_NotifyIcon` 实现托盘，
`SingleInstance` 让第二次启动把参数（比如再拖一个种子）交给已经运行的实例。

## 数据目录

| 用途 | 位置 |
| --- | --- |
| 默认下载目录 | `%USERPROFILE%\Downloads\eDonkeyEgg` |
| 配置 / 日志 / 种子缓存 / 任务状态 | `%LOCALAPPDATA%\eDonkeyEgg` |
| 偏好设置（关闭行为、剪切板） | `%LOCALAPPDATA%\eDonkeyEgg\prefs.xml` |
| 下载历史 | `%LOCALAPPDATA%\eDonkeyEgg\history.xml` |
| eD2k 引擎与临时文件 | `%LOCALAPPDATA%\eDonkeyEgg\ed2k` |

## 已知限制

- eD2k 冷门文件仍然很慢：速度取决于源的多少和排队位置，和 eMule 本体的表现一致。
- 运行中修改保存目录只对新任务生效；eD2k 引擎下次启动才使用新目录（界面会提示）。
- 首次运行必须放行防火墙，否则磁力拿 peers / eD2k 连接会明显变慢。
- 电驴蛋和 MiniGet 都随包启动 eMule 引擎且使用同一组本地端口，两个程序不要同时运行 eD2k 任务。
- 托盘图标是 Win32 原生菜单，外观跟着系统主题走，不是 Fluent 风格。
- 云母（Mica）需要 Windows 11；Windows 10 上窗口背景是亚克力，观感略有差别。
- 下载完成通知统一用托盘气泡呈现，Windows 10 和 Windows 11 的观感一致，不会进入通知中心。

## 制作

本软件由 B 站 UP 主 **沙雕幺零三**（UID:1014355041）和 **BSOD-Winme**（UID:1175873768）使用 DeepSeek Harness 制作。

## 许可

- 本程序使用 [MonoTorrent](https://github.com/alanmcgovern/monotorrent)（MIT）与 [ReusableTasks](https://github.com/alanmcgovern/ReusableTasks)（MIT）。
- eD2k 引擎使用随包的 eMule 0.50a，遵循 GPLv2；相关许可见 `licenses/`。
