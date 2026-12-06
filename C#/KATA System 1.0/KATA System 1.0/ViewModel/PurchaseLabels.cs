using KATASystem_1_0.Core.Models;

namespace KATASystem_1_0.ViewModel
{
    /// <summary>أسماء عربية لطرق الدفع وحالات المستند (للقوائم والعرض)</summary>
    public static class PurchaseLabels
    {
        public static readonly string[] PaymentNames = { "نقدي", "آجل", "شيك", "تحويل" };
        public static readonly string[] StatusNames = { "مسودة", "معتمدة", "مرحّلة", "ملغاة" };

        public static string Payment(PaymentMethod m) => m switch
        {
            PaymentMethod.Cash => "نقدي", PaymentMethod.Credit => "آجل", PaymentMethod.Cheque => "شيك", _ => "تحويل"
        };
        public static PaymentMethod ParsePayment(string? s) => s switch
        {
            "آجل" => PaymentMethod.Credit, "شيك" => PaymentMethod.Cheque, "تحويل" => PaymentMethod.Transfer, _ => PaymentMethod.Cash
        };
        public static string Status(DocumentStatus s) => StatusNames[(int)s];
        public static DocumentStatus? ParseStatus(string? s)
        {
            var i = Array.IndexOf(StatusNames, s);
            return i < 0 ? null : (DocumentStatus)i;
        }
    }

    /// <summary>عملة للعرض في الكومبو (الاسم المعروض = الرمز - الاسم)</summary>
    public class CurrencyOption
    {
        public int Id { get; set; }
        public string DisplayName { get; set; } = string.Empty;
        public decimal ExchangeRate { get; set; } = 1m;
        public bool IsBase { get; set; }
    }
}
