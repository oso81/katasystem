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
