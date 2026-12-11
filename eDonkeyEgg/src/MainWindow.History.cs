using System;
using System.Threading.Tasks;
using eDonkeyEgg.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Windows.ApplicationModel.DataTransfer;

namespace eDonkeyEgg
{
    /// <summary>历史记录页：列表、右键菜单（复制链接 / 重新下载 / 打开位置 / 详细信息）。</summary>
    public sealed partial class MainWindow
    {
        private void SetupHistory()
        {
            HistoryService.Current.Entries.CollectionChanged += (sender, e) => RefreshHistory();
            RefreshHistory();
        }

        internal void RefreshHistory()
        {
            int count = HistoryService.Current.Count;
            if (HistoryEmptyState != null)
            {
                HistoryEmptyState.Visibility = count == 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            if (HistoryCountText != null)
            {
                HistoryCountText.Text = count == 0 ? "" : "共 " + count + " 条";
            }
        }

        private void OnHistoryRightTapped(object sender, RightTappedRoutedEventArgs e)
        {
            FrameworkElement element = sender as FrameworkElement;
            if (element == null) return;
            HistoryEntry entry = element.DataContext as HistoryEntry;
            if (entry == null) return;
            _historyContext = entry;
            MenuFlyout flyout = Root.Resources.ContainsKey("HistoryFlyout")
                ? Root.Resources["HistoryFlyout"] as MenuFlyout
                : null;
            if (flyout == null) return;
            e.Handled = true;
            try
            {
                flyout.ShowAt(element, new FlyoutShowOptions { Position = e.GetPosition(element) });
            }
            catch (Exception ex)
            {
                Log.Error("显示历史右键菜单失败", ex);
            }
        }

        private void OnHistoryCopyLinkClick(object sender, RoutedEventArgs e)
        {
            CopyHistoryLink(_historyContext);
        }

        private void CopyHistoryLink(HistoryEntry entry)
        {
            if (entry == null) return;
            string link = entry.Link;
            if (string.IsNullOrEmpty(link))
            {
                ShowToast("这条记录没有保存可复制的链接。");
                return;
            }
            try
            {
                DataPackage package = new DataPackage();
                package.SetText(link);
                Clipboard.SetContent(package);
                // 自己复制出去的链接不要再触发“发现下载链接”的弹窗。
                _selfCopiedLink = link;
                _lastClipboardLink = link;
                ShowToast("下载链接已复制。");
            }
            catch (Exception ex)
            {
                Log.Error("复制下载链接失败", ex);
                ShowToast("复制失败：" + ex.Message);
            }
        }

        private async void OnHistoryRedownloadClick(object sender, RoutedEventArgs e)
        {
            await RedownloadAsync(_historyContext);
        }

        private async Task RedownloadAsync(HistoryEntry entry)
        {
            if (entry == null) return;
            string link = entry.Link;
            if (string.IsNullOrEmpty(link))
            {
                ShowToast("这条记录没有可用的下载链接。");
                return;
            }
            ShowPage(Page.Download);
            await AddTextAsync(link);
        }

        private void OnHistoryOpenLocationClick(object sender, RoutedEventArgs e)
        {
            OpenHistoryLocation(_historyContext);
        }

        private void OpenHistoryLocation(HistoryEntry entry)
        {
            if (entry == null) return;
            if (string.IsNullOrEmpty(entry.Location) && string.IsNullOrEmpty(entry.FilePath))
            {
                ShowToast("这条记录没有保存文件位置。");
                return;
            }
            OpenFolder(entry.Location, entry.FilePath);
        }

        private async void OnHistoryDetailClick(object sender, RoutedEventArgs e)
        {
            FrameworkElement element = sender as FrameworkElement;
            HistoryEntry entry = element == null ? null : element.DataContext as HistoryEntry;
            await ShowHistoryDetailAsync(entry);
        }

        private async void OnHistoryDetailMenuClick(object sender, RoutedEventArgs e)
        {
            await ShowHistoryDetailAsync(_historyContext);
        }

        private async Task ShowHistoryDetailAsync(HistoryEntry entry)
        {
            if (entry == null || _dialogOpen) return;
            try
            {
                HistoryDetailDialog dialog = new HistoryDetailDialog(entry);
                ContentDialogResult result = await ShowDialogAsync(dialog);
                if (result == ContentDialogResult.Primary)
                {
                    await RedownloadAsync(entry);
                }
            }
            catch (Exception ex)
            {
                Log.Error("打开历史详情失败", ex);
                ShowToast("打开详细信息失败：" + ex.Message);
            }
        }

        internal void OpenHistoryFolder(HistoryEntry entry)
        {
            OpenHistoryLocation(entry);
        }
    }
}
