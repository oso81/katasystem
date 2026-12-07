using System.Globalization;
using System.Reflection;
using System.Windows.Data;

namespace KATASystem_1_0.Helpers
{
    /// <summary>شبكة أمان لكل ComboBox بأسلوب KataComboBoxStyle: إن لم يُحدَّد قالب عناصر يُعرض نص مقروء
    /// (DisplayName ثم Name ثم Display ثم Title ثم Text ثم ToString) ولا يظهر اسم النوع البرمجي أبداً.</summary>
    public class DisplayTextConverter : IValueConverter
    {
        private static readonly string[] Names = { "DisplayName", "Name", "Display", "FullName", "Title", "Text", "UnitName", "Label" };

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value == null) return string.Empty;
            if (value is string s) return s;
            var t = value.GetType();
            if (t.IsPrimitive || t.IsEnum || value is decimal || value is DateTime) return System.Convert.ToString(value, culture) ?? string.Empty;
            foreach (var n in Names)
            {
                var p = t.GetProperty(n, BindingFlags.Public | BindingFlags.Instance);
                if (p != null && p.GetIndexParameters().Length == 0 && p.GetValue(value) is { } v) return v.ToString() ?? string.Empty;
            }
            var str = value.ToString() ?? string.Empty;
            return str == t.ToString() ? string.Empty : str; // لا نعرض اسم النوع البرمجي
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
    }
}
