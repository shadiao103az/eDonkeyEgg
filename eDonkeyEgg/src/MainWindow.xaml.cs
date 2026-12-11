using System;
using System.Collections.Specialized;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using eDonkeyEgg.Core;
using eDonkeyEgg.Core.Ed2k;
using Microsoft.UI;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using Windows.Storage;
using Windows.Storage.Pickers;
using Windows.UI;
using Windows.System;

namespace eDonkeyEgg
{
    public sealed partial class MainWindow : Window
    {
        private enum Page
        {
            Download,
            History,
            Settings,
            About
        }

        private const double WindowWidth = 560;
        private const double WindowHeight = 660;

        private const int SwMinimize = 6;
        private const int SwShowNormal = 1;

        private readonly DownloadService _service;
        private readonly DispatcherTimer _timer;
        private readonly DispatcherTimer _toastTimer;
        private readonly string[] _initialArgs;
        private readonly bool _startHidden;

        private TrayIcon _tray;
        private Page _page = Page.Download;
        private string _backdropName = "纯色";
        private bool _systemDark;
        private DateTime _lastThemeCheck = DateTime.MinValue;
        private bool _busy;
        private bool _exiting;
        private bool _closeFlow;
        private bool _dialogOpen;
        private bool _settingsLoading;
        private bool _hidden;
        private bool _startupHidden;
        private bool _centerOnFirstShow;
        private bool _aboutFilled;
        private Action _toastAction;
        private HistoryEntry _historyContext;
        private string _lastClipboardLink = "";
        private string _pendingClipboardLink = "";


        [DllImport("user32.dll")]
        private static extern uint GetDpiForSystem();

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hwnd, int command);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hwnd);

        public MainWindow(string[] initialArgs, bool startHidden)
        {
            InitializeComponent();
            _startHidden = startHidden;
            _initialArgs = initialArgs ?? Array.Empty<string>();
            _service = new DownloadService();
            TaskItems.ItemsSource = _service.Tasks;
            HistoryItems.ItemsSource = HistoryService.Current.Entries;

            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            _timer.Tick += (sender, args) => OnTimerTick();

            _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.6) };
            _toastTimer.Tick += (sender, args) =>
            {
                _toastTimer.Stop();
                Toast.Visibility = Visibility.Collapsed;
            };

            AppWindow.Title = "电驴蛋";
            ConfigureWindow();
            if (startHidden) PrepareHiddenStartup();
            SetUpTitleBar();
            ApplyBackdrop();
            try
            {
                AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "app.ico"));
            }
            catch
            {
            }

            CreateTrayIcon();

            Root.Loaded += OnLoaded;
            AppWindow.Closing += OnAppWindowClosing;
            AppWindow.Changed += OnAppWindowChanged;
            Closed += OnWindowClosed;
        }

        /// <summary>把系统标题栏换成 WinUI 3 的自绘标题栏（图标 + 名称 + 拖拽区，右侧留给系统按钮）。</summary>
        private void SetUpTitleBar()
        {
            try
            {
                ExtendsContentIntoTitleBar = true;
                SetTitleBar(TitleBarDrag);
                UpdateTitleBarColors(AppSettings.Current.ResolveDark());
                Log.Info("已启用自绘标题栏");
            }
            catch (Exception ex)
            {
                Log.Error("启用自绘标题栏失败", ex);
            }
        }

        /// <summary>标题栏按钮跟随深浅色；背景保持透明，让云母 / 亚克力透出来。</summary>
        private void UpdateTitleBarColors(bool dark)
        {
            try
            {
                AppWindowTitleBar titleBar = AppWindow.TitleBar;
                if (titleBar == null) return;
                Color transparent = Colors.Transparent;
                titleBar.BackgroundColor = transparent;
                titleBar.InactiveBackgroundColor = transparent;
                titleBar.ButtonBackgroundColor = transparent;
                titleBar.ButtonInactiveBackgroundColor = transparent;
                if (dark)
                {
                    titleBar.ButtonForegroundColor = Color.FromArgb(255, 0xEA, 0xEA, 0xEA);
                    titleBar.ButtonInactiveForegroundColor = Color.FromArgb(255, 0x7A, 0x7A, 0x7A);
                    titleBar.ButtonHoverBackgroundColor = Color.FromArgb(255, 0x3A, 0x3A, 0x3A);
                    titleBar.ButtonHoverForegroundColor = Color.FromArgb(255, 0xFF, 0xFF, 0xFF);
                    titleBar.ButtonPressedBackgroundColor = Color.FromArgb(255, 0x2C, 0x2C, 0x2C);
                    titleBar.ButtonPressedForegroundColor = Color.FromArgb(255, 0xFF, 0xFF, 0xFF);
                }
                else
                {
                    titleBar.ButtonForegroundColor = Color.FromArgb(255, 0x3A, 0x3A, 0x3A);
                    titleBar.ButtonInactiveForegroundColor = Color.FromArgb(255, 0x9E, 0x9E, 0x9E);
                    titleBar.ButtonHoverBackgroundColor = Color.FromArgb(255, 0xE7, 0xE7, 0xE7);
                    titleBar.ButtonHoverForegroundColor = Color.FromArgb(255, 0x1C, 0x1C, 0x1C);
                    titleBar.ButtonPressedBackgroundColor = Color.FromArgb(255, 0xDA, 0xDA, 0xDA);
                    titleBar.ButtonPressedForegroundColor = Color.FromArgb(255, 0x1C, 0x1C, 0x1C);
                }
            }
            catch (Exception ex)
            {
                Log.Error("设置标题栏配色失败", ex);
            }
        }

        /// <summary>窗口背景：Win11 用云母，不支持时退到亚克力；关掉透明效果或系统禁用时用纯色。</summary>
        private void ApplyBackdrop()
        {
            try
            {
                AppSettings settings = AppSettings.Current;
                bool disabled = settings.DisableTransparency || !AppSettings.SystemTransparencyEnabled();

                if (!disabled && MicaController.IsSupported())
                {
                    SystemBackdrop = new MicaBackdrop { Kind = MicaKind.Base };
                    _backdropName = "云母 Mica";
                }
                else if (!disabled && DesktopAcrylicController.IsSupported())
                {
                    SystemBackdrop = new DesktopAcrylicBackdrop();
                    _backdropName = "亚克力 Acrylic（当前系统不支持云母）";
                }
                else
                {
                    SystemBackdrop = null;
                    _backdropName = settings.DisableTransparency
                        ? "纯色（已在设置里关闭透明效果）"
                        : "纯色（系统关闭了透明效果）";
                }

                SolidBackdrop.Visibility = SystemBackdrop == null ? Visibility.Visible : Visibility.Collapsed;
                ApplyMenuMaterial(disabled);
                Log.Info("窗口背景：" + _backdropName);
            }
            catch (Exception ex)
            {
                Log.Error("启用窗口背景材质失败，改用纯色", ex);
                SystemBackdrop = null;
                SolidBackdrop.Visibility = Visibility.Visible;
                _backdropName = "纯色（启用背景材质失败）";
            }
        }

        /// <summary>关掉透明效果时，菜单也换成纯色（新弹出的菜单才会生效）。</summary>
        private void ApplyMenuMaterial(bool solid)
        {
            try
            {
                if (solid)
                {
                    Color color = Res.Dark ? Color.FromArgb(255, 0x2C, 0x2C, 0x2C) : Color.FromArgb(255, 0xF9, 0xF9, 0xF9);
                    Application.Current.Resources["MenuFlyoutPresenterBackground"] = new SolidColorBrush(color);
                }
                else
                {
                    Application.Current.Resources.Remove("MenuFlyoutPresenterBackground");
                }
            }
            catch (Exception ex)
            {
                Log.Error("切换菜单材质失败", ex);
            }
        }

        /// <summary>按设置切换深浅色，并同步标题栏按钮配色。</summary>
        private void ApplyTheme()
        {
            try
            {
                AppSettings settings = AppSettings.Current;
                bool dark = settings.ResolveDark();
                _systemDark = AppSettings.SystemUsesDarkTheme();
                Res.Dark = dark;
                ElementTheme target = dark ? ElementTheme.Dark : ElementTheme.Light;
                if (Root.RequestedTheme != target) Root.RequestedTheme = target;
                UpdateTitleBarColors(dark);
                Log.Info("应用外观：" + settings.Theme + "，深色=" + dark);
            }
            catch (Exception ex)
            {
                Log.Error("应用外观失败", ex);
            }
        }

        /// <summary>“跟随系统”时每两秒看一眼系统主题有没有变。</summary>
        private void CheckSystemTheme()
        {
            if ((DateTime.UtcNow - _lastThemeCheck).TotalSeconds < 2) return;
            _lastThemeCheck = DateTime.UtcNow;
            if (AppSettings.Current.Theme != ThemeMode.System) return;
            bool dark = AppSettings.SystemUsesDarkTheme();
            if (dark == _systemDark) return;
            _systemDark = dark;
            ApplyTheme();
        }

        private void ConfigureWindow()
        {
            ApplyWindowMetrics(SystemScale());
        }

        private static double SystemScale()
        {
            double scale = GetDpiForSystem() / 96.0;
            return scale <= 0 ? 1.0 : scale;
        }

        /// <summary>按 XAML 的实际渲染缩放把窗口设成 560×640 DIP，屏幕放不下时收窄并居中。</summary>
        private void ApplyWindowMetrics(double scale)
        {
            try
            {
                if (scale <= 0) scale = SystemScale();
                DisplayArea area = DisplayArea.GetFromWindowId(AppWindow.Id, DisplayAreaFallback.Primary);
                RectInt32 work = area.WorkArea;

                int width = (int)Math.Round(WindowWidth * scale);
                int height = (int)Math.Round(WindowHeight * scale);
                width = Math.Min(width, Math.Max(320, work.Width - 24));
                height = Math.Min(height, Math.Max(320, work.Height - 24));

                AppWindow.Resize(new SizeInt32(width, height));

                SizeInt32 size = AppWindow.Size;
                AppWindow.Move(new PointInt32(
                    work.X + Math.Max(0, (work.Width - size.Width) / 2),
                    work.Y + Math.Max(0, (work.Height - size.Height) / 2)));
            }
            catch (Exception ex)
            {
                Log.Error("调整窗口大小失败", ex);
            }
        }

        /// <summary>
        /// 开机自启：先把窗口挪到屏幕外、并且不进任务栏 / Alt+Tab，
        /// 这样 Activate 之后即使引擎初始化要好几秒，用户也看不到任何窗口；
        /// 等第一次真正显示时（托盘左键 / 询问弹窗）再挪回来居中。
        /// </summary>
        private void PrepareHiddenStartup()
        {
            _startupHidden = true;
            _centerOnFirstShow = true;
            try
            {
                AppWindow.IsShownInSwitchers = false;
                AppWindow.Move(new PointInt32(-32000, -32000));
                Log.Info("开机自启：窗口先放到屏幕外，初始化完成后隐藏到托盘");
            }
            catch (Exception ex)
            {
                Log.Error("把启动窗口移到屏幕外失败", ex);
            }
        }

        /// <summary>窗口还在屏幕外时，第一次显示前把它挪回屏幕中央。</summary>
        private void EnsureOnScreen()
        {
            if (!_centerOnFirstShow) return;
            _centerOnFirstShow = false;
            _startupHidden = false;
            try
            {
                AppWindow.IsShownInSwitchers = true;
                double scale = Root.XamlRoot != null ? Root.XamlRoot.RasterizationScale : SystemScale();
                ApplyWindowMetrics(scale);
            }
            catch (Exception ex)
            {
                Log.Error("恢复窗口位置失败", ex);
            }
        }

        // ---------- 启动 ----------

        private async void OnLoaded(object sender, RoutedEventArgs e)
        {
            Root.Loaded -= OnLoaded;
            // 隐藏启动时窗口在屏幕外，别在这里把它挪回屏幕中央（第一次打开时再居中）。
            if (Root.XamlRoot != null && !_startHidden) ApplyWindowMetrics(Root.XamlRoot.RasterizationScale);
            ApplyTheme();
            UpdateSavePath();
            UpdateChips();
            UpdateEmptyState();
            UpdateLinkHint();
            SetupHistory();
            ShowPage(Page.Download);

            _service.Tasks.CollectionChanged += OnTasksChanged;
            _service.Torrents.StatusChanged += OnEngineChanged;
            _service.Ed2k.StatusChanged += OnEngineChanged;
            _timer.Start();
            HookClipboard();

            try
            {
                await _service.InitializeAsync();
            }
            catch (Exception ex)
            {
                Log.Error("初始化下载服务失败", ex);
                ShowToast("引擎初始化失败：" + ex.Message);
            }
            UpdateChips();
            InitNotifications();
            await AddInitialArgsAsync(_initialArgs);
            MarkExistingCompletions();

            if (_startHidden && _startupHidden)
            {
                if (_tray != null && _tray.Available)
                {
                    HideToTray();
                    Log.Info("开机自启完成：窗口始终没有显示过，已待在托盘");
                }
                else Log.Info("托盘不可用，忽略 --autostart 的隐藏请求");
            }

            // 启动阶段到此结束：之后再复制链接，照常弹询问窗并置顶主界面。
            _startupHidden = false;
        }

        /// <summary>第二个实例转发过来的链接 / 种子文件。</summary>
        public void HandleExternalLaunch(string[] args)
        {
            ShowMainWindow();
            if (args != null && args.Length > 0)
            {
                _ = AddInitialArgsAsync(args);
            }
        }

        private async Task AddInitialArgsAsync(string[] args)
        {
            if (args == null) return;
            foreach (string raw in args)
            {
                if (string.IsNullOrEmpty(raw)) continue;
                string arg = raw.Trim();
                if (arg.StartsWith("--", StringComparison.Ordinal)) continue;
                try
                {
                    if (File.Exists(arg) && arg.EndsWith(".torrent", StringComparison.OrdinalIgnoreCase))
                    {
                        string error = await _service.AddTorrentFileAsync(arg);
                        if (!string.IsNullOrEmpty(error)) ShowToast(error);
                    }
                    else if (LooksLikeDownloadLink(arg))
                    {
                        await AddTaskAsync(arg, null);
                    }
                }
                catch (Exception ex)
                {
                    Log.Error("处理启动参数失败", ex);
                }
            }
        }

        // ---------- 列表与状态 ----------

        private void OnTasksChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            UpdateEmptyState();
        }

        private void UpdateEmptyState()
        {
            bool empty = _service.Tasks.Count == 0;
            EmptyState.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            TaskCountText.Text = _service.Tasks.Count + " 个任务";
        }

        private void OnEngineChanged()
        {
            DispatcherQueue.TryEnqueue(UpdateChips);
        }

        private void UpdateChips()
        {
            if (_service.Torrents.Ready)
            {
                BtDot.Fill = Res.Brush("SuccessBrush");
                BtChipText.Text = "BT 就绪";
            }
            else if (_service.Torrents.Status == "BT 不可用")
            {
                BtDot.Fill = Res.Brush("DangerBrush");
                BtChipText.Text = "BT 不可用";
            }
            else
            {
                BtDot.Fill = Res.Brush("WarnBrush");
                BtChipText.Text = "BT 启动中";
            }

            if (_service.Ed2k.Ready)
            {
                Ed2kDot.Fill = Res.Brush("SuccessBrush");
                Ed2kChipText.Text = "eD2k 就绪";
            }
            else if (_service.Ed2k.Status == "eD2k 不可用")
            {
                Ed2kDot.Fill = Res.Brush("DangerBrush");
                Ed2kChipText.Text = "eD2k 不可用";
            }
            else
            {
                Ed2kDot.Fill = Res.Brush("WarnBrush");
                Ed2kChipText.Text = "eD2k 启动中";
            }
        }

        private void OnTimerTick()
        {
            double down = _service.TotalDownloadSpeed;
            double up = _service.TotalUploadSpeed;
            DownSpeedText.Text = "↓ " + Format.Speed(down);
            UpSpeedText.Text = "↑ " + Format.Speed(up);
            TaskCountText.Text = _service.Tasks.Count + " 个任务";

            TrayIcon tray = _tray;
            if (tray != null && _hidden)
            {
                tray.SetTip("电驴蛋 · ↓ " + Format.Speed(down) + "  ↑ " + Format.Speed(up));
            }

            CheckSystemTheme();
            CheckCompletions();
        }

        private void UpdateSavePath()
        {
            SavePathText.Text = Format.ShortPath(_service.SaveDir, 46);
            ToolTipService.SetToolTip(SavePathText, _service.SaveDir);
        }

        // ---------- 页面切换 ----------

        private void ShowPage(Page page)
        {
            _page = page;
            DownloadPage.Visibility = page == Page.Download ? Visibility.Visible : Visibility.Collapsed;
            HistoryPage.Visibility = page == Page.History ? Visibility.Visible : Visibility.Collapsed;
            SettingsPage.Visibility = page == Page.Settings ? Visibility.Visible : Visibility.Collapsed;
            AboutPage.Visibility = page == Page.About ? Visibility.Visible : Visibility.Collapsed;

            bool download = page == Page.Download;
            InputRow.Height = new GridLength(download ? 46 : 0);
            PathRow.Height = new GridLength(download ? 24 : 0);

            if (page == Page.History) RefreshHistory();
            if (page == Page.Settings) LoadSettingsIntoUi();
            if (page == Page.About) FillAboutPage();
        }

        private void OnNavDownloadClick(object sender, RoutedEventArgs e)
        {
            ShowPage(Page.Download);
        }

        private void OnNavHistoryClick(object sender, RoutedEventArgs e)
        {
            ShowPage(Page.History);
        }

        private void OnNavSettingsClick(object sender, RoutedEventArgs e)
        {
            ShowPage(Page.Settings);
        }

        private void OnNavAboutClick(object sender, RoutedEventArgs e)
        {
            ShowPage(Page.About);
        }

        /// <summary>各页面左上角的返回箭头。</summary>
        private void OnBackClick(object sender, RoutedEventArgs e)
        {
            ShowPage(Page.Download);
        }

        private void OnSettingsMenuTapped(object sender, TappedRoutedEventArgs e)
        {
            e.Handled = true;
            ShowPage(Page.Settings);
        }

        private void OnAboutMenuTapped(object sender, TappedRoutedEventArgs e)
        {
            e.Handled = true;
            ShowPage(Page.About);
        }

        // ---------- 添加任务 ----------

        private void UpdateLinkHint()
        {
            LinkHint.Visibility = string.IsNullOrEmpty(LinkBox.Text) ? Visibility.Visible : Visibility.Collapsed;
        }

        private void OnLinkTextChanged(object sender, TextChangedEventArgs e)
        {
            UpdateLinkHint();
        }

        private async void OnAddClick(object sender, RoutedEventArgs e)
        {
            await AddTextAsync(LinkBox.Text);
        }

        private async void OnLinkKeyDown(object sender, KeyRoutedEventArgs e)
        {
            if (e.Key == VirtualKey.Enter)
            {
                e.Handled = true;
                await AddTextAsync(LinkBox.Text);
            }
        }

        /// <summary>输入框 / 回车：先问下载目录，再添加。</summary>
        private async Task AddTextAsync(string text)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0)
            {
                ShowToast("先粘贴一个 magnet: 或 ed2k:// 链接。");
                return;
            }
            if (!LooksLikeDownloadLink(text))
            {
                ShowToast("无法识别的链接。支持 magnet:、ed2k://、40 位 info hash 或 .torrent 文件。");
                return;
            }
            if (_busy) return;

            string dir = await AskSaveDirForLinkAsync(text);
            if (dir == null) return;
            await AddTaskAsync(text, dir);
        }

        /// <summary>真正把任务加进列表；saveDir 为空时用当前保存目录。</summary>
        private async Task AddTaskAsync(string text, string saveDir)
        {
            text = (text ?? "").Trim();
            if (text.Length == 0) return;
            if (_busy) return;
            if (Ed2kLink.IsEd2k(text) && !_service.Ed2k.Ready)
            {
                ShowToast("正在准备 eD2k 引擎，首次启动可能需要几十秒…");
            }

            _busy = true;
            AddButton.IsEnabled = false;
            try
            {
                string error = await _service.AddAsync(text, saveDir);
                if (!string.IsNullOrEmpty(error))
                {
                    ShowToast(error);
                }
                else
                {
                    LinkBox.Text = "";
                    UpdateLinkHint();
                    SavePathText.Text = Format.ShortPath(_service.SaveDir, 46);
                    ToolTipService.SetToolTip(SavePathText, _service.SaveDir);
                    ShowToast("已添加任务，保存到 " + Format.ShortPath(saveDir ?? _service.SaveDir, 40));
                }
            }
            catch (Exception ex)
            {
                Log.Error("添加任务失败", ex);
                ShowToast("添加任务失败：" + ex.Message);
            }
            finally
            {
                _busy = false;
                AddButton.IsEnabled = true;
                UpdateChips();
            }
        }

        private async void OnOpenTorrentClick(object sender, RoutedEventArgs e)
        {
            FileOpenPicker picker = new FileOpenPicker();
            picker.FileTypeFilter.Add(".torrent");
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
            var files = await picker.PickMultipleFilesAsync();
            if (files == null) return;
            foreach (StorageFile file in files)
            {
                string error = await _service.AddTorrentFileAsync(file.Path);
                if (!string.IsNullOrEmpty(error)) ShowToast(error);
            }
        }

        // ---------- 任务操作 ----------

        private async void OnPauseClick(object sender, RoutedEventArgs e)
        {
            IDownloadTask task = TaskOf(sender);
            if (task == null) return;
            try
            {
                await _service.TogglePauseAsync(task);
            }
            catch (Exception ex)
            {
                Log.Error("暂停/继续失败", ex);
                ShowToast("操作失败：" + ex.Message);
            }
        }

        private async void OnCancelClick(object sender, RoutedEventArgs e)
        {
            IDownloadTask task = TaskOf(sender);
            if (task == null) return;
            try
            {
                await _service.CancelAsync(task);
                ShowToast("任务已取消。");
            }
            catch (Exception ex)
            {
                Log.Error("取消任务失败", ex);
                ShowToast("取消失败：" + ex.Message);
            }
        }

        private async void OnHashClick(object sender, RoutedEventArgs e)
        {
            IDownloadTask task = TaskOf(sender);
            if (task == null || task.HashDetail == null) return;
            await ShowHashDialogAsync(task);
        }

        internal async Task ShowHashDialogAsync(IDownloadTask task)
        {
            if (_dialogOpen) return;
            try
            {
                HashDialog dialog = new HashDialog(task);
                await ShowDialogAsync(dialog);
            }
            catch (Exception ex)
            {
                Log.Error("打开哈希窗口失败", ex);
                ShowToast("打开校验信息失败：" + ex.Message);
            }
        }

        private static IDownloadTask TaskOf(object sender)
        {
            FrameworkElement element = sender as FrameworkElement;
            return element == null ? null : element.DataContext as IDownloadTask;
        }

        // ---------- 保存目录 ----------

        private async void OnChooseFolderClick(object sender, RoutedEventArgs e)
        {
            try
            {
                FolderPicker picker = new FolderPicker();
                picker.FileTypeFilter.Add("*");
                WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
                StorageFolder folder = await picker.PickSingleFolderAsync();
                if (folder == null) return;
                _service.SetSaveDir(folder.Path);
                UpdateSavePath();
                if (_service.Ed2k.Ready)
                {
                    ShowToast("保存目录已更改；eD2k 引擎将在下次启动时使用新目录。");
                }
            }
            catch (Exception ex)
            {
                Log.Error("选择保存目录失败", ex);
                ShowToast("选择目录失败：" + ex.Message);
            }
        }

        // ---------- 打开目录 ----------

        internal static void OpenFolder(string path, string selectFile)
        {
            try
            {
                if (!string.IsNullOrEmpty(selectFile) && File.Exists(selectFile))
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe")
                    {
                        Arguments = "/select,\"" + selectFile + "\"",
                        UseShellExecute = true
                    });
                    return;
                }
                if (!string.IsNullOrEmpty(path) && Directory.Exists(path))
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path)
                    {
                        UseShellExecute = true
                    });
                    return;
                }
                if (!string.IsNullOrEmpty(selectFile) && Directory.Exists(selectFile))
                {
                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(selectFile)
                    {
                        UseShellExecute = true
                    });
                    return;
                }
            }
            catch (Exception ex)
            {
                Log.Error("打开目录失败：" + path, ex);
            }
        }

        private void OnOpenDownloadFolderClick(object sender, RoutedEventArgs e)
        {
            OpenFolder(_service.SaveDir, null);
        }

        private void OnOpenDataFolderClick(object sender, RoutedEventArgs e)
        {
            OpenFolder(AppPaths.AppData, null);
        }

        // ---------- 拖放 ----------

        private void OnDragOver(object sender, DragEventArgs e)
        {
            if (e.DataView.Contains(StandardDataFormats.StorageItems) || e.DataView.Contains(StandardDataFormats.Text))
            {
                e.AcceptedOperation = DataPackageOperation.Copy;
            }
            else
            {
                e.AcceptedOperation = DataPackageOperation.None;
            }
        }

        private async void OnDrop(object sender, DragEventArgs e)
        {
            try
            {
                if (e.DataView.Contains(StandardDataFormats.StorageItems))
                {
                    var items = await e.DataView.GetStorageItemsAsync();
                    foreach (IStorageItem item in items)
                    {
                        if (item is StorageFile file && file.Path.EndsWith(".torrent", StringComparison.OrdinalIgnoreCase))
                        {
                            string error = await _service.AddTorrentFileAsync(file.Path);
                            if (!string.IsNullOrEmpty(error)) ShowToast(error);
                        }
                    }
                    return;
                }

                if (e.DataView.Contains(StandardDataFormats.Text))
                {
                    string text = await e.DataView.GetTextAsync();
                    if (!string.IsNullOrEmpty(text)) await AddTextAsync(text.Trim());
                }
            }
            catch (Exception ex)
            {
                Log.Error("拖放处理失败", ex);
            }
        }

        // ---------- Toast ----------

        private void OnToastActionClick(object sender, RoutedEventArgs e)
        {
            Action action = _toastAction;
            _toastAction = null;
            Toast.Visibility = Visibility.Collapsed;
            if (action != null)
            {
                try
                {
                    action();
                }
                catch
                {
                }
            }
        }

        internal void ShowToast(string text, string actionText = null, Action action = null)
        {
            ToastText.Text = text ?? "";
            _toastAction = action;
            if (!string.IsNullOrEmpty(actionText) && action != null)
            {
                ToastAction.Content = actionText;
                ToastAction.Visibility = Visibility.Visible;
            }
            else
            {
                ToastAction.Visibility = Visibility.Collapsed;
            }
            Toast.Visibility = Visibility.Visible;
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        // ---------- 对话框 ----------

        internal async Task<ContentDialogResult> ShowDialogAsync(ContentDialog dialog)
        {
            if (dialog == null) return ContentDialogResult.None;
            if (_dialogOpen)
            {
                Log.Info("已有对话框打开，忽略新的对话框请求");
                return ContentDialogResult.None;
            }
            if (Root.XamlRoot == null)
            {
                Log.Info("XamlRoot 尚未就绪，无法显示对话框");
                return ContentDialogResult.None;
            }
            _dialogOpen = true;
            try
            {
                dialog.XamlRoot = Root.XamlRoot;
                // 弹窗在独立的 popup 里，不会自动跟随 Root 的深浅色，这里手动同步。
                dialog.RequestedTheme = Root.RequestedTheme;
                return await dialog.ShowAsync();
            }
            catch (Exception ex)
            {
                Log.Error("显示对话框失败", ex);
                return ContentDialogResult.None;
            }
            finally
            {
                _dialogOpen = false;
            }
        }

        // ---------- 关闭 / 后台运行 / 退出 ----------

        private void OnAppWindowChanged(AppWindow sender, AppWindowChangedEventArgs args)
        {
            if (args.DidVisibilityChange)
            {
                bool visible = sender.IsVisible;
                if (visible && _hidden)
                {
                    _hidden = false;
                    OnWindowShown();
                }
            }
        }

        private void OnWindowShown()
        {
            _startupHidden = false;
            TrayIcon tray = _tray;
            if (tray != null) tray.SetTip("电驴蛋 eDonkeyEgg");
            if (!string.IsNullOrEmpty(_pendingClipboardLink))
            {
                string link = _pendingClipboardLink;
                _pendingClipboardLink = "";
                _ = PromptClipboardAsync(link);
            }
        }

        private void OnWindowClosed(object sender, WindowEventArgs args)
        {
            _timer.Stop();
            _toastTimer.Stop();
            TrayIcon tray = _tray;
            _tray = null;
            if (tray != null) tray.Dispose();
        }

        private void CreateTrayIcon()
        {
            try
            {
                string icon = Path.Combine(AppContext.BaseDirectory, "app.ico");
                _tray = new TrayIcon(icon, "电驴蛋 eDonkeyEgg", ShowMainWindow, OnTrayExitRequested);
                if (!_tray.Create())
                {
                    _tray.Dispose();
                    _tray = null;
                }
            }
            catch (Exception ex)
            {
                Log.Error("创建托盘图标失败", ex);
                _tray = null;
            }
        }

        private void ShowMainWindow()
        {
            try
            {
                EnsureOnScreen();
                IntPtr hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
                ShowWindow(hwnd, SwShowNormal);
                SetForegroundWindow(hwnd);
                _hidden = false;
                Activate();
            }
            catch (Exception ex)
            {
                Log.Error("显示主窗口失败", ex);
            }
        }

        private void OnTrayExitRequested()
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                _ = RequestExitAsync();
            });
        }

        private void HideToTray()
        {
            TrayIcon tray = _tray;
            if (tray == null || !tray.Available)
            {
                // 托盘不可用时不隐藏窗口，改为最小化，避免程序看起来“消失了”。
                try
                {
                    EnsureOnScreen();
                    IntPtr hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
                    ShowWindow(hwnd, SwMinimize);
                    ShowToast("托盘图标不可用，窗口已最小化。");
                }
                catch
                {
                }
                return;
            }

            try
            {
                AppWindow.Hide();
                _hidden = true;
                tray.SetTip("电驴蛋 · 后台运行中");
                Log.Info("窗口已隐藏到托盘");
            }
            catch (Exception ex)
            {
                Log.Error("隐藏窗口失败", ex);
            }
        }

        private void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
        {
            if (_exiting) return;
            args.Cancel = true;
            _ = HandleCloseRequestAsync();
        }

        private async Task HandleCloseRequestAsync()
        {
            if (_closeFlow || _exiting) return;
            _closeFlow = true;
            try
            {
                CloseAction action = AppSettings.Current.CloseAction;
                if (action == CloseAction.Ask)
                {
                    CloseDecision decision = await AskCloseDecisionAsync();
                    if (decision == CloseDecision.Cancel) return;
                    action = decision == CloseDecision.Background ? CloseAction.Background : CloseAction.Exit;
                }

                if (action == CloseAction.Background)
                {
                    HideToTray();
                    return;
                }

                await RequestExitAsync();
            }
            catch (Exception ex)
            {
                Log.Error("关闭流程失败", ex);
            }
            finally
            {
                _closeFlow = false;
            }
        }

        private enum CloseDecision
        {
            Background,
            Exit,
            Cancel
        }

        private async Task<CloseDecision> AskCloseDecisionAsync()
        {
            StackPanel content = new StackPanel { Spacing = 10 };
            content.Children.Add(new TextBlock
            {
                Text = "要关闭程序，还是留在后台继续下载？",
                TextWrapping = TextWrapping.Wrap
            });
            CheckBox remember = new CheckBox { Content = "记住我的选择（以后不再询问）" };
            content.Children.Add(remember);

            ContentDialog dialog = new ContentDialog
            {
                Title = "关闭电驴蛋",
                Content = content,
                PrimaryButtonText = "后台运行",
                SecondaryButtonText = "关闭程序",
                CloseButtonText = "取消",
                DefaultButton = ContentDialogButton.Primary
            };

            ContentDialogResult result = await ShowDialogAsync(dialog);
            if (result == ContentDialogResult.None) return CloseDecision.Cancel;

            CloseDecision decision = result == ContentDialogResult.Primary
                ? CloseDecision.Background
                : CloseDecision.Exit;

            if (remember.IsChecked == true)
            {
                AppSettings settings = AppSettings.Current;
                settings.CloseAction = decision == CloseDecision.Background ? CloseAction.Background : CloseAction.Exit;
                settings.Save();
                if (_page == Page.Settings) LoadSettingsIntoUi();
                Log.Info("记住关闭行为：" + settings.CloseAction);
            }
            return decision;
        }

        /// <summary>退出前的确认：还有未完成的任务时，问是否继续下载。</summary>
        internal async Task RequestExitAsync()
        {
            if (_exiting) return;
            try
            {
                int unfinished = _service.UnfinishedCount;
                if (unfinished > 0)
                {
                    if (_hidden) ShowMainWindow();
                    ContentDialog dialog = new ContentDialog
                    {
                        Title = "退出程序",
                        Content = "还有 " + unfinished + " 个任务没有下载完成。要继续下载吗？\n选择“暂停并退出”会暂停这些任务，下次启动可以接着下。",
                        PrimaryButtonText = "继续下载",
                        SecondaryButtonText = "暂停并退出",
                        CloseButtonText = "取消",
                        DefaultButton = ContentDialogButton.Primary
                    };
                    ContentDialogResult result = await ShowDialogAsync(dialog);
                    if (result == ContentDialogResult.None) return;
                    if (result == ContentDialogResult.Primary)
                    {
                        // 继续下载 = 留在后台。
                        HideToTray();
                        return;
                    }
                    ShowToast("正在暂停未完成的任务…");
                    await _service.PauseAllUnfinishedAsync();
                }

                await DoExitAsync();
            }
            catch (Exception ex)
            {
                Log.Error("退出流程失败", ex);
                await DoExitAsync();
            }
        }

        private async Task DoExitAsync()
        {
            if (_exiting) return;
            _exiting = true;
            _timer.Stop();
            _toastTimer.Stop();
            Toast.Visibility = Visibility.Collapsed;

            TrayIcon tray = _tray;
            _tray = null;
            if (tray != null) tray.Dispose();

            UnhookClipboard();

            try
            {
                await _service.ShutdownAsync();
            }
            catch (Exception ex)
            {
                Log.Error("关闭引擎失败", ex);
            }

            try
            {
                DispatcherQueue.TryEnqueue(Close);
            }
            catch
            {
            }
        }

        private async void OnExitMenuClick(object sender, RoutedEventArgs e)
        {
            await RequestExitAsync();
        }
    }
}
