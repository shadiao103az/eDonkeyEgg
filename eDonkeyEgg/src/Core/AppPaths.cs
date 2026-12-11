using System;
using System.IO;

namespace eDonkeyEgg.Core
{
    internal static class AppPaths
    {
        private static bool _ensured;

        public static string BaseDir
        {
            get { return AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'); }
        }

        public static string AppData
        {
            get
            {
                string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (string.IsNullOrEmpty(local)) local = BaseDir;
                return Path.Combine(local, "eDonkeyEgg");
            }
        }

        public static string TorrentCache { get { return Path.Combine(AppData, "torrents"); } }
        public static string Logs { get { return Path.Combine(AppData, "logs"); } }
        public static string EngineData { get { return Path.Combine(AppData, "ed2k"); } }
        public static string EngineTemp { get { return Path.Combine(EngineData, "temp"); } }
        public static string StateFile { get { return Path.Combine(AppData, "tasks.xml"); } }
        public static string DhtNodesFile { get { return Path.Combine(AppData, "dht_nodes.bin"); } }
        public static string SettingsFile { get { return Path.Combine(AppData, "settings.ini"); } }
        public static string PendingArgsFile { get { return Path.Combine(AppData, "pending-args.txt"); } }

        public static string DefaultDownload
        {
            get
            {
                string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                if (string.IsNullOrEmpty(profile)) profile = BaseDir;
                return Path.Combine(Path.Combine(profile, "Downloads"), "eDonkeyEgg");
            }
        }

        public static void Ensure()
        {
            if (_ensured) return;
            Directory.CreateDirectory(AppData);
            Directory.CreateDirectory(TorrentCache);
            Directory.CreateDirectory(Logs);
            Directory.CreateDirectory(EngineData);
            Directory.CreateDirectory(EngineTemp);
            Directory.CreateDirectory(DefaultDownload);
            _ensured = true;
        }

        public static string LoadSaveDir()
        {
            try
            {
                if (File.Exists(SettingsFile))
                {
                    string value = File.ReadAllText(SettingsFile).Trim();
                    if (!string.IsNullOrEmpty(value) && Directory.Exists(value))
                        return value;
                }
            }
            catch
            {
            }
            Directory.CreateDirectory(DefaultDownload);
            return DefaultDownload;
        }

        public static void SaveSaveDir(string path)
        {
            try
            {
                Ensure();
                File.WriteAllText(SettingsFile, path ?? "", System.Text.Encoding.UTF8);
            }
            catch
            {
            }
        }
    }
}
