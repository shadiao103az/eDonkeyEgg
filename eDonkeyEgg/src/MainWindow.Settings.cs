using System;
using eDonkeyEgg.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace eDonkeyEgg
{
    /// <summary>设置页：关闭行为与剪切板监听。</summary>
    public sealed partial class MainWindow
    {
        internal void LoadSettingsIntoUi()
        {
            _settingsLoading = true;
            try
            {
                AppSettings settings = AppSettings.Current;
                ThemeSystemRadio.IsChecked = settings.Theme == ThemeMode.System;
                ThemeLightRadio.IsChecked = settings.Theme == ThemeMode.Light;
                ThemeDarkRadio.IsChecked = settings.Theme == ThemeMode.Dark;
                TransparencyToggle.IsOn = settings.DisableTransparency;
                BackdropText.Text = "窗口背景：" + _backdropName + " · 菜单：" + (settings.DisableTransparency ? "纯色" : "亚克力");
                NotifyModeText.Text = "下载完成后用" + _notifier.Mode + "提醒你。";
                CloseAskRadio.IsChecked = settings.CloseAction == CloseAction.Ask;
                CloseBackgroundRadio.IsChecked = settings.CloseAction == CloseAction.Background;
                CloseExitRadio.IsChecked = settings.CloseAction == CloseAction.Exit;
                ClipboardToggle.IsOn = settings.AutoClipboard;
                DataDirText.Text = AppPaths.AppData;
                HistoryFileText.Text = "下载历史：" + HistoryService.Current.Count + " 条 · " + HistoryService.HistoryFile;
            }
            catch (Exception ex)
            {
                Log.Error("读取设置失败", ex);
            }
            finally
            {
                _settingsLoading = false;
            }
        }

        private void OnTransparencyToggled(object sender, RoutedEventArgs e)
        {
            if (_settingsLoading) return;
            AppSettings settings = AppSettings.Current;
            settings.DisableTransparency = TransparencyToggle.IsOn;
            settings.Save();
            ApplyBackdrop();
            LoadSettingsIntoUi();
            ShowToast(settings.DisableTransparency ? "已关闭透明效果，窗口改用纯色背景。" : "已开启透明效果。");
        }

        private void OnTestNotificationClick(object sender, RoutedEventArgs e)
        {
            _notifier.Notify("电驴蛋 · 测试通知", "下载完成后会像这样提醒你。", _tray);
        }

        private void OnThemeChecked(object sender, RoutedEventArgs e)
        {
            if (_settingsLoading) return;
            AppSettings settings = AppSettings.Current;
            if (ThemeDarkRadio.IsChecked == true) settings.Theme = ThemeMode.Dark;
            else if (ThemeLightRadio.IsChecked == true) settings.Theme = ThemeMode.Light;
            else settings.Theme = ThemeMode.System;
            settings.Save();
            ApplyTheme();
            ShowToast("外观：" + DescribeTheme(settings.Theme));
        }

        private static string DescribeTheme(ThemeMode theme)
        {
            switch (theme)
            {
                case ThemeMode.Light:
                    return "浅色";
                case ThemeMode.Dark:
                    return "深色";
                default:
                    return "跟随系统设置";
            }
        }

        private void OnCloseActionChecked(object sender, RoutedEventArgs e)
        {
            if (_settingsLoading) return;
            AppSettings settings = AppSettings.Current;
            if (CloseBackgroundRadio.IsChecked == true) settings.CloseAction = CloseAction.Background;
            else if (CloseExitRadio.IsChecked == true) settings.CloseAction = CloseAction.Exit;
            else settings.CloseAction = CloseAction.Ask;
            settings.Save();
            ShowToast("已保存：关闭窗口时" + DescribeCloseAction(settings.CloseAction));
        }

        private static string DescribeCloseAction(CloseAction action)
        {
            switch (action)
            {
                case CloseAction.Background:
                    return "后台运行";
                case CloseAction.Exit:
                    return "退出程序";
                default:
                    return "每次询问";
            }
        }

        private void OnClipboardToggleToggled(object sender, RoutedEventArgs e)
        {
            if (_settingsLoading) return;
            AppSettings settings = AppSettings.Current;
            settings.AutoClipboard = ClipboardToggle.IsOn;
            settings.Save();
            ShowToast(settings.AutoClipboard ? "已开启自动读取剪切板。" : "已关闭自动读取剪切板。");
        }

        private async void OnClearHistoryClick(object sender, RoutedEventArgs e)
        {
            if (HistoryService.Current.Count == 0)
            {
                ShowToast("下载历史已经是空的。");
                return;
            }

            ContentDialog dialog = new ContentDialog
            {
                Title = "清空下载历史",
                Content = "只会删除历史记录（链接和校验信息），已经下载的文件不会被删除。",
                PrimaryButtonText = "清空",
                CloseButtonText = "取消",
                DefaultButton = ContentDialogButton.Close
            };
            if (await ShowDialogAsync(dialog) != ContentDialogResult.Primary) return;

            HistoryService.Current.Clear();
            RefreshHistory();
            LoadSettingsIntoUi();
            ShowToast("下载历史已清空。");
        }
    }
}
