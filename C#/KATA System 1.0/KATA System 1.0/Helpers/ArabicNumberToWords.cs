namespace KATASystem_1_0.Helpers
{
    /// <summary>تفقيط المبالغ المالية إلى حروف عربية سليمة للاستخدام في الفواتير وسندات القبض والصرف</summary>
    public static class ArabicNumberToWords
    {
        private static readonly string[] Ones =
        {
            "", "واحد", "اثنان", "ثلاثة", "أربعة", "خمسة", "ستة", "سبعة", "ثمانية", "تسعة",
            "عشرة", "أحد عشر", "اثنا عشر", "ثلاثة عشر", "أربعة عشر", "خمسة عشر", "ستة عشر", "سبعة عشر", "ثمانية عشر", "تسعة عشر"
        };

        private static readonly string[] Tens =
        {
            "", "عشرة", "عشرون", "ثلاثون", "أربعون", "خمسون", "ستون", "سبعون", "ثمانون", "تسعون"
        };

        private static readonly string[] Hundreds =
        {
            "", "مائة", "مائتان", "ثلاثمائة", "أربعمائة", "خمسمائة", "ستمائة", "سبعمائة", "ثمانمائة", "تسعمائة"
        };

        public static string ToArabicCurrency(decimal amount, string? currencyDisplay = null)
        {
            var abs = Math.Abs(Math.Round(amount, 2, MidpointRounding.AwayFromZero));
            long integerPart = (long)Math.Floor(abs);
            int fractionPart = (int)Math.Round((abs - integerPart) * 100m, MidpointRounding.AwayFromZero);

            var (mainUnit, subUnit) = ResolveUnits(currencyDisplay);

            string intText = integerPart == 0 ? "صفر" : ConvertNumber(integerPart);
            string result = $"{intText} {mainUnit}";

            if (fractionPart > 0)
                result += $" و{ConvertNumber(fractionPart)} {subUnit}";

            if (amount < 0) result = "سالب " + result;
            return $"فقط {result} لا غير";
        }

        /// <summary>تفقيط مختصر بدون "فقط ... لا غير" مطابق للفواتير التجارية اليمنية والخليجية</summary>
        public static string ToPlainArabicCurrency(decimal amount, string? currencyDisplay = null)
        {
            var abs = Math.Abs(Math.Round(amount, 2, MidpointRounding.AwayFromZero));
            long integerPart = (long)Math.Floor(abs);
            int fractionPart = (int)Math.Round((abs - integerPart) * 100m, MidpointRounding.AwayFromZero);

            var (mainUnit, subUnit) = ResolvePlainUnits(currencyDisplay);

            string intText = integerPart == 0 ? "صفر" : ConvertNumber(integerPart);
            string result = $"{intText} {mainUnit}";

            if (fractionPart > 0)
                result += $" و{ConvertNumber(fractionPart)} {subUnit}";

            return amount < 0 ? "سالب " + result : result;
        }

        private static (string Main, string Sub) ResolvePlainUnits(string? currencyDisplay)
        {
            var c = (currencyDisplay ?? string.Empty).Trim().ToUpperInvariant();
            if (c.Contains("USD") || c.Contains("دولار")) return ("دولار أمريكي", "سنت");
            if (c.Contains("EUR") || c.Contains("يورو")) return ("يورو", "سنت");
            if (c.Contains("EGP") || c.Contains("جنيه")) return ("جنيه مصري", "قرش");
            if (c.Contains("AED") || c.Contains("درهم")) return ("درهم إماراتي", "فلس");
            if (c.Contains("KWD") || c.Contains("JOD") || c.Contains("IQD") || c.Contains("دينار")) return ("دينار", "فلس");
            if (c.Contains("SAR") || c.Contains("سعودي")) return ("ريال سعودي", "هللة");
            if (c.Contains("YER") || c.Contains("يمني")) return ("ريال يمني", "فلس");
            return ("ريال يمني", "فلس");
        }

        private static (string Main, string Sub) ResolveUnits(string? currencyDisplay)
        {
            var c = (currencyDisplay ?? string.Empty).Trim().ToUpperInvariant();
            if (c.Contains("USD") || c.Contains("دولار")) return ("دولاراً", "سنتاً");
            if (c.Contains("EUR") || c.Contains("يورو")) return ("يورو", "سنتاً");
            if (c.Contains("EGP") || c.Contains("جنيه")) return ("جنيهاً", "قرشاً");
            if (c.Contains("AED") || c.Contains("درهم")) return ("درهماً", "فلساً");
            if (c.Contains("KWD") || c.Contains("JOD") || c.Contains("IQD") || c.Contains("دينار")) return ("ديناراً", "فلساً");
            if (c.Contains("YER") || c.Contains("يمني")) return ("ريالاً يمنياً", "فلساً");
            if (c.Contains("SAR") || c.Contains("سعودي") || c.Contains("ريال")) return ("ريالاً", "هللة");
            return ("ريالاً", "هللة");
        }

        private static string ConvertNumber(long n)
        {
            if (n == 0) return "صفر";
            var parts = new List<string>();

            long billions = n / 1_000_000_000;
            n %= 1_000_000_000;
            if (billions > 0) parts.Add(GroupWithLabel(billions, "مليار", "ملياران", "مليارات", "ملياراً"));

            long millions = n / 1_000_000;
            n %= 1_000_000;
            if (millions > 0) parts.Add(GroupWithLabel(millions, "مليون", "مليونان", "ملايين", "مليوناً"));

            long thousands = n / 1_000;
            n %= 1_000;
            if (thousands > 0) parts.Add(GroupWithLabel(thousands, "ألف", "ألفان", "آلاف", "ألفاً"));

            if (n > 0) parts.Add(ConvertUnder1000((int)n));

            return string.Join(" و", parts);
        }

        private static string GroupWithLabel(long count, string singular, string dual, string plural, string accusative)
        {
            if (count == 1) return singular;
            if (count == 2) return dual;
            if (count >= 3 && count <= 10) return $"{ConvertUnder1000((int)count)} {plural}";
            return $"{ConvertUnder1000((int)count)} {accusative}";
        }

        private static string ConvertUnder1000(int n)
        {
            var parts = new List<string>();
            int h = n / 100;
            int rem = n % 100;

            if (h > 0) parts.Add(Hundreds[h]);
            if (rem > 0)
            {
                if (rem < 20)
                {
                    parts.Add(Ones[rem]);
                }
                else
                {
                    int o = rem % 10;
                    int t = rem / 10;
                    parts.Add(o > 0 ? $"{Ones[o]} و{Tens[t]}" : Tens[t]);
                }
            }
            return string.Join(" و", parts);
        }
    }
}
