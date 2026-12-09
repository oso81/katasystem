namespace KATASystem_1_0.Core.Services
{
    public class ConnectionSettingsDto
    {
        public string ServerName { get; set; } = string.Empty;
        public string DatabaseName { get; set; } = string.Empty;
        public bool WindowsAuth { get; set; } = true;
        public string UserName { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public int ConnectTimeoutSeconds { get; set; } = 30;
        public bool Encrypt { get; set; } = true;
        public bool TrustServerCertificate { get; set; } = true;
        public bool AutoReconnect { get; set; } = true;
    }

    public class DatabaseInfo
    {
        public string ServerName { get; set; } = string.Empty;
        public string DatabaseName { get; set; } = string.Empty;
        public bool WindowsAuth { get; set; }
        public string UserName { get; set; } = string.Empty;
        public int ConnectTimeoutSeconds { get; set; } = 30;
        public bool Encrypt { get; set; } = true;
        public bool TrustServerCertificate { get; set; } = true;
        public bool AutoReconnect { get; set; } = true;
        public string Version { get; set; } = string.Empty;
        public string SizeText { get; set; } = string.Empty;
        public bool Connected { get; set; }
        public string Error { get; set; } = string.Empty;
        public DateTime? LastBackup { get; set; }
        public DateTime? LastMaintenance { get; set; }
    }

    /// <summary>إعدادات وفحص الاتصال وصيانة القاعدة (DBCC / إعادة بناء الفهارس / تقليص السجل)</summary>
    public interface IDatabaseService
    {
        Task<DatabaseInfo> GetInfoAsync(CancellationToken ct = default);
        Task<DatabaseInfo> TestConnectionAsync(ConnectionSettingsDto dto, CancellationToken ct = default);
        Task SaveConnectionAsync(ConnectionSettingsDto dto, CancellationToken ct = default);
        Task SaveAdvancedSettingsAsync(int timeoutSeconds, bool encrypt, bool trustServerCertificate, bool autoReconnect, CancellationToken ct = default);
        /// <summary>يرجع رسائل الفحص؛ قائمة فارغة = لا أخطاء.</summary>
        Task<List<string>> CheckIntegrityAsync(CancellationToken ct = default);
        Task<int> RebuildIndexesAsync(CancellationToken ct = default);
        Task<string> ShrinkLogAsync(CancellationToken ct = default);
    }
}
