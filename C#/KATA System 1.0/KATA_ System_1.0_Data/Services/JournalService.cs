using System.Globalization;
using System.Text.Json;
using KATA__System_1._0_Data;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace KATASystem_1_0_Data.Services
{
    /// <summary>يمنع ترحيل أي قيد بتاريخ داخل فترة مالية مقفلة. يُستدعى من كل خدمات الترحيل قبل إنشاء القيد.</summary>
    internal static class PeriodGuard
    {
        public static async Task EnsureOpenAsync(DBContext db, DateTime date, CancellationToken ct)
        {
            var d = date.Date;
            var p = await db.FiscalPeriods.AsNoTracking().Where(x => x.StartDate <= d && x.EndDate >= d).Select(x => new { x.Name, x.IsClosed }).FirstOrDefaultAsync(ct);
            if (p == null)
            {
                // تاريخ خارج الفترات المعرفة: تُنشأ فترات سنته مفتوحة ثم يُفحص كالمعتاد (لا فراغ يمر بلا فحص)
                await JournalService.EnsureYearAsync(db, d.Year, ct);
                p = await db.FiscalPeriods.AsNoTracking().Where(x => x.StartDate <= d && x.EndDate >= d).Select(x => new { x.Name, x.IsClosed }).FirstOrDefaultAsync(ct);
            }
            if (p != null && p.IsClosed) throw new ValidationException($"الفترة المالية «{p.Name}» مقفلة، ولا يمكن الترحيل بتاريخ {d:yyyy/MM/dd}.");
        }
    }

    public class JournalService : IJournalService
    {
        private const string EntryScreen = "Accounting.JournalEntry";
        private const string PostScreen = "Accounting.JournalPosting";
        private const string LockSql = "DECLARE @r int; EXEC @r = sp_getapplock @Resource = N'KATA_Stock', @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 10000; IF @r < 0 RAISERROR('تعذر الحصول على قفل المخزون والحسابات، حاول بعد لحظات.', 16, 1);";
        internal static readonly string[] Months = { "كانون الثاني", "شباط", "آذار", "نيسان", "أيار", "حزيران", "تموز", "آب", "أيلول", "تشرين الأول", "تشرين الثاني", "كانون الأول" };
        private readonly IDbContextFactory<DBContext> _factory;
        private readonly IPermissionService _perm;
        private readonly IAuditService _audit;
        private readonly ISequenceService _seq;
        private readonly ICurrentUser _user;

        public JournalService(IDbContextFactory<DBContext> factory, IPermissionService perm, IAuditService audit, ISequenceService seq, ICurrentUser user)
        { _factory = factory; _perm = perm; _audit = audit; _seq = seq; _user = user; }

        private void Need(string screen, PermissionAction a, string msg)
        {
            if (!_perm.Can(screen, a)) throw new ValidationException(msg);
        }

        public async Task<JournalLookups> GetLookupsAsync(CancellationToken ct = default)
        {
            Need(EntryScreen, PermissionAction.View, "ليست لديك صلاحية عرض القيود.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var l = new JournalLookups
            {
                Accounts = await db.Accounts.AsNoTracking().Where(a => a.AccountType == AccountType.Sub && a.IsActive && !a.IsSuspended)
                    .OrderBy(a => a.AccountNumber).Select(a => new JournalAccountOption { Id = a.Id, Code = a.AccountNumber, Name = a.Name, CurrencyId = a.CurrencyId }).ToListAsync(ct),
                Currencies = await db.Currencies.AsNoTracking().Where(c => c.IsActive).OrderByDescending(c => c.IsBase).ThenBy(c => c.Code).ToListAsync(ct)
            };
            l.Customers = (await db.Customers.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.Id).Select(c => new { c.Id, c.Name }).ToListAsync(ct)).Select(c => (c.Id, c.Id.ToString(), c.Name)).ToList();
            l.Suppliers = (await db.Suppliers.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.Id).Select(c => new { c.Id, c.Name }).ToListAsync(ct)).Select(c => (c.Id, c.Id.ToString(), c.Name)).ToList();
            return l;
        }

        public Task<string> PeekNumberAsync(CancellationToken ct = default) => _seq.PeekNextNumberAsync(DocumentType.JournalEntry, ct);

        public async Task<List<int>> GetIdsAsync(CancellationToken ct = default)
        {
            Need(EntryScreen, PermissionAction.View, "ليست لديك صلاحية عرض القيود.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await db.JournalEntries.AsNoTracking().Where(j => j.DocumentType == DocumentType.Manual).OrderBy(j => j.Id).Select(j => j.Id).ToListAsync(ct);
        }

        private static IQueryable<JournalEntry> WithLines(DBContext db) =>
            db.JournalEntries.AsNoTracking().Include(j => j.Lines).ThenInclude(l => l.Account);

        public async Task<JournalEntry?> GetAsync(int id, CancellationToken ct = default)
        {
            Need(EntryScreen, PermissionAction.View, "ليست لديك صلاحية عرض القيود.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await WithLines(db).Include(j => j.Lines).ThenInclude(l => l.Currency).FirstOrDefaultAsync(j => j.Id == id, ct);
        }

        public async Task<JournalEntry?> FindAsync(string number, CancellationToken ct = default)
        {
            Need(EntryScreen, PermissionAction.View, "ليست لديك صلاحية عرض القيود.");
            var n = (number ?? string.Empty).Trim();
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await WithLines(db).Include(j => j.Lines).ThenInclude(l => l.Currency).FirstOrDefaultAsync(j => j.DocumentNumber == n, ct);
        }

        public async Task<JournalSaveResult> SaveAsync(JournalDto dto, bool post, CancellationToken ct = default)
        {
            Need(EntryScreen, dto.Id == 0 ? PermissionAction.Add : PermissionAction.Edit, "ليست لديك صلاحية حفظ القيود.");
            if (post) Need(EntryScreen, PermissionAction.Post, "ليست لديك صلاحية ترحيل القيود.");
            if (dto.Date.Date > DateTime.Today) throw new ValidationException("لا يمكن أن يكون تاريخ القيد في المستقبل.");
            var desc = (dto.Description ?? string.Empty).Trim();
            if (desc.Length == 0) throw new ValidationException("اكتب بيان القيد.");
            if (desc.Length > 500) throw new ValidationException("البيان أطول من 500 خانة.");
            var reference = (dto.ReferenceNumber ?? string.Empty).Trim();
            if (reference.Length > 50) throw new ValidationException("رقم المرجع أطول من 50 خانة.");
            var lines = dto.Lines.Where(l => l.AccountId != 0 || l.Debit != 0 || l.Credit != 0).ToList();
            if (lines.Count < 2) throw new ValidationException("القيد يحتاج سطرين على الأقل.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var accIds = lines.Select(l => l.AccountId).Distinct().ToList();
            var accs = await db.Accounts.AsNoTracking().Where(a => accIds.Contains(a.Id)).ToDictionaryAsync(a => a.Id, ct);
            var curIds = lines.Select(l => l.CurrencyId).Distinct().ToList();
            var curs = await db.Currencies.AsNoTracking().Where(c => curIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, ct);
            var built = new List<JournalEntryLine>();
            int n = 0;
            foreach (var l in lines)
            {
                n++;
                if (!accs.TryGetValue(l.AccountId, out var a)) throw new ValidationException($"السطر {n}: اختر الحساب.");
                if (a.AccountType != AccountType.Sub) throw new ValidationException($"السطر {n}: الحساب «{a.Name}» رئيسي، اختر حساباً فرعياً.");
                if (!a.IsActive || a.IsSuspended) throw new ValidationException($"السطر {n}: الحساب «{a.Name}» موقوف.");
                if (!curs.TryGetValue(l.CurrencyId, out var c) || !c.IsActive) throw new ValidationException($"السطر {n}: العملة غير صحيحة.");
                if (a.CurrencyId != null && a.CurrencyId != c.Id) throw new ValidationException($"السطر {n}: عملة الحساب «{a.Name}» تختلف عن عملة السطر.");
                if (l.Debit < 0 || l.Credit < 0) throw new ValidationException($"السطر {n}: لا تدخل مبلغاً سالباً.");
                if (l.Debit > 0 && l.Credit > 0) throw new ValidationException($"السطر {n}: ضع المبلغ في المدين أو الدائن وليس الاثنين.");
                if (l.Debit == 0 && l.Credit == 0) throw new ValidationException($"السطر {n}: أدخل مبلغاً.");
                MoneyMath.EnsureAmount(l.Debit, $"السطر {n} - المدين");
                MoneyMath.EnsureAmount(l.Credit, $"السطر {n} - الدائن");
                var rate = c.IsBase ? 1m : MoneyMath.RoundPrice(l.ExchangeRate);
                if (rate <= 0) throw new ValidationException($"السطر {n}: سعر الصرف يجب أن يكون أكبر من صفر.");
                MoneyMath.EnsureRate(rate, $"السطر {n} - سعر الصرف");
                var d = MoneyMath.RoundAmount(l.Debit); var cr = MoneyMath.RoundAmount(l.Credit);
                var ld = c.IsBase ? d : MoneyMath.ToLocal(d, rate); var lc = c.IsBase ? cr : MoneyMath.ToLocal(cr, rate);
                var ldesc = (l.Description ?? string.Empty).Trim();
                built.Add(new JournalEntryLine
                {
                    AccountId = a.Id, CurrencyId = c.Id, ExchangeRate = rate, DebitLocal = ld, DebitForeign = d, CreditLocal = lc, CreditForeign = cr,
                    CustomerId = l.CustomerId, SupplierId = l.SupplierId, Description = ldesc.Length == 0 ? null : (ldesc.Length > 500 ? ldesc[..500] : ldesc)
                });
            }
            var custIds = built.Where(x => x.CustomerId != null).Select(x => x.CustomerId!.Value).Distinct().ToList();
            if (custIds.Count > 0 && await db.Customers.CountAsync(c => custIds.Contains(c.Id), ct) != custIds.Count) throw new ValidationException("رقم عميل غير موجود في أحد الأسطر.");
            var supIds = built.Where(x => x.SupplierId != null).Select(x => x.SupplierId!.Value).Distinct().ToList();
            if (supIds.Count > 0 && await db.Suppliers.CountAsync(c => supIds.Contains(c.Id), ct) != supIds.Count) throw new ValidationException("رقم مورد غير موجود في أحد الأسطر.");
            decimal td = 0m, tc = 0m;
            foreach (var x in built)
            {
                td = MoneyMath.SafeAddAmount(td, x.DebitLocal, "إجمالي المدين");
                tc = MoneyMath.SafeAddAmount(tc, x.CreditLocal, "إجمالي الدائن");
            }
            if (td != tc) throw new ValidationException($"القيد غير متوازن: المدين {td:N3} والدائن {tc:N3}، الفرق {Math.Abs(td - tc):N3}.");
            if (td == 0) throw new ValidationException("مجموع القيد صفر.");
            var strategy = db.Database.CreateExecutionStrategy();
            try
            {
                return await strategy.ExecuteAsync(async () =>
                {
                    db.ChangeTracker.Clear();
                    await using var tx = await db.Database.BeginTransactionAsync(ct);
                    await db.Database.ExecuteSqlRawAsync(LockSql, ct);
                    await PeriodGuard.EnsureOpenAsync(db, dto.Date, ct);
                    JournalEntry j; string? old = null;
                    if (dto.Id == 0)
                    {
                        j = new JournalEntry { DocumentNumber = await _seq.NextNumberAsync(DocumentType.JournalEntry, ct), DocumentType = DocumentType.Manual, CreatedByUserId = _user.Id };
                        db.JournalEntries.Add(j);
                    }
                    else
                    {
                        j = await db.JournalEntries.Include(x => x.Lines).FirstOrDefaultAsync(x => x.Id == dto.Id, ct) ?? throw new ValidationException("القيد غير موجود.");
                        if (j.DocumentType != DocumentType.Manual) throw new ValidationException("هذا قيد آلي من مستند، ولا يعدل من هنا.");
                        if (j.IsPosted) throw new ValidationException("القيد مرحّل ولا يمكن تعديله. أنشئ قيداً عكسياً.");
                        await PeriodGuard.EnsureOpenAsync(db, j.EntryDate, ct);
                        if (dto.RowVersion != null) db.Entry(j).Property(x => x.RowVersion).OriginalValue = dto.RowVersion;
                        old = JsonSerializer.Serialize(new { j.DocumentNumber, j.TotalDebit, j.Description });
                        db.JournalEntryLines.RemoveRange(j.Lines); j.Lines.Clear();
                    }
                    j.EntryDate = dto.Date.Date; j.ReferenceNumber = reference.Length == 0 ? null : reference; j.Description = desc;
                    j.Notes = string.IsNullOrWhiteSpace(dto.Notes) ? null : dto.Notes.Trim(); j.IsRecurring = dto.IsRecurring;
                    j.TotalDebit = td; j.TotalCredit = tc; j.IsPosted = post;
                    foreach (var bl in built) j.Lines.Add(bl);
                    await db.SaveChangesAsync(ct);
                    await tx.CommitAsync(ct);
                    await _audit.LogAsync(post ? AuditAction.Post : (dto.Id == 0 ? AuditAction.Create : AuditAction.Update), EntryScreen, "JournalEntry", j.Id.ToString(),
                        old, JsonSerializer.Serialize(new { j.DocumentNumber, j.TotalDebit, j.IsPosted }));
                    DataChangeHub.Publish(null);
                    return new JournalSaveResult { Id = j.Id, DocumentNumber = j.DocumentNumber, IsPosted = j.IsPosted };
                });
            }
            catch (DbUpdateConcurrencyException) { throw new ValidationException("تغيّر القيد من مستخدم آخر. أعد فتحه."); }
            catch (OverflowException) { throw new ValidationException($"القيم المدخلة تتجاوز الحد الأقصى المسموح به ({MoneyMath.MaxAmount:N0})."); }
        }

        public async Task DeleteDraftAsync(int id, CancellationToken ct = default)
        {
            Need(EntryScreen, PermissionAction.Delete, "ليست لديك صلاحية حذف القيود.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var j = await db.JournalEntries.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new ValidationException("القيد غير موجود.");
            if (j.DocumentType != DocumentType.Manual) throw new ValidationException("القيد الآلي لا يحذف.");
            if (j.IsPosted) throw new ValidationException("لا يحذف قيد مرحّل.");
            db.JournalEntries.Remove(j);
            await db.SaveChangesAsync(ct);
            await _audit.LogAsync(AuditAction.Delete, EntryScreen, "JournalEntry", id.ToString(), j.DocumentNumber, null);
            DataChangeHub.Publish(null);
        }

        public async Task<List<JournalListRow>> ListAsync(DocumentType? type, DateTime? from, DateTime? to, bool? posted, CancellationToken ct = default)
        {
            Need(PostScreen, PermissionAction.View, "ليست لديك صلاحية عرض القيود.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var q = db.JournalEntries.AsNoTracking().AsQueryable();
            if (type != null) q = q.Where(j => j.DocumentType == type);
            if (from != null) q = q.Where(j => j.EntryDate >= from.Value.Date);
            if (to != null) q = q.Where(j => j.EntryDate <= to.Value.Date);
            if (posted != null) q = q.Where(j => j.IsPosted == posted);
            var rows = await q.OrderByDescending(j => j.EntryDate).ThenByDescending(j => j.Id).Take(1000)
                .Select(j => new JournalListRow { Id = j.Id, DocumentNumber = j.DocumentNumber, Date = j.EntryDate, DocumentType = j.DocumentType, Description = j.Description,
                    TotalDebit = j.TotalDebit, TotalCredit = j.TotalCredit, IsPosted = j.IsPosted }).ToListAsync(ct);
            foreach (var r in rows) r.CanUnpost = r.IsPosted && r.DocumentType == DocumentType.Manual;
            return rows;
        }

        private async Task<(int, List<string>)> SetPostedAsync(IEnumerable<int> ids, bool post, CancellationToken ct)
        {
            Need(PostScreen, PermissionAction.Post, post ? "ليست لديك صلاحية الترحيل." : "ليست لديك صلاحية إلغاء الترحيل.");
            var done = 0; var failed = new List<string>();
            foreach (var id in ids.Distinct())
            {
                await using var db = await _factory.CreateDbContextAsync(ct);
                var strategy = db.Database.CreateExecutionStrategy();
                string num = id.ToString();
                try
                {
                    await strategy.ExecuteAsync(async () =>
                    {
                        db.ChangeTracker.Clear();
                        await using var tx = await db.Database.BeginTransactionAsync(ct);
                        await db.Database.ExecuteSqlRawAsync(LockSql, ct);
                        var j = await db.JournalEntries.FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new ValidationException("غير موجود.");
                        num = j.DocumentNumber;
                        if (j.DocumentType != DocumentType.Manual) throw new ValidationException(post ? "قيد آلي (مرحّل بمستنده)." : "قيد آلي لا يفك ترحيله، يُعكس بمستنده.");
                        if (j.IsPosted == post) throw new ValidationException(post ? "مرحّل أصلاً." : "غير مرحّل أصلاً.");
                        if (post && j.TotalDebit != j.TotalCredit) throw new ValidationException("غير متوازن.");
                        await PeriodGuard.EnsureOpenAsync(db, j.EntryDate, ct);
                        j.IsPosted = post;
                        await db.SaveChangesAsync(ct);
                        await tx.CommitAsync(ct);
                    });
                    await _audit.LogAsync(post ? AuditAction.Post : AuditAction.Update, PostScreen, "JournalEntry", id.ToString(), null, null, post ? "ترحيل" : "إلغاء ترحيل");
                    done++;
                }
                catch (Exception ex) when (ex is ValidationException) { failed.Add($"{num}: {ex.Message}"); }
            }
            if (done > 0) DataChangeHub.Publish(null);
            return (done, failed);
        }

        public Task<(int Done, List<string> Failed)> PostAsync(IEnumerable<int> ids, CancellationToken ct = default) => SetPostedAsync(ids, true, ct);
        public Task<(int Done, List<string> Failed)> UnpostAsync(IEnumerable<int> ids, CancellationToken ct = default) => SetPostedAsync(ids, false, ct);

        public async Task<List<FiscalPeriod>> GetPeriodsAsync(CancellationToken ct = default)
        {
            Need(PostScreen, PermissionAction.View, "ليست لديك صلاحية عرض الفترات المالية.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            await EnsureYearAsync(db, DateTime.Today.Year, ct);
            return await db.FiscalPeriods.AsNoTracking().OrderByDescending(p => p.StartDate).ToListAsync(ct);
        }

        internal static async Task EnsureYearAsync(DBContext db, int year, CancellationToken ct)
        {
            if (await db.FiscalYears.AnyAsync(y => y.StartDate.Year == year, ct)) return;
            var y = new FiscalYear { Name = $"السنة المالية {year}", StartDate = new DateTime(year, 1, 1), EndDate = new DateTime(year, 12, 31) };
            for (int m = 1; m <= 12; m++)
                y.Periods.Add(new FiscalPeriod { Name = $"{Months[m - 1]} {year}", StartDate = new DateTime(year, m, 1), EndDate = new DateTime(year, m, DateTime.DaysInMonth(year, m)) });
            db.FiscalYears.Add(y);
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException) { db.Entry(y).State = EntityState.Detached; foreach (var p in y.Periods) db.Entry(p).State = EntityState.Detached; }
        }

        public async Task<bool> CreateYearAsync(int year, CancellationToken ct = default)
        {
            Need(PostScreen, PermissionAction.Post, "ليست لديك صلاحية إنشاء الفترات المالية.");
            if (year < 2000 || year > 2100) throw new ValidationException("السنة خارج النطاق المسموح (2000 - 2100).");
            await using var db = await _factory.CreateDbContextAsync(ct);
            if (await db.FiscalYears.AnyAsync(y => y.StartDate.Year == year, ct)) return false;
            await EnsureYearAsync(db, year, ct);
            await _audit.LogAsync(AuditAction.Create, PostScreen, "FiscalYear", year.ToString(), null, null, $"إنشاء فترات السنة المالية {year}");
            DataChangeHub.Publish(null);
            return true;
        }

        public async Task SetPeriodClosedAsync(int periodId, bool closed, CancellationToken ct = default)
        {
            Need(PostScreen, PermissionAction.Post, "ليست لديك صلاحية إقفال الفترات.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var p = await db.FiscalPeriods.Include(x => x.FiscalYear).FirstOrDefaultAsync(x => x.Id == periodId, ct) ?? throw new ValidationException("الفترة غير موجودة.");
            if (p.IsClosed == closed) return;
            if (!closed && p.FiscalYear.IsClosed) throw new ValidationException("السنة المالية مقفلة. افتح السنة أولاً.");
            if (closed && await db.JournalEntries.AnyAsync(j => !j.IsPosted && j.EntryDate >= p.StartDate && j.EntryDate <= p.EndDate, ct))
                throw new ValidationException("توجد قيود غير مرحّلة في هذه الفترة. رحّلها أو احذفها أولاً.");
            p.IsClosed = closed; p.ClosedAt = closed ? DateTime.Now : null; p.ClosedByUserId = closed ? _user.Id : null;
            await db.SaveChangesAsync(ct);
            await _audit.LogAsync(AuditAction.Update, PostScreen, "FiscalPeriod", p.Id.ToString(), null, null, closed ? $"إقفال {p.Name}" : $"فتح {p.Name}");
            DataChangeHub.Publish(null);
        }

        public async Task SetYearClosedAsync(int yearId, bool closed, CancellationToken ct = default)
        {
            Need(PostScreen, PermissionAction.Post, "ليست لديك صلاحية إقفال السنة.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var y = await db.FiscalYears.Include(x => x.Periods).FirstOrDefaultAsync(x => x.Id == yearId, ct) ?? throw new ValidationException("السنة غير موجودة.");
            if (closed && await db.JournalEntries.AnyAsync(j => !j.IsPosted && j.EntryDate >= y.StartDate && j.EntryDate <= y.EndDate, ct))
                throw new ValidationException("توجد قيود غير مرحّلة في هذه السنة. رحّلها أو احذفها أولاً.");
            y.IsClosed = closed; y.ClosedAt = closed ? DateTime.Now : null; y.ClosedByUserId = closed ? _user.Id : null;
            foreach (var p in y.Periods) { p.IsClosed = closed; p.ClosedAt = closed ? DateTime.Now : null; p.ClosedByUserId = closed ? _user.Id : null; }
            await db.SaveChangesAsync(ct);
            await _audit.LogAsync(AuditAction.Update, PostScreen, "FiscalYear", y.Id.ToString(), null, null, closed ? $"إقفال {y.Name}" : $"فتح {y.Name}");
            DataChangeHub.Publish(null);
        }
    }
}
