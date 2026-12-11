using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace eDonkeyEgg
{
    /// <summary>读取应用级资源（含合并字典与主题字典里的自定义画刷）。</summary>
    internal static class Res
    {
        /// <summary>当前界面是不是深色；切换外观时由 MainWindow 同步。</summary>
        public static bool Dark { get; set; }

        public static object Get(string key)
        {
            ResourceDictionary dictionary = Application.Current.Resources;
            object themed = LookupTheme(dictionary, key, Dark ? "Dark" : "Light");
            if (themed != null) return themed;
            return Lookup(dictionary, key);
        }

        private static object LookupTheme(ResourceDictionary dictionary, string key, string themeKey)
        {
            if (dictionary == null) return null;
            object themed;
            if (dictionary.ThemeDictionaries.TryGetValue(themeKey, out themed))
            {
                ResourceDictionary themeDictionary = themed as ResourceDictionary;
                if (themeDictionary != null && themeDictionary.ContainsKey(key)) return themeDictionary[key];
            }
            foreach (ResourceDictionary merged in dictionary.MergedDictionaries)
            {
                object value = LookupTheme(merged, key, themeKey);
                if (value != null) return value;
            }
            return null;
        }

        private static object Lookup(ResourceDictionary dictionary, string key)
        {
            if (dictionary == null) return null;
            if (dictionary.ContainsKey(key)) return dictionary[key];
            foreach (ResourceDictionary merged in dictionary.MergedDictionaries)
            {
                object value = Lookup(merged, key);
                if (value != null) return value;
            }
            return null;
        }

        public static SolidColorBrush Brush(string key)
        {
            return Get(key) as SolidColorBrush;
        }
    }
}
