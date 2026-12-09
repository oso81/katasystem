using System.Globalization;

namespace KATASystem_1_0.Core.Services
{
    /// <summary>
    /// تنسيق المبالغ للعرض فقط (الشاشات، الطباعة، PDF، Excel).
    /// يتحكم فيه إعداد <see cref="GeneralSettingKeys.ShowDecimalPlaces"/> (الافتراضي: إخفاء الأرقام العشرية).
    /// لا يغيّر القيم المخزّنة ولا الحسابات: كل الحسابات والتخزين تبقى بنوع decimal الكامل.
    /// </summary>
    public static class AmountFormat
    {
        private static volatile bool _showDecimals;

        /// <summary>يُرفع عند تغيير الإعداد ليحدّث العرض فوراً.</summary>
        public static event Action? Changed;

        /// <summary>true = خانتان عشريتان (1,500.50) ، false = بدون كسور (1,500).</summary>
        public static bool ShowDecimals
        {
            get => _showDecimals;
            set
            {
                if (_showDecimals == value) return;
                _showDecimals = value;
                Changed?.Invoke();
            }
        }

        /// <summary>صيغة .NET المناسبة للإعداد الحالي: N2 أو N0.</summary>
        public static string Pattern => _showDecimals ? "N2" : "N0";

        public static string Format(decimal value, IFormatProvider? provider = null)
            => value.ToString(Pattern, provider ?? CultureInfo.InvariantCulture);

        public static string Format(decimal? value, IFormatProvider? provider = null)
            => value.HasValue ? Format(value.Value, provider) : string.Empty;

        public static string Format(double value, IFormatProvider? provider = null)
            => Format(ToDecimalSafe(value), provider);

        /// <summary>يحوّل قيمة أي نوع رقمي إلى نص بحسب الإعداد؛ ما سواه يُرجع كنص عادي.</summary>
        public static string FormatObject(object? value, IFormatProvider? provider = null) => value switch
        {
            null => string.Empty,
            decimal d => Format(d, provider),
            double db => Format(db, provider),
            float f => Format((double)f, provider),
            int i => Format((decimal)i, provider),
            long l => Format((decimal)l, provider),
            short s => Format((decimal)s, provider),
            byte b => Format((decimal)b, provider),
            _ => Convert.ToString(value, provider ?? CultureInfo.InvariantCulture) ?? string.Empty
        };

        /// <summary>يحلّل نصاً أدخله المستخدم (فواصل آلاف، أرقام عربية-هندية، فاصلة عربية) إلى decimal.</summary>
        public static bool TryParse(string? text, out decimal value)
        {
            value = 0m;
            if (string.IsNullOrWhiteSpace(text)) return false;
            var chars = text.Trim().ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                var c = chars[i];
                if (c >= '\u0660' && c <= '\u0669') chars[i] = (char)('0' + (c - '\u0660'));
                else if (c >= '\u06F0' && c <= '\u06F9') chars[i] = (char)('0' + (c - '\u06F0'));
                else if (c == '\u066B') chars[i] = '.';   // الفاصلة العشرية العربية
                else if (c == '\u066C' || c == '\u060C') chars[i] = ',';   // فاصل الآلاف العربي
            }
            var normalized = new string(chars).Replace(",", string.Empty).Replace(" ", string.Empty);
            return decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.InvariantCulture, out value);
        }

        /// <summary>امتداد مختصر: <c>total.ToAmountString()</c>.</summary>
        public static string ToAmountString(this decimal value) => Format(value);

        public static string ToAmountString(this decimal? value) => Format(value);

        public static string ToAmountString(this double value) => Format(value);

        private static decimal ToDecimalSafe(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return 0m;
            if (value > (double)decimal.MaxValue) return decimal.MaxValue;
            if (value < (double)decimal.MinValue) return decimal.MinValue;
            return (decimal)value;
        }
    }
}
