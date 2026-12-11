using System;
using System.Collections.Generic;
using eDonkeyEgg.Core;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;

namespace eDonkeyEgg
{
    public sealed partial class HashDialog : ContentDialog
    {
        private sealed class HashViewItem
        {
            public string Path { get; set; }
            public string Sha1 { get; set; }
            public string Md5 { get; set; }
        }

        private readonly List<HashViewItem> _items = new List<HashViewItem>();

        public HashDialog(IDownloadTask task)
        {
            InitializeComponent();

            DownloadHashes hashes = task == null ? null : task.HashDetail;
            if (hashes == null)
            {
                SubtitleText.Text = task == null ? "" : task.Name;
                return;
            }

            SubtitleText.Text = task.Name + "  ·  " + Format.Bytes(hashes.TotalSize) + "  ·  " + task.ProtocolText;

            if (hashes.Files.Count > 1)
            {
                _items.Add(new HashViewItem { Path = "全部文件（整体）", Sha1 = hashes.Sha1, Md5 = hashes.Md5 });
                foreach (HashFileEntry file in hashes.Files)
                {
                    _items.Add(new HashViewItem { Path = file.RelativePath, Sha1 = file.Sha1, Md5 = file.Md5 });
                }
            }
            else if (hashes.Files.Count == 1)
            {
                _items.Add(new HashViewItem
                {
                    Path = hashes.Files[0].RelativePath,
                    Sha1 = hashes.Files[0].Sha1.Length > 0 ? hashes.Files[0].Sha1 : hashes.Sha1,
                    Md5 = hashes.Files[0].Md5.Length > 0 ? hashes.Files[0].Md5 : hashes.Md5
                });
            }
            else
            {
                _items.Add(new HashViewItem { Path = "整体", Sha1 = hashes.Sha1, Md5 = hashes.Md5 });
            }

            FileCombo.ItemsSource = _items;
            FileCombo.SelectedIndex = 0;
            ApplyItem(_items[0]);

            if (hashes.HasEd2k)
            {
                Ed2kPanel.Visibility = Microsoft.UI.Xaml.Visibility.Visible;
                Md4Text.Text = hashes.Md4;
                bool? match = hashes.Ed2kMatch;
                if (match == null)
                {
                    MatchText.Text = "未与链接比对";
                }
                else if (match == true)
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

        private void OnCopySha1Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
        {
            Copy(Sha1Text.Text, "SHA1 已复制。");
        }

        private void OnCopyMd5Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
        {
            Copy(Md5Text.Text, "MD5 已复制。");
        }

        private void OnCopyMd4Click(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
        {
            Copy(Md4Text.Text, "MD4 已复制。");
        }

        private void Copy(string text, string message)
        {
            if (string.IsNullOrEmpty(text)) return;
            try
            {
                DataPackage package = new DataPackage();
                package.SetText(text);
                Clipboard.SetContent(package);
                MessageToast(message);
            }
            catch
            {
            }
        }

        private void MessageToast(string message)
        {
            string old = SubtitleText.Text;
            SubtitleText.Text = message;
            Microsoft.UI.Xaml.DispatcherTimer timer = new Microsoft.UI.Xaml.DispatcherTimer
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
