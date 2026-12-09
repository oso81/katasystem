using KATASystem_1_0.Core.Models;

namespace KATASystem_1_0.Core.Services
{
    public class BackupResult
    {
        public string FileName { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
        public long SizeBytes { get; set; }
        public List<string> Warnings { get; set; } = new();
    }

    public class BackupSettingsDto
    {
        public string PrimaryPath { get; set; } = string.Empty;
        public string SecondaryPath { get; set; } = string.Empty;
        public bool Compress { get; set; }
        /// <summary>0 = بلا حد. وإلا يُحذف الأقدم من ملفات النسخ المسجلة في المجلد الأساسي.</summary>
        public int MaxCopies { get; set; }
        public bool EnableAutoBackup { get; set; }
        public bool BackupOnExit { get; set; }
        public bool AlertOnBackupFailure { get; set; } = true;
        public string Frequency { get; set; } = "يدوي فقط";
    }

    /// <summary>نسخ احتياطي واستعادة لقاعدة البيانات عبر SQL Server (BACKUP/RESTORE). الملفات تُكتب على جهاز الخادم نفسه.</summary>
    public interface IBackupService
    {
        /// <summary>المجلد الافتراضي لنسخ SQL Server (يملك الخادم صلاحية الكتابة فيه)، أو فارغ إن تعذر تحديده.</summary>
        Task<string> GetDefaultFolderAsync(CancellationToken ct = default);
        Task<List<BackupLog>> GetHistoryAsync(int take = 200, CancellationToken ct = default);
        /// <summary>ينشئ نسخة كاملة. يرمي ValidationException برسالة عربية عند الفشل (ويسجل الفشل في السجل).</summary>
        Task<BackupResult> CreateBackupAsync(string? folder, string? note, CancellationToken ct = default);
        /// <summary>ينفّذ نسخة احتياطية تلقائية (مجدولة أو عند الإغلاق) إن كانت مفعّلة في الإعدادات.</summary>
        Task<BackupResult?> TryRunAutomaticBackupAsync(string reason, bool forceRun = false, CancellationToken ct = default);
        /// <summary>يستعيد النسخة بعد فحصها، ويأخذ نسخة أمان قبلها. يستبدل كل البيانات الحالية.</summary>
        Task RestoreAsync(string filePath, CancellationToken ct = default);
        Task<BackupSettingsDto> GetSettingsAsync(CancellationToken ct = default);
        Task SaveSettingsAsync(BackupSettingsDto s, CancellationToken ct = default);
    }
}
