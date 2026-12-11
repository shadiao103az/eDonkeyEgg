using System;
using System.IO;
using System.Xml.Serialization;

namespace eDonkeyEgg.Core
{
    /// <summary>关闭主窗口时的默认行为。</summary>
    public enum CloseAction
    {
        /// <summary>每次询问：后台运行 / 关闭程序。</summary>
        Ask = 0,

        /// <summary>直接最小化到托盘后台运行。</summary>
        Background = 1,

        /// <summary>直接退出程序。</summary>
        Exit = 2
    }

    /// <summary>界面外观：跟随系统 / 浅色 / 深色。</summary>
    public enum ThemeMode
    {
        System = 0,
        Light = 1,
        Dark = 2
    }

    /// <summary>用户偏好（关闭行为、剪切板监听等），存放在 %LOCALAPPDATA%\eDonkeyEgg\prefs.xml。</summary>
    public sealed class AppSettings
    {
        private static readonly object Sync = new object();
        private static AppSettings _current;

        /// <summary>关闭主窗口时：0 每次询问，1 后台运行，2 退出程序。</summary>
        public CloseAction CloseAction = CloseAction.Ask;

        /// <summary>外观：0 跟随系统，1 浅色，2 深色。</summary>
        public ThemeMode Theme = ThemeMode.System;

        /// <summary>自动读取剪切板中的 eD2k / 磁力链接并询问是否下载。</summary>
        public bool AutoClipboard = true;

        /// <summary>关闭窗口背景材质（云母 / 亚克力），改用纯色。</summary>
        public bool DisableTransparency;

        /// <summary>读取系统的“应用使用浅色主题”设置；读不到时按浅色处理。</summary>
        public static bool SystemUsesDarkTheme()
        {
            try
            {
                using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    object value = key == null ? null : key.GetValue("AppsUseLightTheme");
                    if (value is int) return (int)value == 0;
                }
            }
            catch
            {
            }
            return false;
        }

        /// <summary>系统的“透明效果”开关（设置 → 个性化 → 颜色）。读不到时按开启处理。</summary>
        public static bool SystemTransparencyEnabled()
        {
            try
            {
                using (Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    object value = key == null ? null : key.GetValue("EnableTransparency");
                    if (value is int) return (int)value != 0;
                }
            }
            catch
            {
            }
            return true;
        }

        /// <summary>按当前设置解析出实际是不是深色。</summary>
        public bool ResolveDark()
        {
            if (Theme == ThemeMode.Dark) return true;
            if (Theme == ThemeMode.Light) return false;
            return SystemUsesDarkTheme();
        }

        public static AppSettings Current
        {
            get
            {
                lock (Sync)
                {
                    if (_current == null)
                    {
                        _current = Load();
                    }
                    return _current;
                }
            }
        }

        public static string PrefsFile
        {
            get { return Path.Combine(AppPaths.AppData, "prefs.xml"); }
        }

        private static AppSettings Load()
        {
            AppSettings settings = null;
            try
            {
                if (File.Exists(PrefsFile))
                {
                    using (FileStream stream = new FileStream(PrefsFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    {
                        XmlSerializer serializer = new XmlSerializer(typeof(AppSettings));
                        settings = serializer.Deserialize(stream) as AppSettings;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error("读取偏好设置失败，改用默认值", ex);
            }
            if (settings == null) settings = new AppSettings();
            if (!Enum.IsDefined(typeof(CloseAction), settings.CloseAction)) settings.CloseAction = CloseAction.Ask;
            if (!Enum.IsDefined(typeof(ThemeMode), settings.Theme)) settings.Theme = ThemeMode.System;
            return settings;
        }

        public void Save()
        {
            try
            {
                AppPaths.Ensure();
                string tmp = PrefsFile + ".tmp";
                using (FileStream stream = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    XmlSerializer serializer = new XmlSerializer(typeof(AppSettings));
                    serializer.Serialize(stream, this);
                }
                if (File.Exists(PrefsFile)) File.Delete(PrefsFile);
                File.Move(tmp, PrefsFile);
            }
            catch (Exception ex)
            {
                Log.Error("保存偏好设置失败", ex);
            }
        }
    }
}
