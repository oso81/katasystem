using KATASystem_1_0.Core.Models;

namespace KATASystem_1_0.Core.Services
{
    public class AuditQuery
    {
        public DateTime? From { get; set; }
        public DateTime? To { get; set; }
        public int? UserId { get; set; }
        public string? Module { get; set; }          // بادئة مفتاح الشاشة (Sales, Accounting...)
        public AuditAction? Action { get; set; }
        public string? Keyword { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 50;
    }

    public class AuditRow
    {
        public long Id { get; set; }
        public DateTime Timestamp { get; set; }
        public int? UserId { get; set; }
        public string UserName { get; set; } = string.Empty;
        public string ScreenKey { get; set; } = string.Empty;
        public AuditAction Action { get; set; }
        public string EntityName { get; set; } = string.Empty;
        public string EntityId { get; set; } = string.Empty;
        public string? Notes { get; set; }
        public string? NewValues { get; set; }
    }

    public class AuditPage
    {
        public List<AuditRow> Rows { get; set; } = new();
        public int Total { get; set; }
        public int SensitiveCount { get; set; }   // حذف + ترحيل + نسخ/استعادة + عكس
        public int FailedLogins { get; set; }
    }

    /// <summary>قراءة سجل العمليات فقط (لا تعديل ولا حذف). تتطلب صلاحية عرض سجل العمليات.</summary>
    public interface IAuditQueryService
    {
        Task<AuditPage> QueryAsync(AuditQuery q, CancellationToken ct = default);
        Task<List<AuditRow>> ExportAsync(AuditQuery q, int max, CancellationToken ct = default);
        Task<List<UserListItem>> GetUsersAsync(CancellationToken ct = default);
    }
}
