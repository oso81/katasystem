using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using KATASystem_1_0.Core.Services;

namespace KATASystem_1_0.Helpers
{
    /// <summary>
    /// محوّل WPF لعرض المبالغ بحسب إعداد «إظهار الأرقام العشرية».
    /// للعرض فقط: الاتجاه المعاكس يحلّل ما كتبه المستخدم إلى decimal كامل بدون أي تقريب.
    /// </summary>
    [ValueConversion(typeof(decimal), typeof(string))]
    public sealed class AmountConverter : IValueConverter
    {
        public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
            => AmountFormat.FormatObject(value, CultureInfo.InvariantCulture);

        public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        {
            var text = value as string;
            var target = Nullable.GetUnderlyingType(targetType) ?? targetType;

            if (string.IsNullOrWhiteSpace(text))
                return target == typeof(decimal) ? 0m : (Nullable.GetUnderlyingType(targetType) != null ? null : Binding.DoNothing);

            if (!AmountFormat.TryParse(text, out var parsed)) return Binding.DoNothing;

            if (target == typeof(decimal)) return parsed;
            if (target == typeof(double)) return (double)parsed;
            if (target == typeof(int)) return (int)Math.Round(parsed, MidpointRounding.AwayFromZero);
            if (target == typeof(long)) return (long)Math.Round(parsed, MidpointRounding.AwayFromZero);
            if (target == typeof(float)) return (float)parsed;
            return parsed;
        }
    }

    /// <summary>تحديث فوري لكل النصوص المعروضة المرتبطة بـ <see cref="AmountConverter"/> بعد تغيير الإعداد.</summary>
    public static class AmountDisplay
    {
        private static bool _hooked;

        /// <summary>يربط تغيير الإعداد بتحديث كل النوافذ المفتوحة (يُستدعى مرة واحدة عند بدء التطبيق).</summary>
        public static void Hook()
        {
            if (_hooked) return;
            _hooked = true;
            AmountFormat.Changed += () =>
            {
                var app = Application.Current;
                if (app == null) return;
                app.Dispatcher.BeginInvoke(new Action(RefreshOpenWindows), System.Windows.Threading.DispatcherPriority.Background);
            };
        }

        public static void RefreshOpenWindows()
        {
            var app = Application.Current;
            if (app == null) return;
            foreach (Window w in app.Windows)
            {
                try { Refresh(w); } catch { /* لا نوقف التحديث بسبب عنصر واحد */ }
            }
        }

        private static void Refresh(DependencyObject root)
        {
            Update(root);
            int count = root is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetChildrenCount(root) : 0;
            for (int i = 0; i < count; i++) Refresh(VisualTreeHelper.GetChild(root, i));

            if (root is ContentControl cc && cc.Content is DependencyObject co && VisualTreeHelper.GetParent(co) == null)
                Refresh(co);
        }

        private static void Update(DependencyObject d)
        {
            if (d is TextBlock) Touch(d, TextBlock.TextProperty);
            else if (d is TextBox) Touch(d, TextBox.TextProperty);
            else if (d is Run) Touch(d, Run.TextProperty);
        }

        private static void Touch(DependencyObject d, DependencyProperty p)
        {
            if (BindingOperations.GetBindingExpression(d, p) is { ParentBinding.Converter: AmountConverter } be)
            {
                // لا نكتب فوق نص يحرره المستخدم الآن
                if (d is TextBox tb && tb.IsKeyboardFocused && !tb.IsReadOnly) return;
                be.UpdateTarget();
            }
        }
    }
}
