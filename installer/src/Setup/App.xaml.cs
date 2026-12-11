using System;
using System.IO;
using System.Windows;

namespace eDonkeyEgg.Installer
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            SetupOptions options = SetupOptions.Parse(e.Args);
            if (options.Silent)
            {
                int code = RunSilent(options);
                Shutdown(code);
                return;
            }

            MainWindow window = new MainWindow(options);
            MainWindow = window;
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            window.Show();
        }

        private static int RunSilent(SetupOptions options)
        {
            try
            {
                InstallerCore.Install(options.InstallDir, options.DesktopShortcut, options.Autostart,
                    delegate(int percent, string message) { });
                if (options.Launch) InstallerCore.LaunchApp(options.InstallDir);
                Log("静默安装完成：" + options.InstallDir);
                return 0;
            }
            catch (Exception ex)
            {
                Log("静默安装失败：" + ex);
                return 1;
            }
        }

        internal static void Log(string message)
        {
            try
            {
                string file = Path.Combine(Path.GetTempPath(), "eDonkeyEgg-setup.log");
                File.AppendAllText(file, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + message + Environment.NewLine);
            }
            catch
            {
            }
        }
    }

    internal sealed class SetupOptions
    {
        public bool Silent;
        public bool DesktopShortcut = true;
        public bool Autostart;
        public bool Launch;
        public string InstallDir = InstallerCore.DefaultInstallDir;

        public static SetupOptions Parse(string[] args)
        {
            SetupOptions options = new SetupOptions();
            if (args == null) return options;
            foreach (string raw in args)
            {
                string arg = raw ?? "";
                string lower = arg.ToLowerInvariant();
                if (lower == "/s" || lower == "--silent")
                {
                    options.Silent = true;
                }
                else if (lower == "/nodesktop" || lower == "--no-desktop")
                {
                    options.DesktopShortcut = false;
                }
                else if (lower == "/autostart" || lower == "--autostart")
                {
                    options.Autostart = true;
                }
                else if (lower == "/noautostart" || lower == "--no-autostart")
                {
                    options.Autostart = false;
                }
                else if (lower == "/nolaunch" || lower == "--no-launch")
                {
                    options.Launch = false;
                }
                else if (lower == "/launch")
                {
                    options.Launch = true;
                }
                else if (lower.StartsWith("/d=") || lower.StartsWith("/dir=") || lower.StartsWith("--dir="))
                {
                    int index = arg.IndexOf('=');
                    if (index > 0 && index < arg.Length - 1)
                    {
                        options.InstallDir = arg.Substring(index + 1).Trim().Trim('"');
                    }
                }
            }
            return options;
        }
    }
}
