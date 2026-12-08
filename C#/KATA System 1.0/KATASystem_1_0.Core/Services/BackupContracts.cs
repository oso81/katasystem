using KATASystem_1_0.Core.Models;

namespace KATASystem_1_0.Core.Services
{
    public class BackupResult
    {
        public string FileName { get; set; } = string.Empty;
        public string FilePath { get; set; } = string.Empty;
        public long SizeBytes { get; set; }
    }

    /// <summary>نسخ احتياطي واستعادة لقاعدة البيانات عبر SQL Server (BACKUP/RESTORE). الملفات تُكتب على جهاز الخادم نفسه.</summary>
    public interface IBackupService
    {
        /// <summary>المجلد الافتراضي لنسخ SQL Server (يملك الخادم صلاحية الكتابة فيه)، أو فارغ إن تعذر تحديده.</summary>
        Task<string> GetDefaultFolderAsync(CancellationToken ct = default);
        Task<List<BackupLog>> GetHistoryAsync(int take = 200, CancellationToken ct = default);
        /// <summary>ينشئ نسخة كاملة. يرمي ValidationException برسالة عربية عند الفشل (ويسجل الفشل في السجل).</summary>
        Task<BackupResult> CreateBackupAsync(string? folder, string? note, CancellationToken ct = default);
        /// <summary>يستعيد النسخة بعد فحصها، ويأخذ نسخة أمان قبلها. يستبدل كل البيانات الحالية.</summary>
        Task RestoreAsync(string filePath, CancellationToken ct = default);
    }
}
