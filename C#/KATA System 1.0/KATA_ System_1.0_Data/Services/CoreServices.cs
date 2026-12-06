using System.Text.Json;
using KATA__System_1._0_Data;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace KATASystem_1_0_Data.Services
{
    public class CurrentUser : ICurrentUser
    {
        public int? Id { get; private set; }
        public string? UserName { get; private set; }
        public void Set(int id, string userName) { Id = id; UserName = userName; }
        public void Clear() { Id = null; UserName = null; }
    }

    public class SequenceService : ISequenceService
    {
        private readonly IDbContextFactory<DBContext> _factory;
        public SequenceService(IDbContextFactory<DBContext> factory) => _factory = factory;

        public string Format(string prefix, long number, int padding)
            => prefix + number.ToString().PadLeft(Math.Max(1, padding), '0');

        public async Task<string> NextNumberAsync(DocumentType type, CancellationToken ct = default)
        {
            await using var db = await _factory.CreateDbContextAsync(ct);
            // الاستراتيجية قد تعيد المحاولة؛ لذلك المعاملة كلها داخل ExecuteAsync
            var strategy = db.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                // قفل صف الترقيم حتى ينتظر أي مستخدم آخر ولا يأخذ نفس الرقم
                var seq = await db.NumberSequences
                    .FromSqlInterpolated($"SELECT * FROM NumberSequences WITH (UPDLOCK, ROWLOCK) WHERE DocumentType = {(int)type}")
                    .SingleOrDefaultAsync(ct)
                    ?? throw new ValidationException("لا يوجد تسلسل ترقيم لهذا النوع من المستندات.");
                seq.LastNumber++;
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                DataChangeHub.Publish(null);   // بعد تثبيت المعاملة فعلياً
                return Format(seq.Prefix, seq.LastNumber, seq.Padding);
            });
        }

        public async Task<string> PeekNextNumberAsync(DocumentType type, CancellationToken ct = default)
        {
            await using var db = await _factory.CreateDbContextAsync(ct);
            var seq = await db.NumberSequences.AsNoTracking().SingleOrDefaultAsync(x => x.DocumentType == type, ct)
                ?? throw new ValidationException("لا يوجد تسلسل ترقيم لهذا النوع من المستندات.");
            return Format(seq.Prefix, seq.LastNumber + 1, seq.Padding);
        }
    }

    public class AuditService : IAuditService
    {
        private readonly IDbContextFactory<DBContext> _factory;
        private readonly ICurrentUser _user;
        public AuditService(IDbContextFactory<DBContext> factory, ICurrentUser user) { _factory = factory; _user = user; }

        public async Task LogAsync(AuditAction action, string? screenKey, string? entityName, string? entityId,
                                   string? oldValues = null, string? newValues = null, string? notes = null, bool force = false)
        {
            // كل عملية تعديل تمرّ من هنا: نُعلن تغيّر البيانات للشاشات المفتوحة (حتى لو كان سجل التدقيق مغلقاً)
            if (action != AuditAction.Login && action != AuditAction.LoginFailed) DataChangeHub.Publish(entityName);
            await using var db = await _factory.CreateDbContextAsync();
            var enabled = await db.CompanySettings.AsNoTracking().Select(c => c.EnableAuditLog).FirstOrDefaultAsync();
            if (!enabled && !force) return;
            db.AuditLogs.Add(new AuditLog
            {
                CreatedAt = DateTime.Now, UserId = _user.Id, UserName = _user.UserName,
                ScreenKey = screenKey, Action = action, EntityName = entityName, EntityId = entityId,
                OldValues = oldValues, NewValues = newValues, Notes = notes
            });
            await db.SaveChangesAsync();
        }
    }

    public class SettingsService : ISettingsService
    {
        private readonly IDbContextFactory<DBContext> _factory;
        private readonly IAuditService _audit;
        public SettingsService(IDbContextFactory<DBContext> factory, IAuditService audit) { _factory = factory; _audit = audit; }

        public async Task<CompanySetting> GetCompanyAsync(CancellationToken ct = default)
        {
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await db.CompanySettings.AsNoTracking().OrderBy(c => c.Id).FirstAsync(ct);
        }

        public async Task SaveCompanyAsync(CompanySetting c, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(c.CompanyName)) throw new ValidationException("اسم المنشأة مطلوب.");
            if (!string.IsNullOrWhiteSpace(c.Email) && !(c.Email.Contains('@') && c.Email.Contains('.')))
                throw new ValidationException("صيغة البريد الإلكتروني غير صحيحة.");
            if (string.IsNullOrWhiteSpace(c.DateFormat)) throw new ValidationException("اختر صيغة التاريخ.");

            await using var db = await _factory.CreateDbContextAsync(ct);
            var current = await db.CompanySettings.OrderBy(x => x.Id).FirstAsync(ct);
            var cur = await db.Currencies.AsNoTracking().FirstOrDefaultAsync(x => x.Id == c.BaseCurrencyId && x.IsActive, ct)
                ?? throw new ValidationException("اختر عملة أساسية صحيحة.");

            if (current.BaseCurrencyId != c.BaseCurrencyId && await db.JournalEntries.AnyAsync(ct))
                throw new ValidationException("لا يمكن تغيير العملة الأساسية بعد وجود قيود محاسبية.");

            var old = JsonSerializer.Serialize(current);
            var auditToggled = current.EnableAuditLog != c.EnableAuditLog;
            var id = current.Id;
            db.Entry(current).CurrentValues.SetValues(c);
            current.Id = id;
            await db.SaveChangesAsync(ct);
            await _audit.LogAsync(AuditAction.Update, "GeneralSettings", nameof(CompanySetting), id.ToString(), old, JsonSerializer.Serialize(current), force: auditToggled);
        }

        public async Task<Dictionary<string, string>> GetGroupAsync(string group, CancellationToken ct = default)
        {
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await db.AppSettings.AsNoTracking().Where(x => x.Group == group)
                .ToDictionaryAsync(x => x.Key, x => x.Value ?? string.Empty, ct);
        }

        public async Task SaveGroupAsync(string group, IDictionary<string, string> values, CancellationToken ct = default)
        {
            await using var db = await _factory.CreateDbContextAsync(ct);
            var rows = await db.AppSettings.Where(x => x.Group == group).ToListAsync(ct);
            foreach (var kv in values)
            {
                var row = rows.FirstOrDefault(r => r.Key == kv.Key);
                if (row == null) db.AppSettings.Add(new AppSetting { Group = group, Key = kv.Key, Value = kv.Value });
                else row.Value = kv.Value;
            }
            await db.SaveChangesAsync(ct);
        }

        public async Task<List<Currency>> GetActiveCurrenciesAsync(CancellationToken ct = default)
        {
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await db.Currencies.AsNoTracking().Where(x => x.IsActive).OrderByDescending(x => x.IsBase).ThenBy(x => x.Code).ToListAsync(ct);
        }

        public async Task<List<NumberSequence>> GetSequencesAsync(CancellationToken ct = default)
        {
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await db.NumberSequences.AsNoTracking().OrderBy(x => x.DocumentType).ToListAsync(ct);
        }

        public async Task SaveSequencesAsync(IEnumerable<NumberSequence> sequences, CancellationToken ct = default)
        {
            var list = sequences.ToList();
            foreach (var s in list)
            {
                if (s.Prefix.Length > 10) throw new ValidationException("البادئة لا تزيد عن 10 أحرف.");
                if (s.Padding < 1 || s.Padding > 12) throw new ValidationException("عدد الخانات بين 1 و 12.");
                if (s.LastNumber < 0) throw new ValidationException("رقم البداية غير صحيح.");
            }
            await using var db = await _factory.CreateDbContextAsync(ct);
            var strategy = db.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                db.ChangeTracker.Clear();
                foreach (var s in list)
                {
                    var row = await db.NumberSequences
                        .FromSqlInterpolated($"SELECT * FROM NumberSequences WITH (UPDLOCK, ROWLOCK) WHERE Id = {s.Id}")
                        .SingleAsync(ct);
                    if (s.LastNumber < row.LastNumber)
                        throw new ValidationException($"لا يمكن إرجاع ترقيم \"{row.Prefix}\" إلى رقم أقل من آخر رقم مستخدم ({row.LastNumber}).");
                    row.Prefix = s.Prefix; row.Padding = s.Padding; row.LastNumber = s.LastNumber;
                }
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                DataChangeHub.Publish(null);   // بعد تثبيت المعاملة فعلياً
            });
            await _audit.LogAsync(AuditAction.Update, "GeneralSettings", nameof(NumberSequence), null, null, JsonSerializer.Serialize(list.Select(x => new { x.DocumentType, x.Prefix, x.Padding, x.LastNumber })));
        }
    }
}
