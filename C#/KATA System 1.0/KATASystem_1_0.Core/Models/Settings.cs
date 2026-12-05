using System.ComponentModel.DataAnnotations;

namespace KATASystem_1_0.Core.Models
{
    // ===== الدفعة 1: الأساس والإعدادات =====

    public class Currency
    {
        public int Id { get; set; }
        [MaxLength(10)] public string Code { get; set; } = string.Empty;
        [MaxLength(100)] public string Name { get; set; } = string.Empty;
        [MaxLength(10)] public string Symbol { get; set; } = string.Empty;
        public decimal ExchangeRate { get; set; } = 1m;   // مقابل العملة الأساسية
        public bool IsBase { get; set; }
        public bool IsActive { get; set; } = true;
    }

    /// <summary>صف واحد فقط (Id = 1): بيانات المنشأة وسياسات التشغيل والطباعة</summary>
    public class CompanySetting
    {
        public int Id { get; set; }
        [MaxLength(200)] public string CompanyName { get; set; } = string.Empty;
        [MaxLength(200)] public string? TradeName { get; set; }
        [MaxLength(300)] public string? Address { get; set; }
        [MaxLength(30)] public string? Phone { get; set; }
        [MaxLength(30)] public string? Mobile { get; set; }
        [MaxLength(150)] public string? Email { get; set; }
        [MaxLength(50)] public string? TaxNumber { get; set; }
        public int BaseCurrencyId { get; set; }
        [MaxLength(500)] public string? LogoPath { get; set; }

        // سياسات المستندات
        public bool AllowEditAfterSave { get; set; } = true;
        public bool AllowDeleteUnposted { get; set; } = true;
        public bool ConfirmBeforeDelete { get; set; } = true;
        public bool EnableAuditLog { get; set; } = true;
        public bool AllowBackDatedEntries { get; set; } = true;
        public bool PreventDuplicateNumbers { get; set; } = true;
        public bool AutoNumbering { get; set; } = true;

        // التاريخ والوقت والطباعة
        [MaxLength(30)] public string DateFormat { get; set; } = "yyyy-MM-dd";
        public bool Use24HourClock { get; set; }
        [MaxLength(200)] public string? DefaultPrinter { get; set; }
        [MaxLength(20)] public string PaperSize { get; set; } = "A4";
        public bool ShowCompanyInHeader { get; set; } = true;
        public bool ShowLogo { get; set; } = true;
        public bool PreviewBeforePrint { get; set; } = true;
        public bool IsDarkMode { get; set; }
    }

    /// <summary>إعدادات إضافية بنمط مفتاح/قيمة (جدولة النسخ الاحتياطي، إعدادات المبيعات والمشتريات...)</summary>
    public class AppSetting
    {
        public int Id { get; set; }
        [MaxLength(50)] public string Group { get; set; } = string.Empty;
        [MaxLength(100)] public string Key { get; set; } = string.Empty;
        public string? Value { get; set; }
    }

    /// <summary>الترقيم التلقائي لكل نوع مستند</summary>
    public class NumberSequence
    {
        public int Id { get; set; }
        public DocumentType DocumentType { get; set; }
        [MaxLength(10)] public string Prefix { get; set; } = string.Empty;
        public long LastNumber { get; set; }
        public int Padding { get; set; } = 6;
    }

    /// <summary>سجل العمليات. بدون مفتاح أجنبي للمستخدم عمداً حتى يبقى السجل لو انحذف المستخدم</summary>
    public class AuditLog
    {
        public long Id { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public int? UserId { get; set; }
        [MaxLength(100)] public string? UserName { get; set; }
        [MaxLength(100)] public string? ScreenKey { get; set; }
        public AuditAction Action { get; set; }
        [MaxLength(100)] public string? EntityName { get; set; }
        [MaxLength(50)] public string? EntityId { get; set; }
        public string? OldValues { get; set; }
        public string? NewValues { get; set; }
        [MaxLength(500)] public string? Notes { get; set; }
    }

    public class BackupLog
    {
        public int Id { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        [MaxLength(260)] public string FileName { get; set; } = string.Empty;
        [MaxLength(500)] public string? FilePath { get; set; }
        public long SizeBytes { get; set; }
        public BackupType Type { get; set; }
        public int? UserId { get; set; }
        [MaxLength(100)] public string? UserName { get; set; }
        [MaxLength(500)] public string? Notes { get; set; }
        public BackupStatus Status { get; set; }
        [MaxLength(500)] public string? ErrorMessage { get; set; }
    }
}
