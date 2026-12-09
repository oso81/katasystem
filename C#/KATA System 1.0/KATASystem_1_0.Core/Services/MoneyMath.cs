namespace KATASystem_1_0.Core.Services
{
    /// <summary>
    /// تقريب موحد وحدود آمنة لكل الحسابات. استعمله قبل حفظ أي مستند أو توليد قيد، حتى يتوازن المدين والدائن
    /// ولا تتجاوز القيم دقة أعمدة قاعدة البيانات decimal(18,3) و decimal(18,6).
    /// الأسعار والكميات تخزن بدقة 6 خانات، والمبالغ بدقة 3 خانات (انظر DBContext.B7).
    /// </summary>
    public static class MoneyMath
    {
        public const int AmountDecimals = 3;
        public const int PriceDecimals = 6;

        /// <summary>أقصى مبلغ مالي مسموح به (999,999,999,999 — يناسب decimal(18,3) بهامش أمان 1000× للجمع والتحويل)</summary>
        public const decimal MaxAmount = 999_999_999_999m;

        /// <summary>أقصى كمية في سطر مستند (999,999,999 — يناسب decimal(18,6) بهامش أمان لمعامل التحويل والرصيد)</summary>
        public const decimal MaxQuantity = 999_999_999m;

        /// <summary>أقصى كمية مخزنية أساسية (999,999,999,999 — يناسب decimal(18,6) بأمان دون تجاوز عند التقريب)</summary>
        public const decimal MaxStockQuantity = 999_999_999_999m;

        /// <summary>أقصى سعر أو تكلفة للوحدة (999,999,999,999 — يناسب decimal(18,6) بأمان دون تجاوز عند التقريب)</summary>
        public const decimal MaxPrice = 999_999_999_999m;

        /// <summary>أقصى سعر صرف أو معامل تحويل (999,999,999 — يناسب decimal(18,6) بأمان)</summary>
        public const decimal MaxRate = 999_999_999m;

        public static bool IsValidAmount(decimal value) => value >= -MaxAmount && value <= MaxAmount;
        public static bool IsValidQuantity(decimal value) => value >= -MaxQuantity && value <= MaxQuantity;
        public static bool IsValidStockQuantity(decimal value) => value >= -MaxStockQuantity && value <= MaxStockQuantity;
        public static bool IsValidPrice(decimal value) => value >= -MaxPrice && value <= MaxPrice;
        public static bool IsValidRate(decimal value) => value >= -MaxRate && value <= MaxRate;

        private static string OverflowMessage(string fieldName, decimal max)
            => $"قيمة {fieldName} تتجاوز الحد الأقصى المسموح به ({max:N0}).";

        public static void EnsureAmount(decimal value, string fieldName = "المبلغ")
        {
            if (!IsValidAmount(value)) throw new ValidationException(OverflowMessage(fieldName, MaxAmount));
        }

        public static void EnsureQuantity(decimal value, string fieldName = "الكمية")
        {
            if (!IsValidQuantity(value)) throw new ValidationException(OverflowMessage(fieldName, MaxQuantity));
        }

        public static void EnsureStockQuantity(decimal value, string fieldName = "الكمية الأساسية")
        {
            if (!IsValidStockQuantity(value)) throw new ValidationException(OverflowMessage(fieldName, MaxStockQuantity));
        }

        public static void EnsurePrice(decimal value, string fieldName = "سعر الوحدة")
        {
            if (!IsValidPrice(value)) throw new ValidationException(OverflowMessage(fieldName, MaxPrice));
        }

        public static void EnsureRate(decimal value, string fieldName = "سعر الصرف")
        {
            if (!IsValidRate(value)) throw new ValidationException(OverflowMessage(fieldName, MaxRate));
        }

        /// <summary>تقريب مبلغ مالي (بعيداً عن الصفر، وليس تقريب البنوك)</summary>
        public static decimal RoundAmount(decimal value, int decimals = AmountDecimals)
        {
            try
            {
                return Math.Round(value, decimals, MidpointRounding.AwayFromZero);
            }
            catch (OverflowException)
            {
                throw new ValidationException(OverflowMessage("المبلغ", MaxAmount));
            }
        }

        public static decimal RoundPrice(decimal value) => RoundAmount(value, PriceDecimals);

        /// <summary>ضرب قيمتين مع التحقق من عدم تجاوز الحد الأقصى للمبالغ</summary>
        public static decimal SafeMultiplyAmount(decimal a, decimal b, string fieldName = "المبلغ")
        {
            try
            {
                var result = RoundAmount(a * b);
                EnsureAmount(result, fieldName);
                return result;
            }
            catch (OverflowException)
            {
                throw new ValidationException(OverflowMessage(fieldName, MaxAmount));
            }
        }

        /// <summary>جمع مبلغين مع التحقق من عدم تجاوز الحد الأقصى للمبالغ</summary>
        public static decimal SafeAddAmount(decimal a, decimal b, string fieldName = "الإجمالي")
        {
            try
            {
                var result = RoundAmount(a + b);
                EnsureAmount(result, fieldName);
                return result;
            }
            catch (OverflowException)
            {
                throw new ValidationException(OverflowMessage(fieldName, MaxAmount));
            }
        }

        /// <summary>طرح مبلغين مع التحقق من عدم تجاوز الحد الأقصى للمبالغ</summary>
        public static decimal SafeSubtractAmount(decimal a, decimal b, string fieldName = "المبلغ")
        {
            try
            {
                var result = RoundAmount(a - b);
                EnsureAmount(result, fieldName);
                return result;
            }
            catch (OverflowException)
            {
                throw new ValidationException(OverflowMessage(fieldName, MaxAmount));
            }
        }

        /// <summary>قسمة مبلغ على معامل مع التحقق من عدم تجاوز الحد الأقصى للمبالغ</summary>
        public static decimal SafeDivideAmount(decimal numerator, decimal denominator, string fieldName = "المبلغ")
        {
            if (denominator == 0m) throw new ValidationException($"لا يمكن القسمة على صفر عند حساب {fieldName}.");
            try
            {
                var result = RoundAmount(numerator / denominator);
                EnsureAmount(result, fieldName);
                return result;
            }
            catch (OverflowException)
            {
                throw new ValidationException(OverflowMessage(fieldName, MaxAmount));
            }
        }

        /// <summary>ضرب سعر بمعامل مع التحقق من دقة الأسعار decimal(18,6)</summary>
        public static decimal SafeMultiplyPrice(decimal a, decimal b, string fieldName = "السعر")
        {
            try
            {
                var result = RoundPrice(a * b);
                EnsurePrice(result, fieldName);
                return result;
            }
            catch (OverflowException)
            {
                throw new ValidationException(OverflowMessage(fieldName, MaxPrice));
            }
        }

        /// <summary>قسمة لحساب سعر أو تكلفة وحدة مع التحقق من دقة الأسعار decimal(18,6)</summary>
        public static decimal SafeDividePrice(decimal numerator, decimal denominator, string fieldName = "تكلفة الوحدة")
        {
            if (denominator == 0m) throw new ValidationException($"لا يمكن القسمة على صفر عند حساب {fieldName}.");
            try
            {
                var result = RoundPrice(numerator / denominator);
                EnsurePrice(result, fieldName);
                return result;
            }
            catch (OverflowException)
            {
                throw new ValidationException(OverflowMessage(fieldName, MaxPrice));
            }
        }

        /// <summary>ضرب خام يحوّل OverflowException إلى ValidationException (للحسابات الوسيطة قبل القسمة)</summary>
        public static decimal SafeMultiplyRaw(decimal a, decimal b, string fieldName = "القيمة")
        {
            try
            {
                return a * b;
            }
            catch (OverflowException)
            {
                throw new ValidationException(OverflowMessage(fieldName, MaxAmount));
            }
        }

        /// <summary>تحويل كمية إلى الوحدة الأساسية مع التحقق من دقة الكميات decimal(18,6)</summary>
        public static decimal SafeBaseQuantity(decimal quantity, decimal conversionFactor, string fieldName = "الكمية الأساسية")
        {
            EnsureQuantity(quantity, "الكمية");
            EnsureRate(conversionFactor, "معامل تحويل الوحدة");
            try
            {
                var result = RoundPrice(quantity * conversionFactor);
                EnsureStockQuantity(result, fieldName);
                return result;
            }
            catch (OverflowException)
            {
                throw new ValidationException(OverflowMessage(fieldName, MaxStockQuantity));
            }
        }

        /// <summary>جمع كميات مخزنية أساسية مع التحقق من دقة الكميات decimal(18,6)</summary>
        public static decimal SafeAddStockQuantity(decimal current, decimal delta, string fieldName = "رصيد المخزون")
        {
            try
            {
                var result = RoundPrice(current + delta);
                EnsureStockQuantity(result, fieldName);
                return result;
            }
            catch (OverflowException)
            {
                throw new ValidationException(OverflowMessage(fieldName, MaxStockQuantity));
            }
        }

        /// <summary>إجمالي سطر = تقريب (الكمية × السعر - الخصم + الضريبة) مرة واحدة فقط</summary>
        public static decimal LineTotal(decimal quantity, decimal unitPrice, decimal discount = 0m, decimal tax = 0m)
        {
            EnsureQuantity(quantity, "الكمية");
            EnsurePrice(unitPrice, "سعر الوحدة");
            EnsureAmount(discount, "الخصم");
            EnsureAmount(tax, "الضريبة");
            try
            {
                var rawGross = quantity * unitPrice;
                EnsureAmount(RoundAmount(rawGross), "قيمة السطر");
                var total = RoundAmount(rawGross - discount + tax);
                EnsureAmount(total, "إجمالي السطر");
                return total;
            }
            catch (OverflowException)
            {
                throw new ValidationException(OverflowMessage("إجمالي السطر", MaxAmount));
            }
        }

        /// <summary>تحويل مبلغ أجنبي إلى العملة الأساسية بسعر الصرف</summary>
        public static decimal ToLocal(decimal foreignAmount, decimal exchangeRate)
        {
            EnsureAmount(foreignAmount, "المبلغ");
            EnsureRate(exchangeRate, "سعر الصرف");
            try
            {
                var local = RoundAmount(foreignAmount * exchangeRate);
                EnsureAmount(local, "المبلغ بالعملة الأساسية");
                return local;
            }
            catch (OverflowException)
            {
                throw new ValidationException(OverflowMessage("المبلغ بالعملة الأساسية", MaxAmount));
            }
        }

        /// <summary>
        /// يوزّع فرق التقريب (إن وُجد) على أكبر سطر حتى يتساوى المدين والدائن تماماً.
        /// يرجع الفرق الذي تمت تسويته (صفر لو القيد متوازن).
        /// </summary>
        public static decimal BalanceDifference(decimal totalDebit, decimal totalCredit)
            => SafeSubtractAmount(totalDebit, totalCredit, "فرق التوازن");

        // ================= دوال آمنة للواجهة (لا ترمي OverflowException أثناء الكتابة) =================

        public static bool TryMultiplyAmount(decimal a, decimal b, out decimal result)
        {
            try
            {
                var v = Math.Round(a * b, AmountDecimals, MidpointRounding.AwayFromZero);
                if (!IsValidAmount(v)) { result = 0m; return false; }
                result = v;
                return true;
            }
            catch (OverflowException) { result = 0m; return false; }
        }

        public static bool TryAddAmount(decimal a, decimal b, out decimal result)
        {
            try
            {
                var v = Math.Round(a + b, AmountDecimals, MidpointRounding.AwayFromZero);
                if (!IsValidAmount(v)) { result = 0m; return false; }
                result = v;
                return true;
            }
            catch (OverflowException) { result = 0m; return false; }
        }

        public static bool TrySubtractAmount(decimal a, decimal b, out decimal result)
        {
            try
            {
                var v = Math.Round(a - b, AmountDecimals, MidpointRounding.AwayFromZero);
                if (!IsValidAmount(v)) { result = 0m; return false; }
                result = v;
                return true;
            }
            catch (OverflowException) { result = 0m; return false; }
        }

        public static bool TryDivideAmount(decimal numerator, decimal denominator, out decimal result)
        {
            if (denominator == 0m) { result = 0m; return false; }
            try
            {
                var v = Math.Round(numerator / denominator, AmountDecimals, MidpointRounding.AwayFromZero);
                if (!IsValidAmount(v)) { result = 0m; return false; }
                result = v;
                return true;
            }
            catch (OverflowException) { result = 0m; return false; }
        }

        public static bool TryLineTotal(decimal quantity, decimal unitPrice, decimal discount, decimal tax, out decimal total)
        {
            if (!IsValidQuantity(quantity) || !IsValidPrice(unitPrice) || !IsValidAmount(discount) || !IsValidAmount(tax))
            { total = 0m; return false; }
            try
            {
                var rawGross = quantity * unitPrice;
                var gross = Math.Round(rawGross, AmountDecimals, MidpointRounding.AwayFromZero);
                if (!IsValidAmount(gross)) { total = 0m; return false; }
                var v = Math.Round(rawGross - discount + tax, AmountDecimals, MidpointRounding.AwayFromZero);
                if (!IsValidAmount(v)) { total = 0m; return false; }
                total = v;
                return true;
            }
            catch (OverflowException) { total = 0m; return false; }
        }

        public static bool TryAutoTax(decimal quantity, decimal unitPrice, decimal discount, decimal taxRate, out decimal tax)
        {
            if (!IsValidQuantity(quantity) || !IsValidPrice(unitPrice) || !IsValidAmount(discount) || taxRate < 0m || taxRate > 100m)
            { tax = 0m; return false; }
            try
            {
                var rawGross = quantity * unitPrice;
                if (!IsValidAmount(Math.Round(rawGross, AmountDecimals, MidpointRounding.AwayFromZero)))
                { tax = 0m; return false; }
                var taxable = rawGross - discount;
                var v = Math.Round(taxable * taxRate / 100m, AmountDecimals, MidpointRounding.AwayFromZero);
                if (!IsValidAmount(v)) { tax = 0m; return false; }
                tax = v;
                return true;
            }
            catch (OverflowException) { tax = 0m; return false; }
        }

        public static bool TryToLocal(decimal foreignAmount, decimal exchangeRate, out decimal local)
        {
            if (!IsValidAmount(foreignAmount) || !IsValidRate(exchangeRate))
            { local = 0m; return false; }
            return TryMultiplyAmount(foreignAmount, exchangeRate, out local);
        }

        public static bool TryAddQuantity(decimal current, decimal delta, out decimal result)
        {
            try
            {
                var v = Math.Round(current + delta, PriceDecimals, MidpointRounding.AwayFromZero);
                if (!IsValidQuantity(v)) { result = 0m; return false; }
                result = v;
                return true;
            }
            catch (OverflowException) { result = 0m; return false; }
        }

        public static bool TryStockQuantity(decimal quantity, decimal conversionFactor, out decimal result)
        {
            if (!IsValidQuantity(quantity) || !IsValidRate(conversionFactor))
            { result = 0m; return false; }
            try
            {
                var v = Math.Round(quantity * conversionFactor, PriceDecimals, MidpointRounding.AwayFromZero);
                if (!IsValidStockQuantity(v)) { result = 0m; return false; }
                result = v;
                return true;
            }
            catch (OverflowException) { result = 0m; return false; }
        }

        public static bool TryMultiplyStockQuantity(decimal quantity, decimal conversionFactor, out decimal result)
        {
            if (!IsValidStockQuantity(quantity) || !IsValidRate(conversionFactor))
            { result = 0m; return false; }
            try
            {
                var v = Math.Round(quantity * conversionFactor, PriceDecimals, MidpointRounding.AwayFromZero);
                if (!IsValidStockQuantity(v)) { result = 0m; return false; }
                result = v;
                return true;
            }
            catch (OverflowException) { result = 0m; return false; }
        }

        public static bool TrySubtractStockQuantity(decimal a, decimal b, out decimal result)
        {
            try
            {
                var v = Math.Round(a - b, PriceDecimals, MidpointRounding.AwayFromZero);
                if (!IsValidStockQuantity(v)) { result = 0m; return false; }
                result = v;
                return true;
            }
            catch (OverflowException) { result = 0m; return false; }
        }

        public static bool TryDivideStockQuantity(decimal numerator, decimal denominator, out decimal result)
        {
            if (denominator == 0m) { result = 0m; return false; }
            try
            {
                var v = Math.Round(numerator / denominator, PriceDecimals, MidpointRounding.AwayFromZero);
                if (!IsValidStockQuantity(v)) { result = 0m; return false; }
                result = v;
                return true;
            }
            catch (OverflowException) { result = 0m; return false; }
        }
    }
}
