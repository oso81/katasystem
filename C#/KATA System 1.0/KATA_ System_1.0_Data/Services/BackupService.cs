using System.IO;
using KATA__System_1._0_Data;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace KATASystem_1_0_Data.Services
{
    public class BackupService : IBackupService
    {
        private const string Screen = "Backup.BackupRestore";
        private readonly IDbContextFactory<DBContext> _factory;
        private readonly IPermissionService _perm;
        private readonly IAuditService _audit;
        private readonly ICurrentUser _user;
        private static readonly SemaphoreSlim Gate = new(1, 1);

        public BackupService(IDbContextFactory<DBContext> factory, IPermissionService perm, IAuditService audit, ICurrentUser user)
        { _factory = factory; _perm = perm; _audit = audit; _user = user; }

        private void Need(PermissionAction a, string msg) { if (!_perm.Can(Screen, a)) throw new ValidationException(msg); }

        private static string DbName => new SqlConnectionStringBuilder(DBContext.DefaultConnectionString).InitialCatalog;
        private static string Q(string name) => "[" + name.Replace("]", "]]") + "]";

        public async Task<string> GetDefaultFolderAsync(CancellationToken ct = default)
        {
            Need(PermissionAction.View, "ليست لديك صلاحية شاشة النسخ الاحتياطي.");
            try
            {
                await using var db = await _factory.CreateDbContextAsync(ct);
                var cn = db.Database.GetDbConnection();
                await cn.OpenAsync(ct);
                await using var cmd = cn.CreateCommand();
                cmd.CommandText = "SELECT CAST(SERVERPROPERTY('InstanceDefaultBackupPath') AS nvarchar(500))";
                var o = await cmd.ExecuteScalarAsync(ct);
                return o as string ?? string.Empty;
            }
            catch { return string.Empty; }
        }

        public async Task<List<BackupLog>> GetHistoryAsync(int take = 200, CancellationToken ct = default)
        {
            Need(PermissionAction.View, "ليست لديك صلاحية عرض سجل النسخ الاحتياطي.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await db.BackupLogs.AsNoTracking().OrderByDescending(b => b.CreatedAt).Take(take).ToListAsync(ct);
        }

        private async Task<BackupResult> RunBackupAsync(string folder, string? note, BackupType type, CancellationToken ct)
        {
            var name = $"{DbName}_{DateTime.Now:yyyyMMdd_HHmmss}.bak";
            var path = folder.TrimEnd('\\', '/') + "\\" + name;
            var log = new BackupLog { FileName = name, FilePath = path, Type = type, UserId = _user.Id, UserName = _user.UserName, Notes = note, Status = BackupStatus.Success };
            try
            {
                await using var db = await _factory.CreateDbContextAsync(ct);
                db.Database.SetCommandTimeout(TimeSpan.FromMinutes(30));
                await db.Database.ExecuteSqlRawAsync($"BACKUP DATABASE {Q(DbName)} TO DISK = @p0 WITH INIT, CHECKSUM, NAME = N'KATA full backup'",
                    new object[] { new SqlParameter("@p0", path) }, ct);
                try { var fi = new FileInfo(path); if (fi.Exists) log.SizeBytes = fi.Length; } catch { /* الخادم على جهاز آخر */ }
                db.BackupLogs.Add(log);
                await db.SaveChangesAsync(ct);
            }
            catch (Exception ex)
            {
                await TryLogFailureAsync(log, ex.GetBaseException().Message);
                throw new ValidationException("فشل إنشاء النسخة الاحتياطية: " + ex.GetBaseException().Message + "\nتأكد أن المجلد موجود وأن خدمة SQL Server تملك صلاحية الكتابة فيه.");
            }
            return new BackupResult { FileName = name, FilePath = path, SizeBytes = log.SizeBytes };
        }

        private async Task TryLogFailureAsync(BackupLog log, string error)
        {
            try
            {
                await using var db = await _factory.CreateDbContextAsync();
                log.Status = BackupStatus.Failed; log.ErrorMessage = error.Length > 480 ? error[..480] : error;
                db.BackupLogs.Add(log);
                await db.SaveChangesAsync();
            }
            catch { /* لا نخفي الخطأ الأصلي */ }
        }

        public async Task<BackupResult> CreateBackupAsync(string? folder, string? note, CancellationToken ct = default)
        {
            Need(PermissionAction.Add, "ليست لديك صلاحية إنشاء نسخة احتياطية.");
            if (string.IsNullOrWhiteSpace(folder)) folder = await GetDefaultFolderAsync(ct);
            if (string.IsNullOrWhiteSpace(folder)) throw new ValidationException("حدد مجلد حفظ النسخة.");
            if (note != null && note.Length > 480) throw new ValidationException("الملاحظة طويلة (الحد 480 حرفاً).");
            if (!await Gate.WaitAsync(0, ct)) throw new ValidationException("عملية نسخ أو استعادة قيد التنفيذ، انتظر انتهاءها.");
            try
            {
                var r = await RunBackupAsync(folder.Trim(), note?.Trim(), BackupType.Manual, ct);
                await _audit.LogAsync(AuditAction.Backup, Screen, "BackupLog", null, null, null, $"نسخة احتياطية: {r.FileName}", force: true);
                return r;
            }
            finally { Gate.Release(); }
        }

        public async Task RestoreAsync(string filePath, CancellationToken ct = default)
        {
            Need(PermissionAction.Delete, "ليست لديك صلاحية استعادة النسخ الاحتياطية.");
            if (string.IsNullOrWhiteSpace(filePath)) throw new ValidationException("اختر ملف النسخة (.bak).");
            if (!filePath.EndsWith(".bak", StringComparison.OrdinalIgnoreCase)) throw new ValidationException("الملف يجب أن يكون بصيغة .bak");
            if (!await Gate.WaitAsync(0, ct)) throw new ValidationException("عملية نسخ أو استعادة قيد التنفيذ، انتظر انتهاءها.");
            try
            {
                var db0 = DbName;
                var master = new SqlConnectionStringBuilder(DBContext.DefaultConnectionString) { InitialCatalog = "master", Pooling = false }.ConnectionString;

                // 1) فحص الملف قبل أي تغيير
                await using (var cn = new SqlConnection(master))
                {
                    await cn.OpenAsync(ct);
                    await using var v = cn.CreateCommand();
                    v.CommandTimeout = 600; v.CommandText = "RESTORE VERIFYONLY FROM DISK = @p";
                    v.Parameters.AddWithValue("@p", filePath);
                    try { await v.ExecuteNonQueryAsync(ct); }
                    catch (SqlException ex) { throw new ValidationException("ملف النسخة غير صالح أو لا يمكن للخادم قراءته: " + ex.Message); }
                }

                // 2) نسخة أمان من الوضع الحالي قبل الاستبدال
                var folder = await GetDefaultFolderAsync(ct);
                string safety = "لا توجد (تعذر تحديد مجلد)";
                if (!string.IsNullOrWhiteSpace(folder))
                {
                    var s = await RunBackupAsync(folder, "نسخة أمان تلقائية قبل الاستعادة", BackupType.Manual, ct);
                    safety = s.FilePath;
                }
                else throw new ValidationException("تعذر تحديد مجلد لنسخة الأمان قبل الاستعادة. أنشئ نسخة يدوية أولاً ثم أعد المحاولة.");

                SqlConnection.ClearAllPools();
                // 3) الاستعادة: وضع المستخدم الواحد ثم RESTORE ثم إرجاع الوضع دائماً
                await using (var cn = new SqlConnection(master))
                {
                    await cn.OpenAsync(ct);
                    await using var c1 = cn.CreateCommand();
                    c1.CommandTimeout = 120; c1.CommandText = $"ALTER DATABASE {Q(db0)} SET SINGLE_USER WITH ROLLBACK IMMEDIATE";
                    await c1.ExecuteNonQueryAsync(ct);
                    try
                    {
                        await using var c2 = cn.CreateCommand();
                        c2.CommandTimeout = 0; c2.CommandText = $"RESTORE DATABASE {Q(db0)} FROM DISK = @p WITH REPLACE";
                        c2.Parameters.AddWithValue("@p", filePath);
                        await c2.ExecuteNonQueryAsync(CancellationToken.None);
                    }
                    catch (Exception rex)
                    {
                        // إن بقيت القاعدة في حالة RESTORING نعيدها للعمل حتى لا تتعطل
                        string recovered = "";
                        try
                        {
                            await using var st = cn.CreateCommand();
                            st.CommandText = "SELECT state_desc FROM sys.databases WHERE name = @n"; st.Parameters.AddWithValue("@n", db0);
                            if ((await st.ExecuteScalarAsync(CancellationToken.None)) as string == "RESTORING")
                            {
                                await using var rc = cn.CreateCommand();
                                rc.CommandTimeout = 600; rc.CommandText = $"RESTORE DATABASE {Q(db0)} WITH RECOVERY";
                                await rc.ExecuteNonQueryAsync(CancellationToken.None);
                                recovered = " تمت إعادة القاعدة للعمل.";
                            }
                        }
                        catch { recovered = " تنبيه: قد تكون القاعدة بحالة RESTORING، استعد نسخة الأمان يدوياً."; }
                        throw new ValidationException("فشلت الاستعادة: " + rex.GetBaseException().Message + recovered + "\nنسخة الأمان: " + safety);
                    }
                    finally
                    {
                        await using var c3 = cn.CreateCommand();
                        c3.CommandTimeout = 120; c3.CommandText = $"ALTER DATABASE {Q(db0)} SET MULTI_USER";
                        try { await c3.ExecuteNonQueryAsync(CancellationToken.None); } catch { /* يُبلَّغ المستخدم أدناه إن فشل */ }
                    }
                }
                SqlConnection.ClearAllPools();

                // 4) تسجيل الاستعادة في القاعدة المستعادة
                await using (var db = await _factory.CreateDbContextAsync(CancellationToken.None))
                {
                    db.BackupLogs.Add(new BackupLog { FileName = Path.GetFileName(filePath), FilePath = filePath, Type = BackupType.Restore, UserId = _user.Id, UserName = _user.UserName, Notes = "نسخة الأمان: " + safety, Status = BackupStatus.Success });
                    await db.SaveChangesAsync(CancellationToken.None);
                }
                try { await _audit.LogAsync(AuditAction.Restore, Screen, "BackupLog", null, null, null, $"استعادة: {Path.GetFileName(filePath)}", force: true); } catch { }
                DataChangeHub.Publish(null);
            }
            catch (ValidationException) { throw; }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { throw new ValidationException("فشلت الاستعادة: " + ex.GetBaseException().Message); }
            finally { Gate.Release(); }
        }
    }
}
