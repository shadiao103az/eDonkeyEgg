using System;
using System.Collections.Generic;
using eDonkeyEgg.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.ApplicationModel.DataTransfer;

namespace eDonkeyEgg
{
    /// <summary>历史记录的“详细信息”窗口：链接、文件位置与逐文件校验值。</summary>
    public sealed partial class HistoryDetailDialog : ContentDialog
    {
        private sealed class HashViewItem
        {
            public string Path { get; set; }
            public string Sha1 { get; set; }
            public string Md5 { get; set; }
        }

        private readonly HistoryEntry _entry;
        private readonly List<HashViewItem> _items = new List<HashViewItem>();

        public HistoryDetailDialog(HistoryEntry entry)
        {
            InitializeComponent();
            _entry = entry;
            if (entry == null)
            {
                PrimaryButtonText = "";
                return;
            }

            SubtitleText.Text = entry.ProtocolText + "  ·  " + Format.Bytes(entry.TotalSize) +
                                "  ·  完成于 " + entry.CompletedAt.ToString("yyyy-MM-dd HH:mm");
            LinkText.Text = string.IsNullOrEmpty(entry.Link) ? "（没有保存链接）" : entry.Link;
            LocationText.Text = DescribeLocation(entry);

            if (entry.Files != null && entry.Files.Count > 1)
            {
                _items.Add(new HashViewItem { Path = "全部文件（整体）", Sha1 = entry.Sha1, Md5 = entry.Md5 });
                foreach (HashFileEntry file in entry.Files)
                {
                    _items.Add(new HashViewItem { Path = file.RelativePath, Sha1 = file.Sha1, Md5 = file.Md5 });
                }
            }
            else if (entry.Files != null && entry.Files.Count == 1)
            {
                HashFileEntry file = entry.Files[0];
                _items.Add(new HashViewItem
                {
                    Path = file.RelativePath,
                    Sha1 = string.IsNullOrEmpty(file.Sha1) ? entry.Sha1 : file.Sha1,
                    Md5 = string.IsNullOrEmpty(file.Md5) ? entry.Md5 : file.Md5
                });
            }
            else
            {
                _items.Add(new HashViewItem { Path = entry.Name, Sha1 = entry.Sha1, Md5 = entry.Md5 });
            }

            FileCombo.ItemsSource = _items;
            FileCombo.SelectedIndex = 0;
            ApplyItem(_items[0]);

            if (!string.IsNullOrEmpty(entry.Md4))
            {
                Ed2kPanel.Visibility = Visibility.Visible;
                Md4Text.Text = entry.Md4;
                if (!entry.HasEd2kMatch)
                {
                    MatchText.Text = "未与链接比对";
                }
                else if (entry.Ed2kMatch)
                {
                    MatchText.Text = "与 eD2k 链接哈希一致";
                }
                else
                {
                    MatchText.Text = "与 eD2k 链接哈希不一致";
                    MatchIcon.Stroke = Res.Brush("DangerBrush");
                    MatchText.Foreground = Res.Brush("DangerBrush");
                }
            }
        }

        private static string DescribeLocation(HistoryEntry entry)
        {
            if (!string.IsNullOrEmpty(entry.FilePath)) return entry.FilePath;
            if (!string.IsNullOrEmpty(entry.Location)) return entry.Location;
            return "（没有保存文件位置）";
        }

        private void ApplyItem(HashViewItem item)
        {
            if (item == null) return;
            Sha1Text.Text = item.Sha1 ?? "";
            Md5Text.Text = item.Md5 ?? "";
        }

        private void OnFileChanged(object sender, SelectionChangedEventArgs e)
        {
            ApplyItem(FileCombo.SelectedItem as HashViewItem);
        }

        private void OnCopyLinkClick(object sender, RoutedEventArgs e)
        {
            Copy(_entry == null ? "" : _entry.Link, "下载链接已复制。");
        }

        private void OnCopySha1Click(object sender, RoutedEventArgs e)
        {
            Copy(Sha1Text.Text, "SHA1 已复制。");
        }

        private void OnCopyMd5Click(object sender, RoutedEventArgs e)
        {
            Copy(Md5Text.Text, "MD5 已复制。");
        }

        private void OnCopyMd4Click(object sender, RoutedEventArgs e)
        {
            Copy(Md4Text.Text, "MD4 已复制。");
        }

        private void OnOpenLocationClick(object sender, RoutedEventArgs e)
        {
            if (_entry == null) return;
            MainWindow.OpenFolder(_entry.Location, _entry.FilePath);
        }

        private void Copy(string text, string message)
        {
            if (string.IsNullOrEmpty(text)) return;
            try
            {
                DataPackage package = new DataPackage();
                package.SetText(text);
                Clipboard.SetContent(package);
                MessageFlash(message);
            }
            catch
            {
            }
        }

        private void MessageFlash(string message)
        {
            string old = SubtitleText.Text;
            SubtitleText.Text = message;
            DispatcherTimer timer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1.6)
            };
            timer.Tick += (sender, args) =>
            {
                timer.Stop();
                SubtitleText.Text = old;
            };
            timer.Start();
        }
    }
}
