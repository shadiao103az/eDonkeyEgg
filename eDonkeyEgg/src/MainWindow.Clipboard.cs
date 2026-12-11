using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using eDonkeyEgg.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;

namespace eDonkeyEgg
{
    /// <summary>剪切板监听：复制了 magnet: / ed2k:// 链接就弹窗问一句要不要下载。</summary>
    public sealed partial class MainWindow
    {
        private static readonly Regex LinkPattern = new Regex(
            @"(magnet:\?[^\s""'<>]*|ed2k://[^\s""'<>]*)",
            RegexOptions.IgnoreCase | RegexOptions.Compiled);

        private bool _clipboardHooked;
        private string _selfCopiedLink = "";

        private void HookClipboard()
        {
            if (_clipboardHooked) return;
            try
            {
                Clipboard.ContentChanged += OnClipboardChanged;
                _clipboardHooked = true;
                // 启动时先记下当前剪切板里的链接，避免一打开就弹窗。
                DispatcherQueue.TryEnqueue(() =>
                {
                    _ = RememberCurrentClipboardAsync();
                });
            }
            catch (Exception ex)
            {
                Log.Error("监听剪切板失败", ex);
            }
        }

        private void UnhookClipboard()
        {
            if (!_clipboardHooked) return;
            try
            {
                Clipboard.ContentChanged -= OnClipboardChanged;
            }
            catch
            {
            }
            _clipboardHooked = false;
        }

        private async Task RememberCurrentClipboardAsync()
        {
            string link = await ReadClipboardLinkAsync();
            if (!string.IsNullOrEmpty(link)) _lastClipboardLink = link;
        }

        private void OnClipboardChanged(object sender, object e)
        {
            DispatcherQueue.TryEnqueue(() =>
            {
                _ = CheckClipboardAsync();
            });
        }

        private async Task CheckClipboardAsync()
        {
            try
            {
                if (_exiting || !AppSettings.Current.AutoClipboard) return;
                if (_dialogOpen) return;

                string link = await ReadClipboardLinkAsync();
                if (string.IsNullOrEmpty(link)) return;
                if (string.Equals(link, _lastClipboardLink, StringComparison.OrdinalIgnoreCase)) return;
                _lastClipboardLink = link;

                // 开机自启时窗口还在屏幕外，这时候弹询问窗等于凭空冒出一个窗口；
                // 先记下这个链接，等用户自己从托盘打开主界面再说。
                if (_startupHidden)
                {
                    Log.Info("开机自启阶段，跳过剪切板询问");
                    return;
                }

                // 这个链接是用户自己在本程序里点“复制下载链接”复制出去的，别再问一遍。
                if (!string.IsNullOrEmpty(_selfCopiedLink) &&
                    string.Equals(link, _selfCopiedLink, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }

                await PromptClipboardAsync(link);
            }
            catch (Exception ex)
            {
                Log.Error("处理剪切板链接失败", ex);
            }
        }

        private async Task<string> ReadClipboardLinkAsync()
        {
            try
            {
                DataPackageView view = Clipboard.GetContent();
                if (view == null || !view.Contains(StandardDataFormats.Text)) return "";
                string text = await view.GetTextAsync();
                return ExtractDownloadLink(text);
            }
            catch (Exception ex)
            {
                Log.Error("读取剪切板失败", ex);
                return "";
            }
        }

        internal static string ExtractDownloadLink(string text)
        {
            if (string.IsNullOrEmpty(text)) return "";
            Match match = LinkPattern.Match(text);
            if (!match.Success) return "";
            return match.Value.Trim().TrimEnd('。', '，', '、', ')', '）', ']', '"', '\'');
        }

        /// <summary>弹窗询问是否下载剪切板里的链接（先把主窗口提到最前）。</summary>
        internal async Task PromptClipboardAsync(string link)
        {
            if (string.IsNullOrEmpty(link) || _exiting) return;
            if (_service.ContainsLink(link) || HistoryService.Current.Contains(link)) return;

            // 还有别的弹窗在显示时先排着，等它关掉再说。
            if (_dialogOpen || Root.XamlRoot == null)
            {
                _pendingClipboardLink = link;
                return;
            }

            // 弹窗之前把整个主程序提到前台，避免询问窗口藏在别的程序后面。
            ShowPage(Page.Download);
            BringMainWindowToFront();
            await Task.Delay(120);

            string name = GuessLinkName(link);
            StackPanel content = new StackPanel { Spacing = 8 };
            content.Children.Add(new TextBlock
            {
                Text = "剪切板里有一个下载链接，要现在下载吗？",
                TextWrapping = TextWrapping.Wrap
            });
            if (!string.IsNullOrEmpty(name))
            {
                content.Children.Add(new TextBlock
                {
                    Text = name,
                    FontSize = 11.5,
                    FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                    TextWrapping = TextWrapping.Wrap,
                    MaxLines = 2,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
            }
            content.Children.Add(new TextBlock
            {
                Text = Format.Shorten(link, 120),
                FontSize = 10,
                FontFamily = new FontFamily("Consolas"),
                Foreground = Res.Brush("MutedBrush"),
                TextWrapping = TextWrapping.Wrap,
                MaxLines = 3,
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            TextBox pathBox;
            content.Children.Add(BuildSaveDirPanel(out pathBox, DefaultDownloadsDir()));
            CheckBox disable = new CheckBox { Content = "以后不再自动读取剪切板" };
            content.Children.Add(disable);

            ContentDialog dialog = new ContentDialog
            {
                Title = "发现下载链接",
                Content = content,
                PrimaryButtonText = "下载",
                CloseButtonText = "忽略",
                DefaultButton = ContentDialogButton.Primary
            };

            ContentDialogResult result = await ShowDialogAsync(dialog);

            if (disable.IsChecked == true)
            {
                AppSettings settings = AppSettings.Current;
                settings.AutoClipboard = false;
                settings.Save();
                LoadSettingsIntoUi();
                ShowToast("已关闭自动读取剪切板，可在设置里重新打开。");
            }

            if (result == ContentDialogResult.Primary)
            {
                string dir = (pathBox.Text ?? "").Trim();
                if (dir.Length == 0) dir = DefaultDownloadsDir();
                ShowPage(Page.Download);
                await AddTaskAsync(link, dir);
            }
        }

        internal static string GuessLinkName(string link)
        {
            if (string.IsNullOrEmpty(link)) return "";
            try
            {
                if (link.StartsWith("ed2k://", StringComparison.OrdinalIgnoreCase))
                {
                    string[] parts = link.Split('|');
                    if (parts.Length >= 3) return parts[2].Trim();
                    return "";
                }

                int index = link.IndexOf("dn=", StringComparison.OrdinalIgnoreCase);
                if (index >= 0)
                {
                    string rest = link.Substring(index + 3);
                    int end = rest.IndexOf('&');
                    if (end >= 0) rest = rest.Substring(0, end);
                    string decoded = Uri.UnescapeDataString(rest.Replace('+', ' '));
                    if (!string.IsNullOrEmpty(decoded)) return decoded;
                }

                int btih = link.IndexOf("btih:", StringComparison.OrdinalIgnoreCase);
                if (btih >= 0)
                {
                    string hash = link.Substring(btih + 5).TrimEnd('/');
                    int end = hash.IndexOf('&');
                    if (end >= 0) hash = hash.Substring(0, end);
                    return "BT 任务 " + (hash.Length > 12 ? hash.Substring(0, 12) : hash);
                }
            }
            catch
            {
            }
            return "";
        }
    }
}
