using System;
using System.IO;
using System.Reflection;

namespace eDonkeyEgg
{
    /// <summary>应用名称、版本号与“关于”页需要的固定文案。</summary>
    internal static class AppInfo
    {
        public const string DisplayName = "电驴蛋";
        public const string EnglishName = "eDonkeyEgg";
        public const string Tagline = "eD2k · BT · 磁力，一个窗口";

        /// <summary>版本号（与 csproj 的 Version 保持一致）。</summary>
        public const string Version = "2.9.1";

        /// <summary>“关于”页里的制作者署名。</summary>
        public const string AuthorLine = "本软件由B站UP主 沙雕幺零三（UID:1014355041）和BSOD-Winme(UID:1175873768)使用DeepSeek Harness制作";

        public static string VersionText
        {
            get { return "版本 " + Version; }
        }

        /// <summary>运行环境说明，显示在“关于”页底部。</summary>
        public static string RuntimeText
        {
            get
            {
                string runtime = Environment.Version.ToString();
                string os = Environment.OSVersion.Version.ToString();
                return "Windows " + os + " · .NET " + runtime + " · WinUI 3";
            }
        }

        /// <summary>README.md 的正文，编译时作为内嵌资源打进 exe。</summary>
        public static string ReadmeText
        {
            get
            {
                try
                {
                    Assembly assembly = Assembly.GetExecutingAssembly();
                    using (Stream stream = assembly.GetManifestResourceStream("README.md"))
                    {
                        if (stream != null)
                        {
                            using (StreamReader reader = new StreamReader(stream))
                            {
                                return reader.ReadToEnd();
                            }
                        }
                    }
                }
                catch
                {
                }

                // 内嵌资源缺失时，退回到发布目录里的 README.md。
                try
                {
                    string path = Path.Combine(AppContext.BaseDirectory, "README.md");
                    if (File.Exists(path)) return File.ReadAllText(path);
                }
                catch
                {
                }
                return "";
            }
        }
    }
}
