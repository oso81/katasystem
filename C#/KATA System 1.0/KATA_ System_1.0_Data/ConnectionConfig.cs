using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using KATASystem_1_0.Core.Services;
using Microsoft.Data.SqlClient;

namespace KATA__System_1._0_Data
{
    /// <summary>
    /// إدارة سلسلة الاتصال الخارجية وحفظها في %LocalAppData%\KATA_ERP\connection.json
    /// مع تشفير كلمة مرور SQL Server باستخدام Windows DPAPI (CurrentUser).
    /// </summary>
    public static class ConnectionConfig
    {
        private static readonly object Sync = new();
        private static string? _cachedConnectionString;

        private sealed class StoredConfig
        {
            public string ServerName { get; set; } = @".\SQLEXPRESS";
            public string DatabaseName { get; set; } = "kata";
            public bool WindowsAuth { get; set; } = true;
            public string UserName { get; set; } = string.Empty;
            public string EncryptedPassword { get; set; } = string.Empty;
            public int ConnectTimeoutSeconds { get; set; } = 30;
            public bool Encrypt { get; set; } = true;
            public bool TrustServerCertificate { get; set; } = true;
            public bool AutoReconnect { get; set; } = true;
        }

        public static string ConfigFilePath =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KATA_ERP", "connection.json");

        public static string GetConnectionString()
        {
            lock (Sync)
            {
                if (!string.IsNullOrWhiteSpace(_cachedConnectionString))
                    return _cachedConnectionString;

                var dto = Load();
                _cachedConnectionString = BuildConnectionString(dto);
                return _cachedConnectionString;
            }
        }

        public static ConnectionSettingsDto Load()
        {
            try
            {
                if (File.Exists(ConfigFilePath))
                {
                    var json = File.ReadAllText(ConfigFilePath, Encoding.UTF8);
                    var cfg = JsonSerializer.Deserialize<StoredConfig>(json);
                    if (cfg != null && !string.IsNullOrWhiteSpace(cfg.ServerName) && !string.IsNullOrWhiteSpace(cfg.DatabaseName))
                    {
                        return new ConnectionSettingsDto
                        {
                            ServerName = cfg.ServerName,
                            DatabaseName = cfg.DatabaseName,
                            WindowsAuth = cfg.WindowsAuth,
                            UserName = cfg.UserName ?? string.Empty,
                            Password = cfg.WindowsAuth ? string.Empty : Unprotect(cfg.EncryptedPassword),
                            ConnectTimeoutSeconds = cfg.ConnectTimeoutSeconds is >= 5 and <= 300 ? cfg.ConnectTimeoutSeconds : 30,
                            Encrypt = cfg.Encrypt,
                            TrustServerCertificate = cfg.TrustServerCertificate,
                            AutoReconnect = cfg.AutoReconnect
                        };
                    }
                }
            }
            catch { /* الرجوع للإعداد الافتراضي عند تلف الملف */ }

            var b = new SqlConnectionStringBuilder(DBContext.DefaultConnectionString);
            return new ConnectionSettingsDto
            {
                ServerName = b.DataSource,
                DatabaseName = b.InitialCatalog,
                WindowsAuth = b.IntegratedSecurity,
                UserName = b.IntegratedSecurity ? string.Empty : b.UserID,
                Password = b.IntegratedSecurity ? string.Empty : b.Password,
                ConnectTimeoutSeconds = b.ConnectTimeout is >= 5 and <= 300 ? b.ConnectTimeout : 30,
                Encrypt = b.Encrypt,
                TrustServerCertificate = b.TrustServerCertificate,
                AutoReconnect = b.ConnectRetryCount > 0
            };
        }

        public static string BuildConnectionString(ConnectionSettingsDto dto, int? connectTimeoutSeconds = null)
        {
            var server = (dto.ServerName ?? string.Empty).Trim();
            var db = (dto.DatabaseName ?? string.Empty).Trim();
            if (server.Length == 0) throw new ValidationException("اسم السيرفر مطلوب.");
            if (db.Length == 0) throw new ValidationException("اسم قاعدة البيانات مطلوب.");

            var timeout = connectTimeoutSeconds ?? (dto.ConnectTimeoutSeconds is >= 5 and <= 300 ? dto.ConnectTimeoutSeconds : 30);
            var b = new SqlConnectionStringBuilder
            {
                DataSource = server,
                InitialCatalog = db,
                Encrypt = dto.Encrypt,
                TrustServerCertificate = dto.TrustServerCertificate,
                IntegratedSecurity = dto.WindowsAuth,
                ConnectTimeout = timeout,
                ConnectRetryCount = dto.AutoReconnect ? 3 : 0,
                ConnectRetryInterval = dto.AutoReconnect ? 5 : 1
            };

            if (!dto.WindowsAuth)
            {
                var user = (dto.UserName ?? string.Empty).Trim();
                if (user.Length == 0) throw new ValidationException("اسم مستخدم SQL Server مطلوب عند اختيار مصادقة SQL.");
                b.UserID = user;
                b.Password = dto.Password ?? string.Empty;
            }

            return b.ConnectionString;
        }

        public static void Save(ConnectionSettingsDto dto)
        {
            var cs = BuildConnectionString(dto);
            var dir = Path.GetDirectoryName(ConfigFilePath)!;
            Directory.CreateDirectory(dir);

            var cfg = new StoredConfig
            {
                ServerName = dto.ServerName.Trim(),
                DatabaseName = dto.DatabaseName.Trim(),
                WindowsAuth = dto.WindowsAuth,
                UserName = dto.WindowsAuth ? string.Empty : (dto.UserName ?? string.Empty).Trim(),
                EncryptedPassword = dto.WindowsAuth ? string.Empty : Protect(dto.Password ?? string.Empty),
                ConnectTimeoutSeconds = dto.ConnectTimeoutSeconds is >= 5 and <= 300 ? dto.ConnectTimeoutSeconds : 30,
                Encrypt = dto.Encrypt,
                TrustServerCertificate = dto.TrustServerCertificate,
                AutoReconnect = dto.AutoReconnect
            };

            var json = JsonSerializer.Serialize(cfg, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(ConfigFilePath, json, Encoding.UTF8);

            lock (Sync)
            {
                _cachedConnectionString = cs;
            }
            SqlConnection.ClearAllPools();
        }

        // ---------- Windows DPAPI (crypt32.dll) لحماية كلمة المرور محلياً بدون حزم إضافية ----------
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DATA_BLOB
        {
            public int cbData;
            public IntPtr pbData;
        }

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CryptProtectData(
            ref DATA_BLOB pDataIn, string? szDataDescr, IntPtr pOptionalEntropy,
            IntPtr pvReserved, IntPtr pPromptStruct, int dwFlags, out DATA_BLOB pDataOut);

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CryptUnprotectData(
            ref DATA_BLOB pDataIn, IntPtr ppszDataDescr, IntPtr pOptionalEntropy,
            IntPtr pvReserved, IntPtr pPromptStruct, int dwFlags, out DATA_BLOB pDataOut);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr LocalFree(IntPtr hMem);

        private static string Protect(string plain)
        {
            if (string.IsNullOrEmpty(plain)) return string.Empty;
            var raw = Encoding.UTF8.GetBytes(plain);
            if (!OperatingSystem.IsWindows()) return Convert.ToBase64String(raw);

            var inBlob = new DATA_BLOB { cbData = raw.Length, pbData = Marshal.AllocHGlobal(raw.Length) };
            try
            {
                Marshal.Copy(raw, 0, inBlob.pbData, raw.Length);
                if (!CryptProtectData(ref inBlob, "KATA_ERP_SQL", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, out var outBlob))
                    throw new InvalidOperationException("تعذر تشفير كلمة مرور الاتصال.");
                try
                {
                    var enc = new byte[outBlob.cbData];
                    Marshal.Copy(outBlob.pbData, enc, 0, outBlob.cbData);
                    return Convert.ToBase64String(enc);
                }
                finally { LocalFree(outBlob.pbData); }
            }
            finally { Marshal.FreeHGlobal(inBlob.pbData); }
        }

        private static string Unprotect(string? cipher)
        {
            if (string.IsNullOrWhiteSpace(cipher)) return string.Empty;
            try
            {
                var enc = Convert.FromBase64String(cipher);
                if (!OperatingSystem.IsWindows()) return Encoding.UTF8.GetString(enc);

                var inBlob = new DATA_BLOB { cbData = enc.Length, pbData = Marshal.AllocHGlobal(enc.Length) };
                try
                {
                    Marshal.Copy(enc, 0, inBlob.pbData, enc.Length);
                    if (!CryptUnprotectData(ref inBlob, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, out var outBlob))
                        return string.Empty;
                    try
                    {
                        var plain = new byte[outBlob.cbData];
                        Marshal.Copy(outBlob.pbData, plain, 0, outBlob.cbData);
                        return Encoding.UTF8.GetString(plain);
                    }
                    finally { LocalFree(outBlob.pbData); }
                }
                finally { Marshal.FreeHGlobal(inBlob.pbData); }
            }
            catch { return string.Empty; }
        }
    }
}
