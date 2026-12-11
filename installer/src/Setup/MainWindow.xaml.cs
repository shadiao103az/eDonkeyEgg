using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using WinForms = System.Windows.Forms;

namespace eDonkeyEgg.Installer
{
    public partial class MainWindow : Window
    {
        private bool _busy;
        private bool _done;

        internal MainWindow(SetupOptions options)
        {
            InitializeComponent();
            VersionText.Text = "版本 " + InstallerCore.Version;

            string existing = InstallerCore.InstalledDir;
            if (!string.IsNullOrEmpty(existing))
            {
                PathBox.Text = existing;
                InfoText.Text = "检测到已安装：" + existing + "。继续安装会覆盖旧版本，任务和已下载内容不受影响。";
                AutostartCheck.IsChecked = InstallerCore.IsAutostartEnabled;
            }
            else
            {
                PathBox.Text = options.InstallDir;
                InfoText.Text = "默认安装到 Program Files，安装过程需要管理员权限。";
                AutostartCheck.IsChecked = options.Autostart;
            }
        }
        private void OnBrowseClick(object sender, RoutedEventArgs e)
        {
            using (WinForms.FolderBrowserDialog dialog = new WinForms.FolderBrowserDialog())
            {
                dialog.Description = "选择电驴蛋的安装位置";
                dialog.ShowNewFolderButton = true;
                try { dialog.SelectedPath = PathBox.Text; } catch { }
                if (dialog.ShowDialog() != WinForms.DialogResult.OK) return;

                string chosen = dialog.SelectedPath.TrimEnd('\\');
                string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles).TrimEnd('\\');
                string programFilesX86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86).TrimEnd('\\');
                if (string.Equals(chosen, programFiles, StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(chosen, programFilesX86, StringComparison.OrdinalIgnoreCase))
                {
                    chosen = Path.Combine(chosen, "eDonkeyEgg");
                }
                PathBox.Text = chosen;
            }
        }

        private async void OnInstallClick(object sender, RoutedEventArgs e)
        {
            if (_busy) return;
            if (_done)
            {
                Close();
                return;
            }

            string dir;
            try
            {
                dir = InstallerCore.NormalizeInstallDir(PathBox.Text);
            }
            catch (Exception ex)
            {
                ShowError(ex.Message);
                return;
            }

            if (Directory.Exists(dir) && Directory.EnumerateFileSystemEntries(dir).Any())
            {
                bool ours = File.Exists(Path.Combine(dir, InstallerCore.AppExeName)) ||
                            string.Equals(InstallerCore.InstalledDir, dir, StringComparison.OrdinalIgnoreCase);
                if (!ours)
                {
                    ShowError("这个目录里已有其他文件，请换一个空目录，或使用默认的 Program Files\\eDonkeyEgg。");
                    return;
                }
                MessageBoxResult answer = MessageBox.Show(this,
                    "目标目录已存在，继续安装会删除旧版本的程序文件（任务、配置和已下载内容不受影响）。是否继续？",
                    "电驴蛋 安装程序", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (answer != MessageBoxResult.Yes) return;
            }

            _busy = true;
            ErrorText.Visibility = Visibility.Collapsed;
            ProgressPanel.Visibility = Visibility.Visible;
            SetInputsEnabled(false);
            InstallButton.IsEnabled = false;
            CancelButton.IsEnabled = false;
            InstallBar.Value = 0;
            StatusText.Text = "准备安装…";

            bool desktop = DesktopCheck.IsChecked == true;
            bool autostart = AutostartCheck.IsChecked == true;
            try
            {
                await Task.Run(() => InstallerCore.Install(dir, desktop, autostart, delegate(int percent, string message)
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        InstallBar.Value = Math.Max(0, Math.Min(100, percent));
                        StatusText.Text = message;
                    }));
                }));

                InstallBar.Value = 100;
                StatusText.Text = "安装完成：" + dir;
                StatusText.Foreground = new System.Windows.Media.SolidColorBrush(
                    System.Windows.Media.Color.FromRgb(4, 120, 87));
                _done = true;
                InstallButton.Content = "完成";
                InstallButton.IsEnabled = true;
                CancelButton.Visibility = Visibility.Collapsed;
                App.Log("安装完成：" + dir);
                if (LaunchCheck.IsChecked == true) InstallerCore.LaunchApp(dir);
            }
            catch (Exception ex)
            {
                App.Log("界面安装失败：" + ex);
                ShowError("安装失败：" + ex.Message);
                ProgressPanel.Visibility = Visibility.Collapsed;
                SetInputsEnabled(true);
                InstallButton.IsEnabled = true;
                CancelButton.IsEnabled = true;
            }
            finally
            {
                _busy = false;
            }
        }

        private void OnCancelClick(object sender, RoutedEventArgs e)
        {
            if (!_busy) Close();
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            if (_busy && !_done)
            {
                e.Cancel = true;
                return;
            }
            base.OnClosing(e);
        }

        private void SetInputsEnabled(bool enabled)
        {
            PathBox.IsEnabled = enabled;
            BrowseButton.IsEnabled = enabled;
            DesktopCheck.IsEnabled = enabled;
            AutostartCheck.IsEnabled = enabled;
            LaunchCheck.IsEnabled = enabled;
        }

        private void ShowError(string message)
        {
            ErrorText.Text = message;
            ErrorText.Visibility = Visibility.Visible;
        }
    }
}
