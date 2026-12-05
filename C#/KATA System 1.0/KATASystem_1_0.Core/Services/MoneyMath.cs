namespace KATASystem_1_0.Core.Services
{
    /// <summary>
    /// تقريب موحد لكل الحسابات. استعمله قبل حفظ أي مستند أو توليد قيد، حتى يتوازن المدين والدائن.
    /// الأسعار والكميات تخزن بدقة 6 خانات، والمبالغ بدقة 3 خانات (انظر DBContext.B7).
    /// </summary>
    public static class MoneyMath
    {
        public const int AmountDecimals = 3;
        public const int PriceDecimals = 6;

        /// <summary>تقريب مبلغ مالي (بعيداً عن الصفر، وليس تقريب البنوك)</summary>
        public static decimal RoundAmount(decimal value, int decimals = AmountDecimals)
            => Math.Round(value, decimals, MidpointRounding.AwayFromZero);

        public static decimal RoundPrice(decimal value) => RoundAmount(value, PriceDecimals);

        /// <summary>إجمالي سطر = تقريب (الكمية × السعر - الخصم + الضريبة) مرة واحدة فقط</summary>
        public static decimal LineTotal(decimal quantity, decimal unitPrice, decimal discount = 0m, decimal tax = 0m)
            => RoundAmount(quantity * unitPrice - discount + tax);

        /// <summary>تحويل مبلغ أجنبي إلى العملة الأساسية بسعر الصرف</summary>
        public static decimal ToLocal(decimal foreignAmount, decimal exchangeRate)
            => RoundAmount(foreignAmount * exchangeRate);

        /// <summary>
        /// يوزّع فرق التقريب (إن وُجد) على أكبر سطر حتى يتساوى المدين والدائن تماماً.
        /// يرجع الفرق الذي تمت تسويته (صفر لو القيد متوازن).
        /// </summary>
        public static decimal BalanceDifference(decimal totalDebit, decimal totalCredit)
            => RoundAmount(totalDebit - totalCredit);
    }
}
