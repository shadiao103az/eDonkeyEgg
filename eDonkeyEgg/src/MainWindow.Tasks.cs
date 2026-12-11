using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using eDonkeyEgg.Core;
using eDonkeyEgg.Core.Ed2k;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Storage;
using Windows.Storage.Pickers;

namespace eDonkeyEgg
{
    /// <summary>添加任务时的下载目录询问、主窗口置顶，以及下载完成通知。</summary>
    public sealed partial class MainWindow
    {
        private const int SwRestore = 9;
        private const uint SwpNoSize = 0x0001;
        private const uint SwpNoMove = 0x0002;
        private const uint SwpShowWindow = 0x0040;
        private static readonly IntPtr HwndTopmost = new IntPtr(-1);
        private static readonly IntPtr HwndNoTopmost = new IntPtr(-2);

        private static readonly Regex InfoHashPattern = new Regex("^[0-9a-fA-F]{40}$", RegexOptions.Compiled);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        /// <summary>默认下载目录：系统的 Downloads 文件夹。</summary>
        internal static string DefaultDownloadsDir()
        {
            try
            {
                string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (!string.IsNullOrEmpty(profile))
                {
                    string dir = Path.Combine(profile, "Downloads");
                    return Directory.Exists(dir) ? dir : profile;
                }
            }
            catch
            {
            }
            return AppPaths.DefaultDownload;
        }

        /// <summary>“下载到 [目录] [更改…]”这一行。</summary>
        private StackPanel BuildSaveDirPanel(out TextBox pathBox, string initial)
        {
            StackPanel panel = new StackPanel { Spacing = 4 };
            panel.Children.Add(new TextBlock
            {
                Text = "下载到",
                FontSize = 10,
                Foreground = Res.Brush("MutedBrush")
            });

            Grid row = new Grid();
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            TextBox box = new TextBox
            {
                Text = string.IsNullOrEmpty(initial) ? DefaultDownloadsDir() : initial,
                IsReadOnly = true,
                FontSize = 11,
                MinHeight = 32,
                Padding = new Thickness(9, 5, 9, 5)
            };
            row.Children.Add(box);
            pathBox = box;

            Button change = new Button
            {
                Content = "更改…",
                FontSize = 11,
                MinHeight = 32,
                Margin = new Thickness(6, 0, 0, 0)
            };
            change.Click += async (sender, e) =>
            {
                try
                {
                    FolderPicker picker = new FolderPicker();
                    picker.FileTypeFilter.Add("*");
                    WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(this));
                    StorageFolder folder = await picker.PickSingleFolderAsync();
                    if (folder != null) box.Text = folder.Path;
                }
                catch (Exception ex)
                {
                    Log.Error("选择下载目录失败", ex);
                }
            };
            Grid.SetColumn(change, 1);
            row.Children.Add(change);
            panel.Children.Add(row);
            return panel;
        }

        internal static bool LooksLikeDownloadLink(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            string value = text.Trim();
            if (value.StartsWith("magnet:", StringComparison.OrdinalIgnoreCase)) return true;
            if (Ed2kLink.IsEd2k(value)) return true;
            if (InfoHashPattern.IsMatch(value)) return true;
            if (value.EndsWith(".torrent", StringComparison.OrdinalIgnoreCase) && File.Exists(value)) return true;
            return false;
        }

        /// <summary>输入链接后询问下载目录；取消返回 null。</summary>
        private async Task<string> AskSaveDirForLinkAsync(string link)
        {
            string name = GuessLinkName(link);
            StackPanel content = new StackPanel { Spacing = 8 };
            if (!string.IsNullOrEmpty(name))
            {
                content.Children.Add(new TextBlock
                {
                    Text = name,
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    TextWrapping = TextWrapping.Wrap,
                    MaxLines = 2,
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
            }
            content.Children.Add(new TextBlock
            {
                Text = Format.Shorten(link, 110),
                FontSize = 10,
                FontFamily = new FontFamily("Consolas"),
                Foreground = Res.Brush("MutedBrush"),
                TextWrapping = TextWrapping.Wrap,
                MaxLines = 2,
                TextTrimming = TextTrimming.CharacterEllipsis
            });

            TextBox pathBox;
            content.Children.Add(BuildSaveDirPanel(out pathBox, DefaultDownloadsDir()));
            content.Children.Add(new TextBlock
            {
                Text = "默认下载到系统的 Downloads 文件夹，也可以先改到别处。",
                FontSize = 9.5,
                Foreground = Res.Brush("FaintBrush"),
                TextWrapping = TextWrapping.Wrap
            });

            ContentDialog dialog = new ContentDialog
            {
                Title = "下载到哪个文件夹？",
                Content = content,
                PrimaryButtonText = "下载",
                CloseButtonText = "取消",
                DefaultButton = ContentDialogButton.Primary
            };

            ContentDialogResult result = await ShowDialogAsync(dialog);
            if (result != ContentDialogResult.Primary) return null;

            string dir = (pathBox.Text ?? "").Trim();
            if (dir.Length == 0) dir = DefaultDownloadsDir();
            try
            {
                Directory.CreateDirectory(dir);
            }
            catch (Exception ex)
            {
                Log.Error("创建下载目录失败：" + dir, ex);
            }
            return dir;
        }

        /// <summary>把主窗口恢复到前台并临时置顶，保证剪切板询问窗口不会被别的程序挡住。</summary>
        internal void BringMainWindowToFront()
        {
            try
            {
                EnsureOnScreen();
                IntPtr hwnd = WinRT.Interop.WindowNative.GetWindowHandle(this);
                if (_hidden) _hidden = false;
                ShowWindow(hwnd, SwRestore);
                // 先置顶再取消置顶：绕过“不允许抢前台”的限制，同时不在最前面留一个置顶窗口。
                SetWindowPos(hwnd, HwndTopmost, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpShowWindow);
                SetWindowPos(hwnd, HwndNoTopmost, 0, 0, 0, 0, SwpNoMove | SwpNoSize);
                SetForegroundWindow(hwnd);
                Activate();
                if (_tray != null) _tray.SetTip("电驴蛋 eDonkeyEgg");
                Log.Info("已把主窗口提到前台");
            }
            catch (Exception ex)
            {
                Log.Error("置顶主窗口失败", ex);
            }
        }

        // ---------- 下载完成通知 ----------

        private readonly CompletionNotifier _notifier = new CompletionNotifier();
        private readonly HashSet<string> _notifiedTasks = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private bool _completionBaseline;

        private void InitNotifications()
        {
            try
            {
                _notifier.Initialize();
            }
            catch (Exception ex)
            {
                Log.Error("初始化通知失败", ex);
            }
        }

        /// <summary>启动基线：已经在列表里的完成任务不重复通知。</summary>
        private void MarkExistingCompletions()
        {
            foreach (IDownloadTask task in _service.Tasks)
            {
                if (task.IsComplete) _notifiedTasks.Add(CompletionKey(task));
            }
            _completionBaseline = true;
            Log.Info("完成通知就绪：" + _notifier.Mode + "，基线 " + _notifiedTasks.Count + " 个已完成任务");
        }

        private static string CompletionKey(IDownloadTask task)
        {
            return (task.Name ?? "") + "|" + (task.SavePath ?? "");
        }

        /// <summary>每 500ms 看一眼有没有刚下完的任务，有就弹系统通知。</summary>
        private void CheckCompletions()
        {
            if (!_completionBaseline) return;
            foreach (IDownloadTask task in _service.Tasks)
            {
                if (!task.IsComplete) continue;
                if (!_notifiedTasks.Add(CompletionKey(task))) continue;
                string message = (task.Name ?? "") + Environment.NewLine + "已保存到 " + task.SavePath;
                if (task.TotalSize > 0) message = (task.Name ?? "") + " · " + Format.Bytes(task.TotalSize) + Environment.NewLine + "已保存到 " + task.SavePath;
                _notifier.Notify("下载完成", message, _tray);
                Log.Info("已通知下载完成：" + task.Name);
            }
        }
    }
}
