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

            bool silent = false;
            bool deleteData = false;
            string dir = null;
            foreach (string raw in e.Args ?? new string[0])
            {
                string lower = (raw ?? "").ToLowerInvariant();
                if (lower == "/s" || lower == "--silent") silent = true;
                else if (lower == "/deletedata" || lower == "--delete-data") deleteData = true;
                else if (lower.StartsWith("/d=") || lower.StartsWith("--dir="))
                {
                    int index = raw.IndexOf('=');
                    if (index > 0 && index < raw.Length - 1) dir = raw.Substring(index + 1).Trim().Trim('"');
                }
            }

            if (silent)
            {
                int code = RunSilent(dir, deleteData);
                Shutdown(code);
                return;
            }

            MainWindow window = new MainWindow();
            MainWindow = window;
            ShutdownMode = ShutdownMode.OnMainWindowClose;
            window.Show();
        }

        private static int RunSilent(string dir, bool deleteData)
        {
            try
            {
                InstallerCore.Uninstall(dir, deleteData, null);
                Log("静默卸载完成");
                return 0;
            }
            catch (Exception ex)
            {
                Log("静默卸载失败：" + ex);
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
}
