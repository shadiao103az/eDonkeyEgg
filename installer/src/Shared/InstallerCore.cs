using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace eDonkeyEgg.Installer
{
    /// <summary>安装 / 卸载的公共逻辑，Setup 与 Uninstall 两个程序共用。</summary>
    internal static class InstallerCore
    {
        public const string DisplayName = "电驴蛋 eDonkeyEgg";
        public const string AppExeName = "eDonkeyEgg.exe";
        public const string UninstallerName = "Uninstall.exe";
        public const string Version = "2.9.1";
        public const string Publisher = "eDonkeyEgg";

        private const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\eDonkeyEgg";
        private const string AppPathsKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\eDonkeyEgg.exe";
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunValueName = "eDonkeyEgg";
        private const string ShortcutName = "电驴蛋.lnk";
        private const string PayloadResource = "payload.zip";

        public static string DefaultInstallDir
        {
            get
            {
                string programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
                return Path.Combine(programFiles, "eDonkeyEgg");
            }
        }

        public static string LocalDataDir
        {
            get
            {
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return Path.Combine(local, "eDonkeyEgg");
            }
        }

        public static bool IsInstalled
        {
            get
            {
                try
                {
                    using (RegistryKey key = Registry.LocalMachine.OpenSubKey(UninstallKey))
                    {
                        return key != null;
                    }
                }
                catch
                {
                    return false;
                }
            }
        }

        public static string InstalledDir
        {
            get
            {
                try
                {
                    using (RegistryKey key = Registry.LocalMachine.OpenSubKey(UninstallKey))
                    {
                        if (key != null)
                        {
                            string value = key.GetValue("InstallLocation") as string;
                            if (!string.IsNullOrEmpty(value) && Directory.Exists(value)) return value;
                        }
                    }
                }
                catch
                {
                }
                return null;
            }
        }

        /// <summary>把安装路径整理成绝对路径；拒绝盘符根目录这类危险位置。</summary>
        public static string NormalizeInstallDir(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir)) throw new ArgumentException("安装路径不能为空。");
            string full = Path.GetFullPath(dir.Trim().Trim('"'));
            full = full.TrimEnd('\\');
            if (full.Length <= 3) throw new ArgumentException("不能直接安装到磁盘根目录。");
            if (string.Equals(full, Environment.GetFolderPath(Environment.SpecialFolder.Windows), StringComparison.OrdinalIgnoreCase))
                throw new ArgumentException("不能安装到 Windows 目录。");
            return full;
        }

        public static void Install(string targetDir, bool desktopShortcut, bool autostart, Action<int, string> report)
        {
            string dir = NormalizeInstallDir(targetDir);
            Report(report, 0, "停止正在运行的电驴蛋…");
            KillProcesses(dir);

            Report(report, 2, "创建安装目录…");
            try
            {
                if (Directory.Exists(dir))
                {
                    Directory.Delete(dir, true);
                }
                Directory.CreateDirectory(dir);
            }
            catch (UnauthorizedAccessException ex)
            {
                throw new IOException("没有权限写入 " + dir + "，请用管理员身份运行安装程序。", ex);
            }

            Report(report, 4, "解压程序文件…");
            ExtractPayload(dir, report, 4, 84);

            Report(report, 86, "创建快捷方式…");
            CreateShortcuts(dir, desktopShortcut);

            Report(report, 90, autostart ? "设置开机自动启动…" : "清理开机启动项…");
            ApplyAutostart(dir, autostart);

            Report(report, 93, "写入卸载信息…");
            WriteRegistry(dir);

            Report(report, 99, "安装完成");
            Report(report, 100, "安装完成");
        }

        /// <summary>开机自启动：写/删 HKCU 的 Run 项（带 --autostart，启动后直接缩到托盘）。</summary>
        public static void ApplyAutostart(string dir, bool enable)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (key == null) return;
                    if (enable)
                    {
                        string exe = Path.Combine(dir, AppExeName);
                        key.SetValue(RunValueName, "\"" + exe + "\" --autostart");
                    }
                    else if (key.GetValue(RunValueName) != null)
                    {
                        key.DeleteValue(RunValueName, false);
                    }
                }
            }
            catch
            {
                // 注册表被策略锁住时不影响安装主体。
            }
        }

        public static bool IsAutostartEnabled
        {
            get
            {
                try
                {
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey))
                    {
                        return key != null && key.GetValue(RunValueName) != null;
                    }
                }
                catch
                {
                    return false;
                }
            }
        }

        public static void Uninstall(string dir, bool deleteUserData, Action<int, string> report)
        {
            string target = string.IsNullOrEmpty(dir) ? InstalledDir : dir;
            if (string.IsNullOrEmpty(target)) throw new InvalidOperationException("找不到电驴蛋的安装位置。");

            Report(report, 5, "停止正在运行的电驴蛋…");
            KillProcesses(target);

            Report(report, 20, "删除快捷方式…");
            RemoveShortcuts();

            Report(report, 40, "删除卸载信息…");
            RemoveRegistry();

            Report(report, 46, "清除开机启动项…");
            ApplyAutostart(target, false);

            if (deleteUserData)
            {
                Report(report, 55, "删除配置和缓存…");
                TryDeleteDirectory(LocalDataDir);
            }

            Report(report, 70, "删除程序文件…");
            Report(report, 100, "卸载完成");

            // 卸载程序自己就在安装目录里，交给系统在进程退出后再删目录。
            ScheduleDirectoryDelete(target);
        }

        public static void LaunchApp(string dir)
        {
            string exe = Path.Combine(dir, AppExeName);
            if (File.Exists(exe))
            {
                Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = dir, UseShellExecute = true });
            }
        }

        public static long DirectorySizeKb(string dir)
        {
            long total = 0;
            try
            {
                foreach (string file in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                {
                    try { total += new FileInfo(file).Length; } catch { }
                }
            }
            catch
            {
            }
            return total / 1024L;
        }

        private static void Report(Action<int, string> report, int percent, string message)
        {
            if (report != null) report(percent, message);
        }

        private static void ExtractPayload(string targetDir, Action<int, string> report, int startPercent, int endPercent)
        {
            Assembly assembly = Assembly.GetExecutingAssembly();
            using (Stream stream = assembly.GetManifestResourceStream(PayloadResource))
            {
                if (stream == null) throw new InvalidOperationException("安装包损坏：找不到内置的程序文件。");
                using (ZipArchive archive = new ZipArchive(stream, ZipArchiveMode.Read))
                {
                    long totalBytes = 0;
                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        totalBytes += Math.Max(1, entry.Length);
                    }

                    long done = 0;
                    int lastPercent = -1;
                    string root = targetDir.TrimEnd('\\') + "\\";
                    foreach (ZipArchiveEntry entry in archive.Entries)
                    {
                        string relative = entry.FullName.Replace('/', '\\');
                        if (string.IsNullOrEmpty(relative)) continue;
                        string full = Path.GetFullPath(Path.Combine(targetDir, relative));
                        if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                            throw new IOException("安装包包含非法路径：" + relative);

                        if (relative.EndsWith("\\"))
                        {
                            Directory.CreateDirectory(full);
                            continue;
                        }

                        Directory.CreateDirectory(Path.GetDirectoryName(full));
                        entry.ExtractToFile(full, true);
                        done += Math.Max(1, entry.Length);

                        int percent = (int)(startPercent + (endPercent - startPercent) * (done / (double)totalBytes));
                        if (percent != lastPercent)
                        {
                            lastPercent = percent;
                            Report(report, percent, "解压程序文件… " + percent + "%");
                        }
                    }
                }
            }
        }

        private static void CreateShortcuts(string dir, bool desktopShortcut)
        {
            string exe = Path.Combine(dir, AppExeName);
            string startMenu = Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms);
            string startLnk = Path.Combine(startMenu, ShortcutName);
            CreateShortcut(startLnk, exe, dir, "电驴蛋 · eD2k / BT / 磁力下载");

            if (desktopShortcut)
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);
                CreateShortcut(Path.Combine(desktop, ShortcutName), exe, dir, "电驴蛋 · eD2k / BT / 磁力下载");
            }
        }

        private static void RemoveShortcuts()
        {
            string[] paths = new string[]
            {
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), ShortcutName),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory), ShortcutName)
            };
            foreach (string path in paths)
            {
                try
                {
                    if (File.Exists(path)) File.Delete(path);
                }
                catch
                {
                }
            }
        }

        private static void CreateShortcut(string lnkPath, string target, string workDir, string description)
        {
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return;
                dynamic shell = Activator.CreateInstance(shellType);
                dynamic shortcut = shell.CreateShortcut(lnkPath);
                shortcut.TargetPath = target;
                shortcut.WorkingDirectory = workDir;
                shortcut.IconLocation = target + ",0";
                shortcut.Description = description;
                shortcut.Save();
                Marshal.ReleaseComObject(shortcut);
                Marshal.ReleaseComObject(shell);
            }
            catch
            {
                // 快捷方式失败不影响程序主体安装。
            }
        }

        private static void WriteRegistry(string dir)
        {
            string exe = Path.Combine(dir, AppExeName);
            string uninstaller = Path.Combine(dir, UninstallerName);
            using (RegistryKey key = Registry.LocalMachine.CreateSubKey(UninstallKey))
            {
                if (key != null)
                {
                    key.SetValue("DisplayName", DisplayName);
                    key.SetValue("DisplayVersion", Version);
                    key.SetValue("Publisher", Publisher);
                    key.SetValue("InstallLocation", dir);
                    key.SetValue("DisplayIcon", exe);
                    key.SetValue("UninstallString", "\"" + uninstaller + "\"");
                    key.SetValue("QuietUninstallString", "\"" + uninstaller + "\" /S");
                    key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                    key.SetValue("EstimatedSize", (int)Math.Min(int.MaxValue, DirectorySizeKb(dir)), RegistryValueKind.DWord);
                }
            }

            using (RegistryKey key = Registry.LocalMachine.CreateSubKey(AppPathsKey))
            {
                if (key != null)
                {
                    key.SetValue("", exe);
                    key.SetValue("Path", dir);
                }
            }
        }

        private static void RemoveRegistry()
        {
            try
            {
                Registry.LocalMachine.DeleteSubKeyTree(UninstallKey, false);
            }
            catch
            {
            }
            try
            {
                Registry.LocalMachine.DeleteSubKeyTree(AppPathsKey, false);
            }
            catch
            {
            }
        }

        private static void KillProcesses(string dir)
        {
            string root = dir.TrimEnd('\\') + "\\";
            foreach (Process process in Process.GetProcessesByName("eDonkeyEgg"))
            {
                try
                {
                    string path = process.MainModule.FileName;
                    if (!string.IsNullOrEmpty(path) && path.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                    {
                        process.Kill();
                        process.WaitForExit(3000);
                    }
                }
                catch
                {
                }
            }

            foreach (Process process in Process.GetProcessesByName("emule"))
            {
                try
                {
                    string path = process.MainModule.FileName;
                    if (!string.IsNullOrEmpty(path) &&
                        path.IndexOf(@"\eDonkeyEgg\ed2k\engine\", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        process.Kill();
                        process.WaitForExit(2000);
                    }
                }
                catch
                {
                }
            }
        }

        private static void ScheduleDirectoryDelete(string dir)
        {
            try
            {
                ProcessStartInfo info = new ProcessStartInfo("cmd.exe");
                info.Arguments = "/c timeout /t 3 /nobreak >nul & rd /s /q \"" + dir + "\"";
                info.CreateNoWindow = true;
                info.UseShellExecute = false;
                info.WindowStyle = ProcessWindowStyle.Hidden;
                Process.Start(info);
            }
            catch
            {
                try { Directory.Delete(dir, true); } catch { }
            }
        }

        private static void TryDeleteDirectory(string dir)
        {
            try
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
            catch
            {
            }
        }
    }
}
