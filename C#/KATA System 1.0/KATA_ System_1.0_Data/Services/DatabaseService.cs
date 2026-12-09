using KATA__System_1._0_Data;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace KATASystem_1_0_Data.Services
{
    public class DatabaseService : IDatabaseService
    {
        private const string ConnScreen = "Database.Connection";
        private const string MaintScreen = "Database.Maintenance";
        private const string Group = "Database";
        private const string LastKey = "LastMaintenance";
        private static readonly SemaphoreSlim Gate = new(1, 1);
        private readonly IDbContextFactory<DBContext> _factory;
        private readonly IPermissionService _perm;
        private readonly IAuditService _audit;
        private readonly ISettingsService _settings;

        public DatabaseService(IDbContextFactory<DBContext> factory, IPermissionService perm, IAuditService audit, ISettingsService settings)
        { _factory = factory; _perm = perm; _audit = audit; _settings = settings; }

        private void Need(string screen, PermissionAction a, string msg) { if (!_perm.Can(screen, a)) throw new ValidationException(msg); }
        private static string DbName => new SqlConnectionStringBuilder(DBContext.CurrentConnectionString).InitialCatalog;
        private static string Q(string n) => "[" + n.Replace("]", "]]") + "]";

        public async Task<DatabaseInfo> GetInfoAsync(CancellationToken ct = default)
        {
            if (!_perm.Can(ConnScreen, PermissionAction.View) && !_perm.Can(MaintScreen, PermissionAction.View))
                throw new ValidationException("ليست لديك صلاحية عرض حالة الاتصال وقاعدة البيانات.");
            var cfg = ConnectionConfig.Load();
            var info = new DatabaseInfo
            {
                ServerName = cfg.ServerName,
                DatabaseName = cfg.DatabaseName,
                WindowsAuth = cfg.WindowsAuth,
                UserName = cfg.WindowsAuth ? string.Empty : cfg.UserName,
                ConnectTimeoutSeconds = cfg.ConnectTimeoutSeconds,
                Encrypt = cfg.Encrypt,
                TrustServerCertificate = cfg.TrustServerCertificate,
                AutoReconnect = cfg.AutoReconnect
            };
            try
            {
                await using var db = await _factory.CreateDbContextAsync(ct);
                var cn = db.Database.GetDbConnection();
                await cn.OpenAsync(ct);
                await using var cmd = cn.CreateCommand();
                cmd.CommandText = "SELECT CAST(SERVERPROPERTY('ProductVersion') AS nvarchar(50)) + N' ' + CAST(SERVERPROPERTY('Edition') AS nvarchar(100)), (SELECT SUM(CAST(size AS bigint)) * 8 / 1024 FROM sys.database_files)";
                await using var r = await cmd.ExecuteReaderAsync(ct);
                if (await r.ReadAsync(ct)) { info.Version = r.GetString(0); info.SizeText = r.IsDBNull(1) ? "-" : $"{r.GetInt64(1):N0} MB"; }
                info.Connected = true;
            }
            catch (Exception ex) { info.Connected = false; info.Error = ex.GetBaseException().Message; }
            try
            {
                await using var db = await _factory.CreateDbContextAsync(ct);
                info.LastBackup = await db.BackupLogs.AsNoTracking().Where(x => x.Status == BackupStatus.Success && x.Type != BackupType.Restore).OrderByDescending(x => x.CreatedAt).Select(x => (DateTime?)x.CreatedAt).FirstOrDefaultAsync(ct);
                var g = await _settings.GetGroupAsync(Group, ct);
                if (g.TryGetValue(LastKey, out var v) && DateTime.TryParse(v, out var d)) info.LastMaintenance = d;
            }
            catch { /* الملخص اختياري */ }
            return info;
        }

        public async Task<DatabaseInfo> TestConnectionAsync(ConnectionSettingsDto dto, CancellationToken ct = default)
        {
            Need(ConnScreen, PermissionAction.View, "ليست لديك صلاحية اختبار الاتصال بقاعدة البيانات.");
            var cs = ConnectionConfig.BuildConnectionString(dto, connectTimeoutSeconds: 5);
            var info = new DatabaseInfo
            {
                ServerName = dto.ServerName.Trim(),
                DatabaseName = dto.DatabaseName.Trim(),
                WindowsAuth = dto.WindowsAuth,
                UserName = dto.WindowsAuth ? string.Empty : dto.UserName.Trim()
            };
            try
            {
                await using var cn = new SqlConnection(cs);
                await cn.OpenAsync(ct);
                await using var cmd = cn.CreateCommand();
                cmd.CommandText = "SELECT CAST(SERVERPROPERTY('ProductVersion') AS nvarchar(50)) + N' ' + CAST(SERVERPROPERTY('Edition') AS nvarchar(100)), (SELECT SUM(CAST(size AS bigint)) * 8 / 1024 FROM sys.database_files)";
                await using var r = await cmd.ExecuteReaderAsync(ct);
                if (await r.ReadAsync(ct)) { info.Version = r.GetString(0); info.SizeText = r.IsDBNull(1) ? "-" : $"{r.GetInt64(1):N0} MB"; }
                info.Connected = true;
            }
            catch (Exception ex)
            {
                info.Connected = false;
                info.Error = ex.GetBaseException().Message;
            }
            return info;
        }

        public async Task SaveConnectionAsync(ConnectionSettingsDto dto, CancellationToken ct = default)
        {
            Need(ConnScreen, PermissionAction.Edit, "ليست لديك صلاحية تعديل إعدادات الاتصال بقاعدة البيانات.");
            var test = await TestConnectionAsync(dto, ct);
            if (!test.Connected)
                throw new ValidationException("تعذر الاتصال بالإعدادات المدخلة قبل الحفظ:\n" + test.Error);

            ConnectionConfig.Save(dto);
            try
            {
                await _audit.LogAsync(AuditAction.Update, ConnScreen, "DatabaseConnection", dto.DatabaseName.Trim(), null,
                    $"{dto.ServerName.Trim()} / {dto.DatabaseName.Trim()} (WindowsAuth={dto.WindowsAuth})", "تحديث إعدادات الاتصال", force: true);
            }
            catch { /* لا نوقف الحفظ إن تغيرت القاعدة */ }
        }

        public async Task SaveAdvancedSettingsAsync(int timeoutSeconds, bool encrypt, bool trustServerCertificate, bool autoReconnect, CancellationToken ct = default)
        {
            Need(MaintScreen, PermissionAction.Edit, "ليست لديك صلاحية تعديل إعدادات وصيانة قاعدة البيانات.");
            if (timeoutSeconds < 5 || timeoutSeconds > 300)
                throw new ValidationException("مهلة الاتصال يجب أن تكون بين 5 و 300 ثانية.");

            var dto = ConnectionConfig.Load();
            dto.ConnectTimeoutSeconds = timeoutSeconds;
            dto.Encrypt = encrypt;
            dto.TrustServerCertificate = trustServerCertificate;
            dto.AutoReconnect = autoReconnect;

            // التحقق من نجاح الاتصال بالإعدادات الجديدة قبل اعتمادها
            var cs = ConnectionConfig.BuildConnectionString(dto, connectTimeoutSeconds: Math.Min(timeoutSeconds, 8));
            try
            {
                await using var cn = new SqlConnection(cs);
                await cn.OpenAsync(ct);
            }
            catch (Exception ex)
            {
                throw new ValidationException("تعذر الاتصال بقاعدة البيانات مع خيارات التشفير/الشهادة المختارة:\n" + ex.GetBaseException().Message);
            }

            ConnectionConfig.Save(dto);
            try
            {
                await _audit.LogAsync(AuditAction.Update, MaintScreen, "DatabaseConnection", dto.DatabaseName, null,
                    $"Timeout={timeoutSeconds}s, Encrypt={encrypt}, TrustCert={trustServerCertificate}, AutoReconnect={autoReconnect}",
                    "تحديث إعدادات الاتصال والأداء", force: true);
            }
            catch { /* السجل اختياري */ }
        }

        private async Task StampAsync(string what, CancellationToken ct)
        {
            await _settings.SaveGroupAsync(Group, new Dictionary<string, string> { [LastKey] = DateTime.Now.ToString("s") }, ct);
            await _audit.LogAsync(AuditAction.Update, MaintScreen, "Database", DbName, null, null, what, force: true);
        }

        private async Task<T> Exclusive<T>(Func<Task<T>> work)
        {
            if (!await Gate.WaitAsync(0)) throw new ValidationException("عملية صيانة قيد التنفيذ، انتظر انتهاءها.");
            try { return await work(); } finally { Gate.Release(); }
        }

        public Task<List<string>> CheckIntegrityAsync(CancellationToken ct = default)
        {
            Need(MaintScreen, PermissionAction.Edit, "ليست لديك صلاحية تنفيذ أدوات الصيانة.");
            return Exclusive(async () =>
            {
                var msgs = new List<string>();
                try
                {
                    await using var cn = new SqlConnection(DBContext.CurrentConnectionString);
                    cn.FireInfoMessageEventOnUserErrors = true;
                    cn.InfoMessage += (_, e) => { foreach (SqlError er in e.Errors) if (er.Class > 10) msgs.Add(er.Message); };
                    await cn.OpenAsync(ct);
                    await using var cmd = cn.CreateCommand();
                    cmd.CommandTimeout = 0; cmd.CommandText = $"DBCC CHECKDB ({Q(DbName)}) WITH NO_INFOMSGS";
                    await cmd.ExecuteNonQueryAsync(ct);
                }
                catch (SqlException ex) { msgs.Add(ex.Message); }
                catch (Exception ex) { throw new ValidationException("تعذر فحص القاعدة: " + ex.GetBaseException().Message); }
                await StampAsync(msgs.Count == 0 ? "فحص سلامة القاعدة: سليمة" : "فحص سلامة القاعدة: أخطاء " + msgs.Count, ct);
                return msgs;
            });
        }

        public Task<int> RebuildIndexesAsync(CancellationToken ct = default)
        {
            Need(MaintScreen, PermissionAction.Edit, "ليست لديك صلاحية تنفيذ أدوات الصيانة.");
            return Exclusive(async () =>
            {
                try
                {
                    await using var db = await _factory.CreateDbContextAsync(ct);
                    db.Database.SetCommandTimeout(TimeSpan.FromMinutes(60));
                    var n = await db.Database.ExecuteSqlRawAsync(
                        "DECLARE @s nvarchar(max) = N''; SELECT @s += N'ALTER INDEX ALL ON ' + QUOTENAME(sc.name) + N'.' + QUOTENAME(t.name) + N' REBUILD;' FROM sys.tables t JOIN sys.schemas sc ON sc.schema_id = t.schema_id WHERE t.is_ms_shipped = 0; EXEC sp_executesql @s;", ct);
                    var cnt = 0;
                    var cn = db.Database.GetDbConnection();
                    if (cn.State != System.Data.ConnectionState.Open) await cn.OpenAsync(ct);
                    await using var c = cn.CreateCommand(); c.CommandText = "SELECT COUNT(*) FROM sys.tables WHERE is_ms_shipped = 0";
                    cnt = Convert.ToInt32(await c.ExecuteScalarAsync(ct));
                    await StampAsync($"إعادة بناء فهارس {cnt} جدولاً", ct);
                    return cnt;
                }
                catch (ValidationException) { throw; }
                catch (Exception ex) { throw new ValidationException("تعذر إعادة بناء الفهارس: " + ex.GetBaseException().Message); }
            });
        }

        public Task<string> ShrinkLogAsync(CancellationToken ct = default)
        {
            Need(MaintScreen, PermissionAction.Edit, "ليست لديك صلاحية تنفيذ أدوات الصيانة.");
            return Exclusive(async () =>
            {
                try
                {
                    await using var db = await _factory.CreateDbContextAsync(ct);
                    db.Database.SetCommandTimeout(TimeSpan.FromMinutes(30));
                    var cn = db.Database.GetDbConnection();
                    await cn.OpenAsync(ct);
                    long before, after; string name;
                    await using (var c = cn.CreateCommand()) { c.CommandText = "SELECT TOP 1 name, CAST(size AS bigint) * 8 / 1024 FROM sys.database_files WHERE type = 1"; await using var r = await c.ExecuteReaderAsync(ct); if (!await r.ReadAsync(ct)) throw new ValidationException("لم يتم العثور على ملف السجل."); name = r.GetString(0); before = r.GetInt64(1); }
                    await using (var c = cn.CreateCommand()) { c.CommandTimeout = 0; c.CommandText = $"DBCC SHRINKFILE (N'{name.Replace("'", "''")}', 64)"; await c.ExecuteNonQueryAsync(ct); }
                    await using (var c = cn.CreateCommand()) { c.CommandText = "SELECT CAST(size AS bigint) * 8 / 1024 FROM sys.database_files WHERE type = 1 AND name = @n"; var p = c.CreateParameter(); p.ParameterName = "@n"; p.Value = name; c.Parameters.Add(p); after = Convert.ToInt64(await c.ExecuteScalarAsync(ct)); }
                    await StampAsync($"تقليص ملف السجل من {before} إلى {after} MB", ct);
                    return $"حجم ملف السجل: من {before:N0} MB إلى {after:N0} MB.";
                }
                catch (ValidationException) { throw; }
                catch (Exception ex) { throw new ValidationException("تعذر تقليص ملف السجل: " + ex.GetBaseException().Message); }
            });
        }
    }
}
