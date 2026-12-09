using System;
using System.Linq;
using System.Windows;

namespace KATASystem_1_0.Views.Services
{
    public static class ThemeManager
    {
        public const int DefaultFontSize = 14;
        public const int MinFontSize = 12;
        public const int MaxFontSize = 18;

        // الحالة الحالية للمظهر والخط والقائمة الجانبية
        public static bool IsDarkMode { get; private set; }
        public static int CurrentFontSize { get; private set; } = DefaultFontSize;
        public static bool IsCompactSidebar { get; private set; }

        public static int ClampFontSize(int baseFontSize)
            => Math.Clamp(baseFontSize, MinFontSize, MaxFontSize);

        // التبديل بين الوضعين
        public static void ToggleTheme()
        {
            ApplyTheme(!IsDarkMode);
        }

        // تطبيق الوضع المحدد مع الحفاظ على حجم الخط المطبق حالياً
        public static void ApplyTheme(bool isDark)
        {
            IsDarkMode = isDark;
            RunOnUiThread(app => ApplyThemeCore(app, isDark));
        }

        // تطبيق حجم الخط ديناميكياً على موارد التطبيق وجميع النوافذ المفتوحة
        public static void ApplyFontSize(int baseFontSize)
        {
            int clamped = ClampFontSize(baseFontSize);
            CurrentFontSize = clamped;
            RunOnUiThread(app => ApplyFontSizeCore(app, clamped));
        }

        // تطبيق حالة تصغير القائمة الجانبية على جميع النوافذ الرئيسية المفتوحة
        public static void ApplyCompactSidebar(bool isCompact)
        {
            IsCompactSidebar = isCompact;
            RunOnUiThread(app => ApplyCompactSidebarCore(app, isCompact));
        }

        private static void RunOnUiThread(Action<Application> action)
        {
            if (Application.Current is not { } app)
                return;

            if (app.Dispatcher is not { } dispatcher || dispatcher.HasShutdownStarted || dispatcher.HasShutdownFinished)
                return;

            if (!dispatcher.CheckAccess())
            {
                dispatcher.Invoke(() => action(app));
                return;
            }

            action(app);
        }

        private static void ApplyThemeCore(Application app, bool isDark)
        {
            string themeName = isDark
                ? "DarkTheme.xaml"
                : "LightTheme.xaml";

            var dictionaries = app.Resources.MergedDictionaries;

            // البحث عن قاموس الوضع الحالي
            int themeIndex = dictionaries
                .Select((dictionary, index) => new { dictionary, index })
                .Where(x => x.dictionary.Source != null &&
                       (x.dictionary.Source.OriginalString.EndsWith("LightTheme.xaml", StringComparison.OrdinalIgnoreCase) ||
                        x.dictionary.Source.OriginalString.EndsWith("DarkTheme.xaml", StringComparison.OrdinalIgnoreCase)))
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

            // الحفاظ على حجم الخط الحالي بعد تبديل الثيم
            ApplyFontSizeCore(app, CurrentFontSize);
        }

        private static void ApplyFontSizeCore(Application app, int baseFontSize)
        {
            double factor = baseFontSize / (double)DefaultFontSize;
            var res = app.Resources;

            res["KataBaseFontSize"] = (double)baseFontSize;
            res["KataButtonFontSize"] = Scale(13.0, factor);
            res["KataInputFontSize"] = Scale(13.0, factor);
            res["KataLabelFontSize"] = Scale(12.5, factor);
            res["KataGridFontSize"] = Scale(12.5, factor);
            res["KataSmallFontSize"] = Scale(12.0, factor);
            res["KataCaptionFontSize"] = Scale(11.0, factor);
            res["KataMicroFontSize"] = Scale(10.5, factor);
            res["KataLargeButtonFontSize"] = Scale(14.5, factor);
            res["KataSectionTitleFontSize"] = Scale(15.0, factor);
            res["KataHeaderTitleFontSize"] = Scale(17.0, factor);
            res["KataPageTitleFontSize"] = Scale(20.0, factor);

            double heightDelta = (baseFontSize - DefaultFontSize) * 2.0;
            res["KataGridRowHeight"] = Math.Max(38.0, 44.0 + heightDelta);
            res["KataGridHeaderHeight"] = Math.Max(36.0, 42.0 + heightDelta);

            foreach (var window in app.Windows.OfType<Window>().ToList())
            {
                window.FontSize = baseFontSize;
                if (window is MainWindow mainWindow)
                {
                    mainWindow.UpdateSidebarWidthForFontSize();
                }
            }
        }

        private static void ApplyCompactSidebarCore(Application app, bool isCompact)
        {
            foreach (var mainWindow in app.Windows.OfType<MainWindow>().ToList())
            {
                mainWindow.SetSidebarCollapsed(isCompact);
            }
        }

        private static double Scale(double defaultAt14, double factor, double minValue = 9.5)
        {
            double scaled = Math.Round(defaultAt14 * factor * 2.0, MidpointRounding.AwayFromZero) / 2.0;
            return Math.Max(minValue, scaled);
        }
    }
}
