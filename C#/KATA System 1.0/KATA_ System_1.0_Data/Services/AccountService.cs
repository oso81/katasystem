using System.Numerics;
using System.Text.Json;
using KATA__System_1._0_Data;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace KATASystem_1_0_Data.Services
{
    public class AccountService : IAccountService
    {
        private const string Screen = "Accounting.ChartOfAccounts";
        private readonly IDbContextFactory<DBContext> _factory;
        private readonly IPermissionService _perm;
        private readonly IAuditService _audit;

        public AccountService(IDbContextFactory<DBContext> factory, IPermissionService perm, IAuditService audit)
        { _factory = factory; _perm = perm; _audit = audit; }

        private void Require(PermissionAction a)
        {
            if (!_perm.Can(Screen, a)) throw new ValidationException("ليست لديك صلاحية لتنفيذ هذه العملية على دليل الحسابات.");
        }

        public async Task<List<Account>> GetAllAsync(CancellationToken ct = default)
        {
            Require(PermissionAction.View);
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await db.Accounts.AsNoTracking().OrderBy(a => a.AccountNumber).ToListAsync(ct);
        }

        public async Task<string> GenerateNextCodeAsync(int? parentId, CancellationToken ct = default)
        {
            await using var db = await _factory.CreateDbContextAsync(ct);
            var siblings = await db.Accounts.AsNoTracking().Where(a => a.ParentId == parentId).Select(a => a.AccountNumber).ToListAsync(ct);
            string parentCode = parentId == null ? string.Empty
                : await db.Accounts.AsNoTracking().Where(a => a.Id == parentId).Select(a => a.AccountNumber).FirstAsync(ct);
            var numeric = siblings.Where(s => BigInteger.TryParse(s, out _)).Select(BigInteger.Parse).ToList();
            BigInteger next;
            if (numeric.Count > 0) next = numeric.Max() + 1;
            else if (parentId == null) next = 1;
            else if (!BigInteger.TryParse(parentCode, out var parentNum) || parentCode.Length > 28)
                throw new ValidationException("رقم الحساب الرئيسي غير رقمي، لا يمكن التوليد التلقائي. أدخل رقماً يدوياً.");
            else next = parentNum * (parentCode.Length <= 1 ? 10 : 100) + 1;
            var code = next.ToString();
            // الرقم المولد يبقى تحت بادئة الأب وضمن 30 خانة حتى لا يقتحم نطاق حساب آخر (مثلاً 1199 + 1 = 1200)
            while (await db.Accounts.AnyAsync(a => a.AccountNumber == code, ct)) code = (BigInteger.Parse(code) + 1).ToString();
            if (code.Length > 30 || (parentCode.Length > 0 && !code.StartsWith(parentCode, StringComparison.Ordinal)))
                throw new ValidationException("وصل هذا الحساب إلى الحد الأقصى للترقيم التلقائي. أدخل رقماً يدوياً مناسباً ضمن نطاق الحساب الرئيسي.");
            return code;
        }

        public async Task<bool> HasMovementsAsync(int id, CancellationToken ct = default)
        {
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await db.JournalEntryLines.AnyAsync(l => l.AccountId == id, ct);
        }

        public async Task<int> SaveAsync(Account input, CancellationToken ct = default)
        {
            Require(input.Id == 0 ? PermissionAction.Add : PermissionAction.Edit);
            var number = (input.AccountNumber ?? string.Empty).Trim();
            var name = (input.Name ?? string.Empty).Trim();
            if (number.Length == 0) throw new ValidationException("رقم الحساب مطلوب.");
            if (number.Length > 30) throw new ValidationException("رقم الحساب لا يزيد عن 30 خانة.");
            if (number.Any(char.IsWhiteSpace)) throw new ValidationException("رقم الحساب لا يحتوي على مسافات.");
            if (name.Length == 0) throw new ValidationException("اسم الحساب مطلوب.");
            if (input.MinBalance < 0 || input.MaxBalance < 0) throw new ValidationException("حدود الرصيد لا تكون سالبة.");
            MoneyMath.EnsureAmount(input.MinBalance, "الحد الأدنى للرصيد");
            MoneyMath.EnsureAmount(input.MaxBalance, "الحد الأعلى للرصيد");
            MoneyMath.EnsureAmount(input.OpeningBalance, "الرصيد الافتتاحي");
            if (input.MaxBalance > 0 && input.MinBalance > input.MaxBalance) throw new ValidationException("الحد الأدنى أكبر من الحد الأعلى.");
            if (input.AccountType == AccountType.Main && input.OpeningBalance != 0)
                throw new ValidationException("الرصيد الافتتاحي يُدخل على الحسابات الفرعية فقط؛ الحساب الرئيسي يجمع أرصدة فروعه.");

            await using var db = await _factory.CreateDbContextAsync(ct);
            var strategy = db.Database.CreateExecutionStrategy();
            var id = await strategy.ExecuteAsync(async () =>
            {
                db.ChangeTracker.Clear();
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                // قفل قصير يمنع تضارب مستخدمين يعدلان الشجرة معاً (دورة أو رقم مكرر)
                await db.Database.ExecuteSqlRawAsync("DECLARE @r int; EXEC @r = sp_getapplock @Resource = N'KATA_ChartOfAccounts', @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 10000; IF @r < 0 THROW 50002, N'تعذر الحصول على قفل دليل الحسابات، أعد المحاولة.', 1;", ct);

                if (await db.Accounts.AnyAsync(a => a.AccountNumber == number && a.Id != input.Id, ct))
                    throw new ValidationException("رقم الحساب مستخدم من قبل.");

                Account? parent = null;
                if (input.ParentId != null)
                {
                    parent = await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == input.ParentId, ct)
                        ?? throw new ValidationException("الحساب الرئيسي غير موجود.");
                    if (parent.AccountType != AccountType.Main) throw new ValidationException("الحساب الأب يجب أن يكون من نوع رئيسي.");
                    if (!parent.IsActive) throw new ValidationException("لا يمكن الإضافة تحت حساب موقوف.");
                    if (parent.Category != input.Category) throw new ValidationException("تصنيف الحساب يجب أن يطابق تصنيف الحساب الرئيسي.");
                    if (await db.JournalEntryLines.AnyAsync(l => l.AccountId == parent.Id, ct))
                        throw new ValidationException("الحساب الرئيسي عليه حركات ولا يمكن أن يصبح أباً لحسابات أخرى.");
                }

                if (input.CurrencyId != null && !await db.Currencies.AnyAsync(c => c.Id == input.CurrencyId && c.IsActive, ct))
                    throw new ValidationException("العملة المختارة غير موجودة أو موقوفة.");

                Account entity;
                string? old = null;
                if (input.Id == 0)
                {
                    entity = new Account { CreatedAt = DateTime.Now };
                    db.Accounts.Add(entity);
                }
                else
                {
                    entity = await db.Accounts.FirstOrDefaultAsync(a => a.Id == input.Id, ct) ?? throw new ValidationException("الحساب غير موجود.");
                    // رمز التزامن من النسخة التي عرضها المستخدم: إن تغيّر السجل أثناء عمله يفشل الحفظ بدل مسح تعديل الآخر
                    if (input.RowVersion != null) db.Entry(entity).Property(e => e.RowVersion).OriginalValue = input.RowVersion;
                    old = JsonSerializer.Serialize(new { entity.AccountNumber, entity.Name, entity.ParentId, entity.AccountType, entity.Category, entity.Nature, entity.CurrencyId, entity.IsActive });

                    // منع الدورات: الأب الجديد لا يكون الحساب نفسه ولا أحد أبنائه
                    for (var p = parent; p != null; p = p.ParentId == null ? null : await db.Accounts.AsNoTracking().FirstAsync(a => a.Id == p.ParentId, ct))
                        if (p.Id == entity.Id) throw new ValidationException("لا يمكن نقل الحساب تحت نفسه أو تحت أحد فروعه.");

                    var hasMoves = await db.JournalEntryLines.AnyAsync(l => l.AccountId == entity.Id, ct);
                    var hasChildren = await db.Accounts.AnyAsync(a => a.ParentId == entity.Id, ct);
                    if (hasMoves)
                    {
                        // حساب عليه حركات: نسمح بالاسم والتوقيف والحدود فقط
                        if (entity.Category != input.Category || entity.Nature != input.Nature || entity.AccountType != input.AccountType
                            || entity.CurrencyId != input.CurrencyId || entity.ParentId != input.ParentId || entity.OpeningBalance != input.OpeningBalance)
                            throw new ValidationException("الحساب عليه حركات: لا يمكن تغيير تصنيفه أو طبيعته أو نوعه أو عملته أو أبيه أو رصيده الافتتاحي. يمكنك تعديل الاسم والتوقيف فقط.");
                    }
                    if (hasChildren && input.AccountType == AccountType.Sub) throw new ValidationException("الحساب له فروع، لا يمكن جعله فرعياً.");
                    if (hasChildren && entity.Category != input.Category) throw new ValidationException("الحساب له فروع، لا يمكن تغيير تصنيفه.");
                    // لا يصح إيقاف أب وفروعه نشطة: يُنشئ شجرة متناقضة (فرع نشط تحت أب موقوف)
                    if (input.IsSuspended && await db.Accounts.AnyAsync(a => a.ParentId == entity.Id && a.IsActive, ct))
                        throw new ValidationException("لا يمكن إيقاف حساب له فروع نشطة. أوقف الفروع أولاً.");
                }

                entity.AccountNumber = number;
                entity.Name = name;
                entity.ParentId = input.ParentId;
                entity.Level = parent == null ? 1 : parent.Level + 1;
                entity.AccountType = input.AccountType;
                entity.Category = input.Category;
                entity.FinalReport = input.FinalReport;
                entity.Nature = input.Nature;
                entity.CurrencyId = input.CurrencyId;
                entity.MinBalance = MoneyMath.RoundAmount(input.MinBalance);
                entity.MaxBalance = MoneyMath.RoundAmount(input.MaxBalance);
                entity.OpeningBalance = MoneyMath.RoundAmount(input.OpeningBalance);
                entity.IsSuspended = input.IsSuspended;
                entity.IsActive = !input.IsSuspended;       // IsActive هو العلم الفعلي الذي تقرأه شاشات الاختيار
                try
                {
                    await db.SaveChangesAsync(ct);
                }
                catch (DbUpdateConcurrencyException)
                {
                    throw new ValidationException("عدّل مستخدم آخر هذا الحساب أثناء عملك. أعد فتح الشاشة وحاول مجدداً.");
                }

                // مستوى الأبناء يتبع الأب عند النقل
                if (input.Id != 0) await FixLevelsAsync(db, entity.Id, entity.Level, ct);
                await tx.CommitAsync(ct);
                DataChangeHub.Publish(null);   // بعد تثبيت المعاملة فعلياً
                await _audit.LogAsync(input.Id == 0 ? AuditAction.Create : AuditAction.Update, Screen, nameof(Account), entity.Id.ToString(), old,
                    JsonSerializer.Serialize(new { entity.AccountNumber, entity.Name, entity.ParentId, entity.AccountType, entity.Category, entity.Nature, entity.CurrencyId, entity.IsActive }));
                return entity.Id;
            });
            return id;
        }

        private static async Task FixLevelsAsync(DBContext db, int parentId, int parentLevel, CancellationToken ct)
        {
            var children = await db.Accounts.Where(a => a.ParentId == parentId).ToListAsync(ct);
            foreach (var c in children)
            {
                c.Level = parentLevel + 1;
                await db.SaveChangesAsync(ct);
                await FixLevelsAsync(db, c.Id, c.Level, ct);
            }
        }

        public async Task DeleteAsync(int id, CancellationToken ct = default)
        {
            Require(PermissionAction.Delete);
            await using var db = await _factory.CreateDbContextAsync(ct);
            var acc = await db.Accounts.FirstOrDefaultAsync(a => a.Id == id, ct) ?? throw new ValidationException("الحساب غير موجود.");
            if (acc.IsLinked) throw new ValidationException("الحساب مرتبط بعميل أو مورد أو صندوق ولا يمكن حذفه. أوقفه بدلاً من ذلك.");
            if (await db.Accounts.AnyAsync(a => a.ParentId == id, ct)) throw new ValidationException("الحساب له حسابات فرعية. احذف الفروع أولاً.");
            if (await db.JournalEntryLines.AnyAsync(l => l.AccountId == id, ct))
                throw new ValidationException("للحساب حركات في القيود ولا يمكن حذفه. يمكنك إيقافه.");

            // أي جدول آخر يشير للحساب (إعدادات الحسابات، العملاء، الموردون، ...) يمنع الحذف
            var accountType = db.Model.FindEntityType(typeof(Account))!;
            foreach (var fk in accountType.GetReferencingForeignKeys())
            {
                if (fk.DeclaringEntityType == accountType) continue;                       // ParentId تمت معالجته
                if (fk.DeclaringEntityType.ClrType == typeof(JournalEntryLine)) continue;   // تمت معالجته
                var table = fk.DeclaringEntityType.GetTableName()!;
                var col = fk.Properties[0].GetColumnName()!;
                var cn = db.Database.GetDbConnection();
                if (cn.State != System.Data.ConnectionState.Open) await cn.OpenAsync(ct);
                await using var cmd = cn.CreateCommand();
                cmd.CommandText = $"SELECT COUNT(*) FROM [{table.Replace("]", "]]")}] WHERE [{col.Replace("]", "]]")}] = @id";
                var p = cmd.CreateParameter();
                p.ParameterName = "@id";
                p.Value = id;
                cmd.Parameters.Add(p);
                var used = Convert.ToInt32(await cmd.ExecuteScalarAsync(ct));
                if (used > 0)
                    throw new ValidationException($"الحساب مستخدم في {TableLabel(table)} ولا يمكن حذفه. أوقفه بدلاً من ذلك.");
            }

            db.Accounts.Remove(acc);
            await db.SaveChangesAsync(ct);
            await _audit.LogAsync(AuditAction.Delete, Screen, nameof(Account), id.ToString(), notes: $"{acc.AccountNumber} {acc.Name}", force: true);
        }

        // أسماء عربية مقروءة للجداول التي تظهر في رسائل منع الحذف بدل أسمائها البرمجية
        private static string TableLabel(string? table) => table switch
        {
            "AccountingSettings" => "إعدادات الحسابات الافتراضية",
            "Customers" => "سجلات العملاء",
            "suppliers" => "سجلات الموردين",
            "JournalEntryLines" => "قيود اليومية",
            _ => $"سجلات أخرى ({table})"
        };

        public async Task<decimal> GetBalanceAsync(int id, CancellationToken ct = default)
        {
            await using var db = await _factory.CreateDbContextAsync(ct);
            var all = await db.Accounts.AsNoTracking().Select(a => new { a.Id, a.ParentId, a.OpeningBalance, a.Nature }).ToListAsync(ct);
            var ids = new HashSet<int> { id };
            var queue = new Queue<int>(); queue.Enqueue(id);
            while (queue.Count > 0)
            {
                var cur = queue.Dequeue();
                foreach (var c in all.Where(a => a.ParentId == cur)) if (ids.Add(c.Id)) queue.Enqueue(c.Id);
            }
            var sums = await db.JournalEntryLines.AsNoTracking()
                .Where(l => ids.Contains(l.AccountId) && l.JournalEntry.IsPosted)
                .GroupBy(l => l.AccountId)
                .Select(g => new { Id = g.Key, Debit = g.Sum(x => x.DebitLocal), Credit = g.Sum(x => x.CreditLocal) })
                .ToListAsync(ct);
            decimal total = 0;
            foreach (var a in all.Where(a => ids.Contains(a.Id)))
            {
                var s = sums.FirstOrDefault(x => x.Id == a.Id);
                var move = (s?.Debit ?? 0) - (s?.Credit ?? 0);
                var signedOpening = a.Nature == AccountNature.Debit ? a.OpeningBalance : -a.OpeningBalance;
                total += signedOpening + move;
            }
            // الرصيد يُعرض بإشارة طبيعة الحساب (موجب = على طبيعته)
            var self = all.First(a => a.Id == id);
            return self.Nature == AccountNature.Debit ? total : -total;
        }
    }
}
