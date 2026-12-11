using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using eDonkeyEgg.Core;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace eDonkeyEgg
{
    public partial class App : Application
    {
        private MainWindow _window;

        public App()
        {
            Log.Info("App: 启动 pid=" + Environment.ProcessId);
            InitializeComponent();
            // 外观：显式浅色 / 深色时先定好应用级主题（云母的着色也跟着它走）；
            // 跟随系统时保持默认，由 MainWindow 按 Root.RequestedTheme 实时切换。
            ThemeMode theme = AppSettings.Current.Theme;
            if (theme == ThemeMode.Light) RequestedTheme = ApplicationTheme.Light;
            else if (theme == ThemeMode.Dark) RequestedTheme = ApplicationTheme.Dark;
            Log.Info("外观设置：" + theme + "，应用主题=" + RequestedTheme);
            UnhandledException += (sender, args) =>
            {
                try
                {
                    Log.Error("未处理异常", args.Exception);
                }
                catch
                {
                }
            };
        }

        protected override void OnLaunched(LaunchActivatedEventArgs args)
        {
            string[] initialArgs = Environment.GetCommandLineArgs().Skip(1).ToArray();

            if (!SingleInstance.TryAcquire())
            {
                // 已有实例：把参数交给它（比如“打开方式”里再打开一个种子），然后自己退出。
                SingleInstance.SignalExisting(initialArgs);
                Exit();
                return;
            }

            SynchronizationContext.SetSynchronizationContext(
                new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread()));

            // 开机自启动时直接待在托盘里，不弹窗口。
            bool startHidden = HasSwitch(initialArgs, "--autostart") || HasSwitch(initialArgs, "--background");

            _window = new MainWindow(initialArgs, startHidden);
            _window.Activate();

            SingleInstance.Listen(DispatcherQueue.GetForCurrentThread(), forwarded =>
            {
                if (_window != null) _window.HandleExternalLaunch(forwarded);
            });
        }

        private static bool HasSwitch(IEnumerable<string> args, string name)
        {
            if (args == null) return false;
            foreach (string arg in args)
            {
                if (string.Equals(arg, name, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }
    }
}
