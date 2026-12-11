using System;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace eDonkeyEgg.Installer
{
    public partial class MainWindow : Window
    {
        private bool _busy;
        private bool _done;

        public MainWindow()
        {
            InitializeComponent();
            VersionText.Text = "版本 " + InstallerCore.Version;

            string dir = InstallerCore.InstalledDir;
            if (string.IsNullOrEmpty(dir))
            {
                DirText.Text = "未检测到已安装的电驴蛋。";
                UninstallButton.IsEnabled = false;
                DeleteDataCheck.IsEnabled = false;
            }
            else
            {
                DirText.Text = dir;
            }
        }

        private async void OnUninstallClick(object sender, RoutedEventArgs e)
        {
            if (_busy || _done) return;

            string dir = InstallerCore.InstalledDir;
            if (string.IsNullOrEmpty(dir)) return;

            MessageBoxResult answer = MessageBox.Show(this, "确定要卸载电驴蛋吗？", "卸载 电驴蛋",
                MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (answer != MessageBoxResult.Yes) return;

            _busy = true;
            ErrorText.Visibility = Visibility.Collapsed;
            ProgressPanel.Visibility = Visibility.Visible;
            UninstallButton.IsEnabled = false;
            CancelButton.IsEnabled = false;
            DeleteDataCheck.IsEnabled = false;
            Bar.Value = 0;
            StatusText.Text = "准备卸载…";

            bool deleteData = DeleteDataCheck.IsChecked == true;
            try
            {
                await Task.Run(() => InstallerCore.Uninstall(dir, deleteData, delegate(int percent, string message)
                {
                    Dispatcher.BeginInvoke(new Action(delegate
                    {
                        Bar.Value = Math.Max(0, Math.Min(100, percent));
                        StatusText.Text = message;
                    }));
                }));

                Bar.Value = 100;
                StatusText.Text = "卸载完成，窗口即将关闭…";
                _done = true;
                App.Log("卸载完成：" + dir);

                DispatcherTimer timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.2) };
                timer.Tick += delegate
                {
                    timer.Stop();
                    Close();
                };
                timer.Start();
            }
            catch (Exception ex)
            {
                App.Log("界面卸载失败：" + ex);
                ErrorText.Text = "卸载失败：" + ex.Message;
                ErrorText.Visibility = Visibility.Visible;
                ProgressPanel.Visibility = Visibility.Collapsed;
                UninstallButton.IsEnabled = true;
                CancelButton.IsEnabled = true;
                DeleteDataCheck.IsEnabled = true;
            }
            finally
            {
                _busy = false;
            }
        }

        private void OnCancelClick(object sender, RoutedEventArgs e)
        {
            if (!_busy && !_done) Close();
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
    }
}
