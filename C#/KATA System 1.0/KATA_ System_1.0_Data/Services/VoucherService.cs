using System.Text.Json;
using KATA__System_1._0_Data;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace KATASystem_1_0_Data.Services
{
    /// <summary>سندات القبض (عميل) والصرف (مورد) مع تخصيص على الفواتير المفتوحة وعكس السند المعتمد.</summary>
    public class VoucherService : IVoucherService
    {
        private const string Screen = "Accounting.PaymentVoucher";
        private const string LockSql = "DECLARE @r int; EXEC @r = sp_getapplock @Resource = N'KATA_Stock', @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 10000; IF @r < 0 RAISERROR('تعذر الحصول على قفل المخزون والحسابات، حاول بعد لحظات.', 16, 1);";
        private readonly IDbContextFactory<DBContext> _factory;
        private readonly IPermissionService _perm;
        private readonly IAuditService _audit;
        private readonly ISequenceService _seq;
        private readonly ICurrentUser _user;

        public VoucherService(IDbContextFactory<DBContext> factory, IPermissionService perm, IAuditService audit, ISequenceService seq, ICurrentUser user)
        { _factory = factory; _perm = perm; _audit = audit; _seq = seq; _user = user; }

        private void RequireView()
        {
            if (!_perm.Can(Screen, PermissionAction.View)) throw new ValidationException("ليست لديك صلاحية عرض السندات.");
        }

        // حسابات «مصروف» المسموح الصرف عليها من سند الصرف: فرعية نشطة غير موقوفة، تصنيفها مصروفات (عدا الحسابات التي يولدها النظام: التكلفة والخصم والجرد)
        // أو حقوق ملكية باسم يحوي «مسحوب» (المسحوبات الشخصية). المعرّف في القائمة سالب = -معرّف الحساب.
        private static readonly string[] SystemExpenseNumbers = { "5101", "5102", "5104" };
        private static bool IsAllowedExpenseAccount(Account a) =>
            a.AccountType == AccountType.Sub && a.IsActive && !a.IsSuspended
            && !SystemExpenseNumbers.Contains(a.AccountNumber)
            && (a.Category == AccountCategory.Expenses || (a.Category == AccountCategory.Equity && a.Name.Contains("مسحوب")));

        private static DocumentType DocOf(VoucherType t) => t == VoucherType.Receipt ? DocumentType.ReceiptVoucher : DocumentType.PaymentVoucher;
        private static string Label(VoucherType t) => t == VoucherType.Receipt ? "سند قبض" : "سند صرف";

        public async Task<VoucherLookups> GetLookupsAsync(VoucherType type, CancellationToken ct = default)
        {
            RequireView();
            await using var db = await _factory.CreateDbContextAsync(ct);
            var res = new VoucherLookups
            {
                Parties = type == VoucherType.Receipt
                    ? await db.Customers.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.Name).Select(c => new PartyOption { Id = c.Id, Name = c.Name }).ToListAsync(ct)
                    : await db.Suppliers.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.Name).Select(c => new PartyOption { Id = c.Id, Name = c.Name }).ToListAsync(ct),
                Currencies = await db.Currencies.AsNoTracking().Where(c => c.IsActive).OrderByDescending(c => c.IsBase).ThenBy(c => c.Code).ToListAsync(ct),
                CashBoxes = await SalesService.CashBoxesAsync(db, ct)
            };
            res.BaseCurrencyId = res.Currencies.FirstOrDefault(c => c.IsBase)?.Id;
            if (type == VoucherType.Payment)
            {
                var exp = (await db.Accounts.AsNoTracking().Where(a => a.AccountType == AccountType.Sub && a.IsActive && !a.IsSuspended).ToListAsync(ct))
                    .Where(IsAllowedExpenseAccount).OrderBy(a => a.AccountNumber, StringComparer.Ordinal);
                foreach (var a in exp) res.Parties.Add(new PartyOption { Id = -a.Id, Name = (a.Category == AccountCategory.Equity ? "مسحوبات: " : "مصروف: ") + a.Name });
            }
            return res;
        }

        public async Task<List<OpenInvoiceInfo>> GetOpenInvoicesAsync(VoucherType type, int partyId, CancellationToken ct = default)
        {
            RequireView();
            if (partyId <= 0) return new List<OpenInvoiceInfo>();   // حساب مصروف: لا فواتير
            await using var db = await _factory.CreateDbContextAsync(ct);
            if (type == VoucherType.Receipt)
                return await db.SalesInvoices.AsNoTracking()
                    .Where(i => i.CustomerId == partyId && i.Status == DocumentStatus.Posted && i.RemainingAmount > 0)
                    .OrderBy(i => i.DocumentDate).ThenBy(i => i.Id)
                    .Select(i => new OpenInvoiceInfo { Id = i.Id, Number = i.DocumentNumber, Date = i.DocumentDate, NetTotal = i.NetTotal, Remaining = i.RemainingAmount, CurrencyId = i.CurrencyId, ExchangeRate = i.ExchangeRate })
                    .ToListAsync(ct);
            return await db.PurchaseInvoices.AsNoTracking()
                .Where(i => i.SupplierId == partyId && i.Status == DocumentStatus.Posted && i.RemainingAmount > 0)
                .OrderBy(i => i.DocumentDate).ThenBy(i => i.Id)
                .Select(i => new OpenInvoiceInfo { Id = i.Id, Number = i.DocumentNumber, Date = i.DocumentDate, NetTotal = i.NetTotal, Remaining = i.RemainingAmount, CurrencyId = i.CurrencyId, ExchangeRate = i.ExchangeRate })
                .ToListAsync(ct);
        }

        public async Task<string> PeekNextNumberAsync(VoucherType type, CancellationToken ct = default)
        {
            RequireView();
            return await _seq.PeekNextNumberAsync(DocOf(type), ct);
        }

        private static IQueryable<Voucher> Graph(IQueryable<Voucher> q) => q
            .Include(v => v.Customer).Include(v => v.Supplier).Include(v => v.CashAccount).Include(v => v.Account)
            .Include(v => v.Allocations).ThenInclude(a => a.SalesInvoice)
            .Include(v => v.Allocations).ThenInclude(a => a.PurchaseInvoice);

        public async Task<Voucher?> GetAsync(int id, CancellationToken ct = default)
        {
            RequireView();
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await Graph(db.Vouchers.AsNoTracking()).FirstOrDefaultAsync(v => v.Id == id, ct);
        }

        public async Task<List<Voucher>> FindByNumberAsync(string key, CancellationToken ct = default)
        {
            RequireView();
            key = (key ?? string.Empty).Trim();
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await Graph(db.Vouchers.AsNoTracking().Where(v => v.DocumentNumber.Contains(key)).OrderByDescending(v => v.Id).Take(5)).ToListAsync(ct);
        }

        public async Task<List<int>> GetIdsAsync(VoucherType type, CancellationToken ct = default)
        {
            RequireView();
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await db.Vouchers.AsNoTracking().Where(v => v.VoucherType == type).OrderBy(v => v.Id).Select(v => v.Id).ToListAsync(ct);
        }

        public async Task<JournalEntry?> GetJournalAsync(int voucherId, bool reversal = false, CancellationToken ct = default)
        {
            RequireView();
            await using var db = await _factory.CreateDbContextAsync(ct);
            var v = await db.Vouchers.AsNoTracking().Where(x => x.Id == voucherId).Select(x => new { x.JournalEntryId, x.ReversalJournalEntryId }).FirstOrDefaultAsync(ct);
            var jid = reversal ? v?.ReversalJournalEntryId : v?.JournalEntryId;
            if (jid == null) return null;
            return await db.JournalEntries.AsNoTracking().Include(j => j.Lines).ThenInclude(l => l.Account).FirstOrDefaultAsync(j => j.Id == jid, ct);
        }

        public async Task DeleteDraftAsync(int id, CancellationToken ct = default)
        {
            if (!_perm.Can(Screen, PermissionAction.Delete)) throw new ValidationException("ليست لديك صلاحية حذف السندات.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var v = await db.Vouchers.Include(x => x.Allocations).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new ValidationException("السند غير موجود.");
            if (v.Status != DocumentStatus.Draft) throw new ValidationException("لا يمكن حذف سند معتمد. استخدم عكس السند.");
            var number = v.DocumentNumber;
            db.VoucherAllocations.RemoveRange(v.Allocations);
            db.Vouchers.Remove(v);
            await db.SaveChangesAsync(ct);
            await _audit.LogAsync(AuditAction.Delete, Screen, nameof(Voucher), id.ToString(), notes: number, force: true);
            DataChangeHub.Publish(null);
        }

        public Task<VoucherSaveResult> SaveDraftAsync(VoucherDto dto, CancellationToken ct = default) => SaveCoreAsync(dto, false, ct);
        public Task<VoucherSaveResult> PostAsync(VoucherDto dto, CancellationToken ct = default) => SaveCoreAsync(dto, true, ct);

        private async Task<VoucherSaveResult> SaveCoreAsync(VoucherDto dto, bool post, CancellationToken ct)
        {
            var isNew = dto.Id == 0;
            if (!_perm.Can(Screen, isNew ? PermissionAction.Add : PermissionAction.Edit)) throw new ValidationException("ليست لديك صلاحية حفظ السندات.");
            if (post && !_perm.Can(Screen, PermissionAction.Post)) throw new ValidationException("ليست لديك صلاحية اعتماد السندات.");

            // ---- مدخلات ----
            if (!Enum.IsDefined(dto.Type)) throw new ValidationException("نوع السند غير صالح.");
            if (!Enum.IsDefined(dto.PaymentMethod)) throw new ValidationException("طريقة الدفع غير صالحة (نقدي أو تحويل).");
            var isReceipt = dto.Type == VoucherType.Receipt;
            var notes = (dto.Notes ?? string.Empty).Trim();
            var receiver = (dto.ReceiverName ?? string.Empty).Trim();
            if (notes.Length > 500) throw new ValidationException("البيان لا يزيد عن 500 خانة.");
            if (receiver.Length > 150) throw new ValidationException("اسم المستلم/الدافع لا يزيد عن 150 خانة.");
            if (dto.Date.Date > DateTime.Today) throw new ValidationException("لا يمكن أن يكون تاريخ السند في المستقبل.");
            if (!isNew && dto.RowVersion == null) throw new ValidationException("أعد فتح السند قبل الحفظ.");
            var isExpense = !isReceipt && dto.PartyId < 0;
            if (dto.PartyId == 0 || (isReceipt && dto.PartyId < 0)) throw new ValidationException(isReceipt ? "اختر العميل." : "اختر المورد أو حساب المصروف.");
            if (isExpense && notes.Length == 0) throw new ValidationException("البيان مطلوب في سند صرف المصروفات (اكتب سبب الصرف).");
            if (isExpense && dto.Allocations.Any(a => a.Amount != 0)) throw new ValidationException("سند المصروف لا يخصص على فواتير.");
            if (dto.CashAccountId <= 0) throw new ValidationException("اختر الصندوق أو البنك.");
            if (dto.ExchangeRate <= 0) throw new ValidationException("سعر الصرف يجب أن يكون أكبر من صفر.");
            MoneyMath.EnsureRate(dto.ExchangeRate, "سعر الصرف");
            MoneyMath.EnsureAmount(dto.Amount, "مبلغ السند");
            var amount = MoneyMath.RoundAmount(dto.Amount);
            if (amount <= 0) throw new ValidationException("المبلغ يجب أن يكون أكبر من صفر.");
            var allocs = dto.Allocations.Where(a => a.Amount != 0).ToList();
            if (allocs.Any(a => a.Amount < 0)) throw new ValidationException("مبلغ التخصيص لا يكون سالباً.");
            foreach (var a in allocs) MoneyMath.EnsureAmount(a.Amount, "مبلغ التخصيص");
            if (allocs.GroupBy(a => a.InvoiceId).Any(g => g.Count() > 1)) throw new ValidationException("الفاتورة نفسها مخصصة أكثر من مرة.");
            allocs = allocs.Select(a => new VoucherAllocationDto { InvoiceId = a.InvoiceId, Amount = MoneyMath.RoundAmount(a.Amount) }).ToList();
            decimal allocSum = 0m;
            foreach (var a in allocs) allocSum = MoneyMath.SafeAddAmount(allocSum, a.Amount, "مجموع التخصيص");
            if (allocSum > amount) throw new ValidationException($"مجموع التخصيص ({allocSum:N3}) أكبر من مبلغ السند ({amount:N3}).");

            await using var db = await _factory.CreateDbContextAsync(ct);
            var preCur = await db.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.Id == dto.CurrencyId && c.IsActive, ct)
                ?? throw new ValidationException("العملة غير صالحة.");
            var preRate = preCur.IsBase ? 1m : MoneyMath.RoundPrice(dto.ExchangeRate);
            MoneyMath.EnsureRate(preRate, "سعر الصرف");
            _ = MoneyMath.ToLocal(amount, preRate);
            var docNumber = isNew ? await _seq.NextNumberAsync(DocOf(dto.Type), ct) : string.Empty;
            string? jeNumber = null;
            var strategy = db.Database.CreateExecutionStrategy();
            try
            {
                return await strategy.ExecuteAsync(async () =>
                {
                    db.ChangeTracker.Clear();
                    await using var tx = await db.Database.BeginTransactionAsync(ct);
                    await db.Database.ExecuteSqlRawAsync(LockSql, ct);   // القفل أول تعليمة (نفس قفل المخزون والمرتجعات)

                    // ---- الطرف وحسابه ----
                    string partyName; int? partyAccId; bool active;
                    if (isExpense)
                    {
                        var ea = await db.Accounts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == -dto.PartyId, ct) ?? throw new ValidationException("حساب المصروف غير موجود.");
                        if (!IsAllowedExpenseAccount(ea)) throw new ValidationException("الحساب المختار غير مسموح في سند المصروفات (يجب أن يكون حساب مصروف أو مسحوبات فرعياً نشطاً).");
                        partyName = ea.Name; partyAccId = ea.Id; active = true;
                    }
                    else if (isReceipt)
                    {
                        var c = await db.Customers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == dto.PartyId, ct) ?? throw new ValidationException("العميل غير موجود.");
                        partyName = c.Name; partyAccId = c.AccountId; active = c.IsActive;
                    }
                    else
                    {
                        var c = await db.Suppliers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == dto.PartyId, ct) ?? throw new ValidationException("المورد غير موجود.");
                        partyName = c.Name; partyAccId = c.AccountId; active = c.IsActive;
                    }
                    if (!active) throw new ValidationException(isReceipt ? "العميل موقوف." : "المورد موقوف.");
                    if (partyAccId == null) throw new ValidationException(isReceipt ? "العميل غير مربوط بحساب. اربطه من بطاقة العميل." : "المورد غير مربوط بحساب. اربطه من بطاقة المورد.");
                    var cur = await db.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.Id == dto.CurrencyId && c.IsActive, ct) ?? throw new ValidationException("العملة غير صالحة.");
                    var rate = cur.IsBase ? 1m : MoneyMath.RoundPrice(dto.ExchangeRate);
                    MoneyMath.EnsureRate(rate, "سعر الصرف");
                    var local = MoneyMath.ToLocal(amount, rate);
                    var partyAcc = await db.Accounts.AsNoTracking().FirstAsync(a => a.Id == partyAccId, ct);
                    if (partyAcc.CurrencyId != null && partyAcc.CurrencyId != cur.Id) throw new ValidationException("عملة حساب الطرف تختلف عن عملة السند.");
                    var cash = await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == dto.CashAccountId, ct) ?? throw new ValidationException("الصندوق المختار غير موجود.");
                    if (cash.AccountType != AccountType.Sub || !cash.IsActive || cash.IsSuspended) throw new ValidationException("الصندوق المختار يجب أن يكون حساباً فرعياً نشطاً.");
                    if (cash.CurrencyId != null && cash.CurrencyId != cur.Id) throw new ValidationException("عملة الصندوق المختار تختلف عن عملة السند.");
                    if (cash.Id == partyAccId) throw new ValidationException("الصندوق وحساب الطرف لا يكونان نفس الحساب.");

                    // ---- التخصيص: فواتير معتمدة للطرف نفسه، بنفس العملة وسعر الصرف، ولا يتجاوز المتبقي الحالي ----
                    var ids = allocs.Select(a => a.InvoiceId).ToList();
                    var remainings = new Dictionary<int, (decimal remaining, string number)>();
                    if (ids.Count > 0)
                    {
                        if (isReceipt)
                        {
                            var invs = await db.SalesInvoices.AsNoTracking().Where(i => ids.Contains(i.Id)).ToListAsync(ct);
                            foreach (var i in invs)
                            {
                                CheckInvoice(i.Status, i.CustomerId == dto.PartyId, i.CurrencyId, i.ExchangeRate, cur.Id, rate, i.DocumentNumber);
                                if (dto.Date.Date < i.DocumentDate.Date) throw new ValidationException($"تاريخ السند أقدم من تاريخ الفاتورة {i.DocumentNumber}.");
                                remainings[i.Id] = (i.RemainingAmount, i.DocumentNumber);
                            }
                        }
                        else
                        {
                            var invs = await db.PurchaseInvoices.AsNoTracking().Where(i => ids.Contains(i.Id)).ToListAsync(ct);
                            foreach (var i in invs)
                            {
                                CheckInvoice(i.Status, i.SupplierId == dto.PartyId, i.CurrencyId, i.ExchangeRate, cur.Id, rate, i.DocumentNumber);
                                if (dto.Date.Date < i.DocumentDate.Date) throw new ValidationException($"تاريخ السند أقدم من تاريخ الفاتورة {i.DocumentNumber}.");
                                remainings[i.Id] = (i.RemainingAmount, i.DocumentNumber);
                            }
                        }
                        if (remainings.Count != ids.Count) throw new ValidationException("إحدى الفواتير المخصصة غير موجودة.");
                        foreach (var a in allocs)
                            if (a.Amount > remainings[a.InvoiceId].remaining)
                                throw new ValidationException($"التخصيص على الفاتورة {remainings[a.InvoiceId].number} ({a.Amount:N3}) أكبر من متبقيها ({remainings[a.InvoiceId].remaining:N3}). أعد تحميل الفواتير المفتوحة.");
                    }
                    if (post) jeNumber = await _seq.NextNumberAsync(DocumentType.JournalEntry, ct);

                    Voucher v; string? old = null;
                    if (isNew)
                    {
                        v = new Voucher { DocumentNumber = docNumber, VoucherType = dto.Type, CreatedAt = DateTime.Now, CreatedByUserId = _user.Id };
                        db.Vouchers.Add(v);
                    }
                    else
                    {
                        v = await db.Vouchers.Include(x => x.Allocations).FirstOrDefaultAsync(x => x.Id == dto.Id, ct) ?? throw new ValidationException("السند غير موجود.");
                        if (v.Status != DocumentStatus.Draft) throw new ValidationException("السند معتمد ولا يمكن تعديله. استخدم عكس السند.");
                        if (v.VoucherType != dto.Type) throw new ValidationException("لا يمكن تغيير نوع السند المحفوظ.");
                        if (dto.RowVersion != null) db.Entry(v).Property(p => p.RowVersion).OriginalValue = dto.RowVersion;
                        old = JsonSerializer.Serialize(new { v.DocumentNumber, v.Amount, v.CustomerId, v.SupplierId });
                        db.VoucherAllocations.RemoveRange(v.Allocations);
                        v.Allocations.Clear();
                    }
                    v.VoucherDate = dto.Date.Date;
                    v.CashAccountId = cash.Id; v.CurrencyId = cur.Id; v.ExchangeRate = rate;
                    v.BeneficiaryType = isReceipt ? BeneficiaryType.Customer : (isExpense ? BeneficiaryType.Account : BeneficiaryType.Supplier);
                    v.CustomerId = isReceipt ? dto.PartyId : null; v.SupplierId = (isReceipt || isExpense) ? null : dto.PartyId;
                    v.AccountId = isExpense ? partyAccId : null;
                    v.BeneficiaryName = partyName; v.ReceiverName = receiver.Length == 0 ? null : receiver;
                    v.Amount = amount; v.PaymentMethod = dto.PaymentMethod;
                    v.Description = notes.Length == 0 ? null : notes; { var rm = (dto.Remarks ?? string.Empty).Trim(); v.Notes = rm.Length == 0 ? null : (rm.Length > 500 ? rm[..500] : rm); }
                    foreach (var a in allocs)
                        v.Allocations.Add(new VoucherAllocation
                        {
                            Amount = a.Amount,
                            SalesInvoiceId = isReceipt ? a.InvoiceId : null,
                            PurchaseInvoiceId = isReceipt ? null : a.InvoiceId
                        });
                    await db.SaveChangesAsync(ct);

                    if (post)
                    {
                        var desc = $"{Label(dto.Type)} رقم {v.DocumentNumber} - {partyName}";
                        await PeriodGuard.EnsureOpenAsync(db, v.VoucherDate, ct);
                        var je = new JournalEntry
                        {
                            DocumentNumber = jeNumber!, EntryDate = v.VoucherDate, DocumentType = DocOf(dto.Type),
                            SourceDocumentId = v.Id, ReferenceNumber = v.DocumentNumber, Description = desc,
                            IsPosted = true, CreatedByUserId = _user.Id, CreatedAt = DateTime.Now,
                            TotalDebit = local, TotalCredit = local
                        };
                        JournalEntryLine L(int accId, bool debit, int? custId, int? suppId, string d) => new()
                        {
                            AccountId = accId, CurrencyId = cur.Id, ExchangeRate = rate,
                            DebitLocal = debit ? local : 0, DebitForeign = debit ? amount : 0,
                            CreditLocal = debit ? 0 : local, CreditForeign = debit ? 0 : amount,
                            CustomerId = custId, SupplierId = suppId, Description = d
                        };
                        if (isReceipt)
                        {
                            je.Lines.Add(L(cash.Id, true, null, null, "استلام من العميل"));
                            je.Lines.Add(L(partyAccId!.Value, false, dto.PartyId, null, $"عميل: {partyName}"));
                        }
                        else
                        {
                            je.Lines.Add(L(partyAccId!.Value, true, null, isExpense ? null : dto.PartyId, isExpense ? $"مصروف: {partyName}" : $"مورد: {partyName}"));
                            je.Lines.Add(L(cash.Id, false, null, null, isExpense ? "صرف مصروف" : "دفع للمورد"));
                        }
                        db.JournalEntries.Add(je);
                        await db.SaveChangesAsync(ct);
                        v.JournalEntryId = je.Id;
                        v.Status = DocumentStatus.Posted;
                        await db.SaveChangesAsync(ct);
                        foreach (var a in allocs)
                        {
                            if (isReceipt) await PartyLedgerService.RecomputeSalesInvoiceAsync(db, a.InvoiceId, ct);
                            else await PartyLedgerService.RecomputePurchaseInvoiceAsync(db, a.InvoiceId, ct);
                        }
                        await db.SaveChangesAsync(ct);
                    }

                    // تحذير فقط (قرار المستخدم: الصرف لا يُمنع): رصيد الصندوق/البنك بالعملة المحلية بعد هذا السند
                    var warnings = new List<string>();
                    if (post && !isReceipt)
                    {
                        var cashNet = await db.JournalEntryLines.Where(l => l.AccountId == cash.Id && l.JournalEntry.IsPosted)
                            .SumAsync(l => (decimal?)(l.DebitLocal - l.CreditLocal), ct) ?? 0m;
                        var cashBal = (cash.Nature == AccountNature.Debit ? cash.OpeningBalance : -cash.OpeningBalance) + cashNet;
                        if (cashBal < 0) warnings.Add($"تنبيه: رصيد {cash.Name} صار سالباً ({cashBal:N2}) بعد هذا السند. راجع الصندوق.");
                    }
                    await _audit.LogAsync(post ? AuditAction.Post : (isNew ? AuditAction.Create : AuditAction.Update), Screen, nameof(Voucher), v.Id.ToString(), old,
                        JsonSerializer.Serialize(new { v.DocumentNumber, v.Amount, v.CustomerId, v.SupplierId, Allocated = allocSum, v.Status }));
                    await tx.CommitAsync(ct);
                    DataChangeHub.Publish(null);
                    return new VoucherSaveResult { Id = v.Id, DocumentNumber = v.DocumentNumber, Status = v.Status, JournalNumber = jeNumber, RowVersion = v.RowVersion, Warnings = warnings };
                });
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ValidationException("تغيّر هذا السند أو إحدى الفواتير من مستخدم آخر. أعد فتحه وحاول من جديد.");
            }
            catch (OverflowException)
            {
                throw new ValidationException($"القيم المدخلة تتجاوز الحد الأقصى المسموح به ({MoneyMath.MaxAmount:N0}).");
            }
        }

        private static void CheckInvoice(DocumentStatus status, bool ownedByParty, int invCurrency, decimal invRate, int curId, decimal rate, string number)
        {
            if (status != DocumentStatus.Posted) throw new ValidationException($"الفاتورة {number} غير معتمدة.");
            if (!ownedByParty) throw new ValidationException($"الفاتورة {number} ليست لهذا الطرف.");
            if (invCurrency != curId) throw new ValidationException($"عملة الفاتورة {number} تختلف عن عملة السند.");
            if (invRate != rate) throw new ValidationException($"سعر صرف الفاتورة {number} ({invRate:0.######}) يختلف عن سعر صرف السند ({rate:0.######}). يُخصَّص السند فقط على فواتير بنفس سعر الصرف؛ اترك المبلغ دفعة على الحساب أو عدّل سعر الصرف.");
        }

        // ---------------------------------------------------------------------------------
        // عكس سند معتمد: قيد عكسي بتاريخ اليوم، السند يصبح ملغى، والفواتير المخصصة يعاد احتساب متبقيها.
        // ---------------------------------------------------------------------------------
        public async Task<VoucherSaveResult> ReverseAsync(int id, string reason, CancellationToken ct = default)
        {
            if (!_perm.Can(Screen, PermissionAction.Post)) throw new ValidationException("ليست لديك صلاحية عكس السندات.");
            reason = (reason ?? string.Empty).Trim();
            if (reason.Length == 0) throw new ValidationException("اكتب سبب عكس السند.");
            if (reason.Length > 300) throw new ValidationException("سبب العكس لا يزيد عن 300 خانة.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var jeNumber = await _seq.NextNumberAsync(DocumentType.JournalEntry, ct);
            var strategy = db.Database.CreateExecutionStrategy();
            try
            {
                return await strategy.ExecuteAsync(async () =>
                {
                    db.ChangeTracker.Clear();
                    await using var tx = await db.Database.BeginTransactionAsync(ct);
                    await db.Database.ExecuteSqlRawAsync(LockSql, ct);
                    var v = await db.Vouchers.Include(x => x.Allocations).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new ValidationException("السند غير موجود.");
                    if (v.Status == DocumentStatus.Cancelled) throw new ValidationException("السند معكوس مسبقاً.");
                    if (v.Status != DocumentStatus.Posted || v.JournalEntryId == null) throw new ValidationException("يُعكس السند المعتمد فقط. المسودة تُحذف.");
                    var orig = await db.JournalEntries.AsNoTracking().Include(j => j.Lines).FirstAsync(j => j.Id == v.JournalEntryId, ct);
                    var today = DateTime.Today;
                    await PeriodGuard.EnsureOpenAsync(db, DateTime.Today > v.VoucherDate ? DateTime.Today : v.VoucherDate, ct);
                    var rev = new JournalEntry
                    {
                        DocumentNumber = jeNumber, EntryDate = today > v.VoucherDate ? today : v.VoucherDate, DocumentType = orig.DocumentType,
                        SourceDocumentId = v.Id, ReferenceNumber = v.DocumentNumber,
                        Description = $"عكس {Label(v.VoucherType)} رقم {v.DocumentNumber} - {v.BeneficiaryName}: {reason}",
                        IsPosted = true, CreatedByUserId = _user.Id, CreatedAt = DateTime.Now,
                        TotalDebit = orig.TotalCredit, TotalCredit = orig.TotalDebit
                    };
                    foreach (var l in orig.Lines)
                        rev.Lines.Add(new JournalEntryLine
                        {
                            AccountId = l.AccountId, CurrencyId = l.CurrencyId, ExchangeRate = l.ExchangeRate,
                            DebitLocal = l.CreditLocal, DebitForeign = l.CreditForeign, CreditLocal = l.DebitLocal, CreditForeign = l.DebitForeign,
                            CustomerId = l.CustomerId, SupplierId = l.SupplierId, Description = "عكس: " + l.Description
                        });
                    db.JournalEntries.Add(rev);
                    await db.SaveChangesAsync(ct);
                    v.ReversalJournalEntryId = rev.Id; v.Status = DocumentStatus.Cancelled; v.CancelledAt = DateTime.Now; v.CancelReason = reason;
                    await db.SaveChangesAsync(ct);
                    foreach (var a in v.Allocations)
                    {
                        if (a.SalesInvoiceId != null) await PartyLedgerService.RecomputeSalesInvoiceAsync(db, a.SalesInvoiceId.Value, ct);
                        if (a.PurchaseInvoiceId != null) await PartyLedgerService.RecomputePurchaseInvoiceAsync(db, a.PurchaseInvoiceId.Value, ct);
                    }
                    await db.SaveChangesAsync(ct);
                    await _audit.LogAsync(AuditAction.Update, Screen, nameof(Voucher), v.Id.ToString(), JsonSerializer.Serialize(new { v.DocumentNumber, Status = DocumentStatus.Posted }),
                        JsonSerializer.Serialize(new { v.DocumentNumber, Status = v.Status, reason }), notes: "عكس سند", force: true);
                    await tx.CommitAsync(ct);
                    DataChangeHub.Publish(null);
                    return new VoucherSaveResult { Id = v.Id, DocumentNumber = v.DocumentNumber, Status = v.Status, JournalNumber = jeNumber, RowVersion = v.RowVersion };
                });
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ValidationException("تغيّر هذا السند أو إحدى الفواتير من مستخدم آخر. أعد فتحه وحاول من جديد.");
            }
            catch (OverflowException)
            {
                throw new ValidationException($"القيم المدخلة تتجاوز الحد الأقصى المسموح به ({MoneyMath.MaxAmount:N0}).");
            }
        }
    }
}
