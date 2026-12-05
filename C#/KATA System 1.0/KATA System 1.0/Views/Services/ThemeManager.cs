using System;
using System.Collections.Generic;
using System.Text;
using System.Windows;

namespace KATASystem_1_0.Views.Services
{
    public static class ThemeManager
    {
        // تحديد الوضع الحالي
        public static bool IsDarkMode { get; private set; }

        // التبديل بين الوضعين
        public static void ToggleTheme()
        {
            IsDarkMode = !IsDarkMode;

            ApplyTheme(IsDarkMode);
        }

        // تطبيق الوضع المحدد
        public static void ApplyTheme(bool isDark)
        {
            string themeName = isDark
                ? "DarkTheme.xaml"
                : "LightTheme.xaml";

            var dictionaries =
                Application.Current.Resources.MergedDictionaries;

            // البحث عن قاموس الوضع الحالي
            int themeIndex = dictionaries
                .Select((dictionary, index) => new { dictionary, index })
                .Where(x => x.dictionary.Source != null &&
                       (x.dictionary.Source.OriginalString.EndsWith("LightTheme.xaml") ||
                        x.dictionary.Source.OriginalString.EndsWith("DarkTheme.xaml")))
                .Select(x => x.index)
                .FirstOrDefault(-1);

            // إنشاء قاموس الوضع الجديد
            ResourceDictionary newTheme = new ResourceDictionary
            {
                Source = new Uri(
                    $"Resources/Themes/{themeName}",
                    UriKind.Relative)
            };

            // استبدال القاموس القديم
            if (themeIndex >= 0)
            {
                dictionaries[themeIndex] = newTheme;
            }
            else
            {
                dictionaries.Insert(0, newTheme);
            }

            IsDarkMode = isDark;
        }
    }
}
