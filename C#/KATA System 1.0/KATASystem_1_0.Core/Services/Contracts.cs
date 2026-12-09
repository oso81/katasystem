using KATASystem_1_0.Core.Models;

namespace KATASystem_1_0.Core.Services
{
    /// <summary>المستخدم الحالي المسجّل دخوله (يُملأ عند تسجيل الدخول، ويستعمله سجل العمليات والصلاحيات)</summary>
    public interface ICurrentUser
    {
        int? Id { get; }
        string? UserName { get; }
        void Set(int id, string userName);
        void Clear();
    }

    /// <summary>ترقيم المستندات. خدمة مستقلة وآمنة عند الاستعمال المتزامن (قفل UPDLOCK داخل معاملة)، وليست داخل الـViewModel.</summary>
    public interface ISequenceService
    {
        /// <summary>يحجز الرقم التالي ويرجعه منسّقاً (مثال: PI-000124). كل استدعاء يستهلك رقماً.</summary>
        Task<string> NextNumberAsync(DocumentType type, CancellationToken ct = default);

        /// <summary>يعرض الرقم التالي دون حجزه (للعرض في الشاشة فقط)</summary>
        Task<string> PeekNextNumberAsync(DocumentType type, CancellationToken ct = default);

        string Format(string prefix, long number, int padding);
    }

    /// <summary>سجل العمليات (AuditLog). يحترم إعداد EnableAuditLog.</summary>
    public interface IAuditService
    {
        Task LogAsync(AuditAction action, string? screenKey, string? entityName, string? entityId,
                      string? oldValues = null, string? newValues = null, string? notes = null, bool force = false);
        // force=true: يُسجَّل الحدث حتى لو كان سجل العمليات معطلاً (أحداث الأمان وتغيير إعداد السجل نفسه)
    }

    /// <summary>مفاتيح AppSettings (المجموعة General) للإعدادات التي لا يوجد لها عمود في CompanySetting</summary>
    public static class GeneralSettingKeys
    {
        public const string Group = "General";
        public const string NotifyLowStock = "NotifyLowStock";
        public const string NotifyOutOfStock = "NotifyOutOfStock";
        public const string NotifyExpiringItems = "NotifyExpiringItems";
        public const string NotifyUnpostedDocs = "NotifyUnpostedDocs";
        public const string NotifyFiscalYearEnd = "NotifyFiscalYearEnd";
        public const string NotifyUnbalancedJournals = "NotifyUnbalancedJournals";
        public const string NotifyFailedLogins = "NotifyFailedLogins";
        public const string NotifyPermissionChanges = "NotifyPermissionChanges";
        public const string NotifyBackupFailure = "NotifyBackupFailure";
        public const string IncludeFiscalYear = "IncludeFiscalYear";
        public const string ResetNumberingYearly = "ResetNumberingYearly";
        public const string FontSize = "FontSize";
        public const string CompactSidebar = "CompactSidebar";
        /// <summary>إظهار الأرقام العشرية في المبالغ (Boolean، الافتراضي false = إخفاء). للعرض والتنسيق فقط.</summary>
        public const string ShowDecimalPlaces = "ShowDecimalPlaces";
    }

    /// <summary>مفاتيح AppSettings لإعدادات المستودعات والباركود</summary>
    public static class WarehouseSettingKeys
    {
        public const string Group = "Warehouse";
        public const string AllowMultipleWarehouses = "AllowMultipleWarehouses";
        public const string RequireWarehouseOnDocs = "RequireWarehouseOnDocs";
        public const string DefaultWarehouseId = "DefaultWarehouseId";
        public const string ValuationMethod = "ValuationMethod";
        public const string AllowNegativeStock = "AllowNegativeStock";
        public const string AllowFractionalQuantities = "AllowFractionalQuantities";
        public const string AllowMultiUnits = "AllowMultiUnits";
        public const string EnableStockLimits = "EnableStockLimits";
        public const string EnableExpiryAlerts = "EnableExpiryAlerts";
        public const string ExpiryAlertDays = "ExpiryAlertDays";
        public const string EnableBarcodeSystem = "EnableBarcodeSystem";
        public const string AutoGenerateBarcode = "AutoGenerateBarcode";
        public const string AllowManualBarcode = "AllowManualBarcode";
        public const string AllowMultipleBarcodes = "AllowMultipleBarcodes";
        public const string PreventDuplicateBarcode = "PreventDuplicateBarcode";
        public const string InternalBarcodeType = "InternalBarcodeType";
        public const string CommercialBarcodeType = "CommercialBarcodeType";
        public const string BarcodePrefix = "BarcodePrefix";
        public const string BarcodeStartNumber = "BarcodeStartNumber";
        public const string BarcodeDigits = "BarcodeDigits";
        public const string LabelSize = "LabelSize";
        public const string ShowItemNameOnLabel = "ShowItemNameOnLabel";
        public const string ShowItemCodeOnLabel = "ShowItemCodeOnLabel";
        public const string ShowPriceOnLabel = "ShowPriceOnLabel";
    }

    /// <summary>مفاتيح AppSettings لإعدادات المبيعات والمشتريات</summary>
    public static class TradeSettingKeys
    {
        public const string Group = "Trade";
        public const string DefaultPurchaseWarehouseId = "DefaultPurchaseWarehouseId";
        public const string RequireSupplierOnPurchase = "RequireSupplierOnPurchase";
        public const string AutoUpdateLastPurchasePrice = "AutoUpdateLastPurchasePrice";
        public const string DefaultSalesWarehouseId = "DefaultSalesWarehouseId";
        public const string DefaultCustomerId = "DefaultCustomerId";
        public const string RequireCustomerOnCreditSale = "RequireCustomerOnCreditSale";
        public const string WarnOnCreditLimitExceeded = "WarnOnCreditLimitExceeded";
        public const string AllowItemDiscount = "AllowItemDiscount";
        public const string AllowInvoiceDiscount = "AllowInvoiceDiscount";
        public const string AllowEditSalePrice = "AllowEditSalePrice";
        public const string AllowSellBelowCost = "AllowSellBelowCost";
        public const string MaxDiscountPercent = "MaxDiscountPercent";
        public const string DefaultTaxPercent = "DefaultTaxPercent";
        public const string RequireOriginalInvoiceForReturn = "RequireOriginalInvoiceForReturn";
        public const string PreventReturnExceedingOriginalQty = "PreventReturnExceedingOriginalQty";
    }

    public class ValidationException : Exception
    {
        public ValidationException(string message) : base(message) { }
    }

    public interface ISettingsService
    {
        Task<CompanySetting> GetCompanyAsync(CancellationToken ct = default);
        /// <summary>يحفظ إعدادات المنشأة بعد التحقق. يرمي ValidationException برسالة عربية عند الخطأ.</summary>
        Task SaveCompanyAsync(CompanySetting company, CancellationToken ct = default);

        Task<Dictionary<string, string>> GetGroupAsync(string group, CancellationToken ct = default);
        Task SaveGroupAsync(string group, IDictionary<string, string> values, CancellationToken ct = default);

        Task<List<Currency>> GetActiveCurrenciesAsync(CancellationToken ct = default);
        Task<List<NumberSequence>> GetSequencesAsync(CancellationToken ct = default);
        /// <summary>يحفظ البادئة وعدد الخانات والرقم الأخير. لا يسمح بإرجاع الرقم للخلف (يسبب تكرار أرقام).</summary>
        Task SaveSequencesAsync(IEnumerable<NumberSequence> sequences, CancellationToken ct = default);
    }
}
