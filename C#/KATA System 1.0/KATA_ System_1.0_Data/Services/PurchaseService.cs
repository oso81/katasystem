using System.Text.Json;
using KATA__System_1._0_Data;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace KATASystem_1_0_Data.Services
{
    public class PurchaseService : IPurchaseService
    {
        private const string Screen = "Purchases.PurchaseInvoice";
        private const string ScreenManage = "Purchases.Management";
        private readonly IDbContextFactory<DBContext> _factory;
        private readonly IPermissionService _perm;
        private readonly IAuditService _audit;
        private readonly ISequenceService _seq;
        private readonly ICurrentUser _user;

        public PurchaseService(IDbContextFactory<DBContext> factory, IPermissionService perm, IAuditService audit, ISequenceService seq, ICurrentUser user)
        { _factory = factory; _perm = perm; _audit = audit; _seq = seq; _user = user; }

        private void RequireView()
        {
            if (!_perm.Can(Screen, PermissionAction.View) && !_perm.Can(ScreenManage, PermissionAction.View))
                throw new ValidationException("ليست لديك صلاحية عرض فواتير المشتريات.");
        }

        public async Task<PurchaseLookups> GetLookupsAsync(CancellationToken ct = default)
        {
            RequireView();
            await using var db = await _factory.CreateDbContextAsync(ct);
            var res = new PurchaseLookups
            {
                Suppliers = await db.Suppliers.AsNoTracking().Where(s => s.IsActive).OrderBy(s => s.Name).ToListAsync(ct),
                Warehouses = await db.Warehouses.AsNoTracking().Where(w => w.IsActive).OrderBy(w => w.Name).ToListAsync(ct),
                Currencies = await db.Currencies.AsNoTracking().Where(c => c.IsActive).OrderByDescending(c => c.IsBase).ThenBy(c => c.Code).ToListAsync(ct)
            };
            res.DefaultWarehouseId = res.Warehouses.FirstOrDefault(w => w.IsDefault)?.Id ?? res.Warehouses.FirstOrDefault()?.Id;
            res.BaseCurrencyId = res.Currencies.FirstOrDefault(c => c.IsBase)?.Id;

            var st = await db.AccountingSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == 1, ct);
            if (st != null)
            {
                // الصناديق والبنوك: الحساب الافتراضي للصندوق والبنك وأشقاؤهما تحت نفس الأب (فرعية ونشطة)
                var seeds = new[] { st.CashAccountId, st.BankAccountId }.Where(x => x != null).Select(x => x!.Value).ToList();
                var parents = await db.Accounts.AsNoTracking().Where(a => seeds.Contains(a.Id)).Select(a => a.ParentId).Distinct().ToListAsync(ct);
                var exclude = new[] { st.CustomersAccountId, st.InventoryAccountId, st.InputTaxAccountId, st.SuppliersAccountId, st.OutputTaxAccountId }
                    .Where(x => x != null).Select(x => x!.Value).ToList();
                res.CashBoxes = await db.Accounts.AsNoTracking()
                    .Where(a => a.AccountType == AccountType.Sub && a.IsActive && !a.IsSuspended &&
                                (seeds.Contains(a.Id) || (parents.Contains(a.ParentId) && !exclude.Contains(a.Id))))
                    .OrderBy(a => a.AccountNumber).ToListAsync(ct);
            }
            return res;
        }

        public async Task<List<Item>> GetItemChoicesAsync(CancellationToken ct = default)
        {
            RequireView();
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await db.Items.AsNoTracking().Where(i => i.IsActive)
                .Include(i => i.Units).ThenInclude(u => u.Unit)
                .Include(i => i.Units).ThenInclude(u => u.Barcodes)
                .AsSplitQuery().OrderBy(i => i.Code).ToListAsync(ct);
        }

        public Task<string> PeekNextNumberAsync(CancellationToken ct = default)
            => _seq.PeekNextNumberAsync(DocumentType.PurchaseInvoice, ct);

        private static IQueryable<PurchaseInvoice> WithGraph(IQueryable<PurchaseInvoice> q) => q
            .Include(p => p.Supplier).Include(p => p.Warehouse).Include(p => p.Currency)
            .Include(p => p.Lines).ThenInclude(l => l.Item)
            .Include(p => p.Lines).ThenInclude(l => l.ItemUnit).ThenInclude(u => u.Unit)
            .Include(p => p.Lines).ThenInclude(l => l.ItemUnit).ThenInclude(u => u.Barcodes)
            .AsSplitQuery();

        public async Task<List<PurchaseInvoice>> GetInvoicesAsync(PurchaseFilter filter, CancellationToken ct = default)
        {
            RequireView();
            await using var db = await _factory.CreateDbContextAsync(ct);
            var q = db.PurchaseInvoices.AsNoTracking().AsQueryable();
            if (filter.SupplierId != null) q = q.Where(p => p.SupplierId == filter.SupplierId);
            if (filter.WarehouseId != null) q = q.Where(p => p.WarehouseId == filter.WarehouseId);
            if (filter.PaymentMethod != null) q = q.Where(p => p.PaymentMethod == filter.PaymentMethod);
            if (filter.Status != null) q = q.Where(p => p.Status == filter.Status);
            if (filter.Date != null)
            {
                var d = filter.Date.Value.Date;
                q = q.Where(p => p.DocumentDate >= d && p.DocumentDate < d.AddDays(1));
            }
            // أحدث 1000 فاتورة كحد أعلى حتى لا تثقل الشاشة؛ الفلاتر تضيّق النتيجة داخل هذا الحد
            return await WithGraph(q.OrderByDescending(p => p.DocumentDate).ThenByDescending(p => p.Id).Take(1000)).ToListAsync(ct);
        }

        public async Task<PurchaseInvoice?> GetAsync(int id, CancellationToken ct = default)
        {
            RequireView();
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await WithGraph(db.PurchaseInvoices.AsNoTracking()).FirstOrDefaultAsync(p => p.Id == id, ct);
        }

        public async Task<List<int>> GetIdsAsync(CancellationToken ct = default)
        {
            RequireView();
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await db.PurchaseInvoices.AsNoTracking().OrderBy(p => p.Id).Select(p => p.Id).ToListAsync(ct);
        }

        public async Task<JournalEntry?> GetJournalAsync(int invoiceId, CancellationToken ct = default)
        {
            RequireView();
            await using var db = await _factory.CreateDbContextAsync(ct);
            var jid = await db.PurchaseInvoices.AsNoTracking().Where(p => p.Id == invoiceId).Select(p => p.JournalEntryId).FirstOrDefaultAsync(ct);
            if (jid == null) return null;
            return await db.JournalEntries.AsNoTracking().Include(j => j.Lines).ThenInclude(l => l.Account).FirstOrDefaultAsync(j => j.Id == jid, ct);
        }

        public Task<PurchaseSaveResult> SaveDraftAsync(PurchaseInvoiceDto dto, CancellationToken ct = default) => SaveCoreAsync(dto, post: false, ct);
        public Task<PurchaseSaveResult> PostAsync(PurchaseInvoiceDto dto, CancellationToken ct = default) => SaveCoreAsync(dto, post: true, ct);

        public async Task DeleteDraftAsync(int id, CancellationToken ct = default)
        {
            if (!_perm.Can(Screen, PermissionAction.Delete)) throw new ValidationException("ليست لديك صلاحية حذف فواتير المشتريات.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var inv = await db.PurchaseInvoices.Include(p => p.Lines).FirstOrDefaultAsync(p => p.Id == id, ct)
                ?? throw new ValidationException("الفاتورة غير موجودة.");
            if (inv.Status != DocumentStatus.Draft)
                throw new ValidationException("لا يمكن حذف فاتورة معتمدة. صحّحها بمرتجع مشتريات.");
            var number = inv.DocumentNumber;
            db.PurchaseInvoices.Remove(inv);
            await db.SaveChangesAsync(ct);
            await _audit.LogAsync(AuditAction.Delete, Screen, nameof(PurchaseInvoice), id.ToString(), notes: number, force: true);
        }

        private async Task<PurchaseSaveResult> SaveCoreAsync(PurchaseInvoiceDto dto, bool post, CancellationToken ct)
        {
            var isNew = dto.Id == 0;
            if (!_perm.Can(Screen, isNew ? PermissionAction.Add : PermissionAction.Edit))
                throw new ValidationException("ليست لديك صلاحية حفظ فواتير المشتريات.");
            if (post && !_perm.Can(Screen, PermissionAction.Post))
                throw new ValidationException("ليست لديك صلاحية اعتماد فواتير المشتريات.");

            // ---- تحقق من المدخلات (قبل أي قفل) ----
            var reference = (dto.Reference ?? string.Empty).Trim();
            var notes = (dto.Notes ?? string.Empty).Trim();
            if (reference.Length > 50) throw new ValidationException("مرجع الفاتورة لا يزيد عن 50 خانة.");
            if (notes.Length > 500) throw new ValidationException("البيان لا يزيد عن 500 خانة.");
            if (dto.Date.Date > DateTime.Today) throw new ValidationException("لا يمكن أن يكون تاريخ الفاتورة في المستقبل.");
            if (!isNew && dto.RowVersion == null) throw new ValidationException("أعد فتح الفاتورة قبل الحفظ.");
            if (!Enum.IsDefined(dto.PaymentMethod)) throw new ValidationException("طريقة الدفع غير صالحة (نقدي أو آجل أو تحويل).");
            if (dto.SupplierId <= 0) throw new ValidationException("اختر المورد.");
            if (dto.WarehouseId <= 0) throw new ValidationException("اختر المستودع.");
            if (dto.CurrencyId <= 0) throw new ValidationException("اختر العملة.");
            if (dto.ExchangeRate <= 0) throw new ValidationException("سعر الصرف يجب أن يكون أكبر من صفر.");
            MoneyMath.EnsureRate(dto.ExchangeRate, "سعر الصرف");
            if (dto.Lines.Count == 0) throw new ValidationException("أضف صنفاً واحداً على الأقل.");
            if (dto.PaidAmount < 0) throw new ValidationException("المبلغ المدفوع لا يكون سالباً.");
            MoneyMath.EnsureAmount(dto.PaidAmount, "المبلغ المدفوع");
            foreach (var l in dto.Lines)
            {
                if (l.Quantity <= 0) throw new ValidationException("كمية كل صنف يجب أن تكون أكبر من صفر.");
                MoneyMath.EnsureQuantity(l.Quantity, "كمية الصنف");
                if (l.UnitPrice < 0) throw new ValidationException("سعر الوحدة لا يكون سالباً.");
                MoneyMath.EnsurePrice(l.UnitPrice, "سعر الوحدة");
                if (l.Discount < 0 || l.Tax < 0) throw new ValidationException("الخصم والضريبة لا يكونان سالبين.");
                MoneyMath.EnsureAmount(l.Discount, "خصم السطر");
                MoneyMath.EnsureAmount(l.Tax, "ضريبة السطر");
                var grossCheck = MoneyMath.SafeMultiplyAmount(l.Quantity, l.UnitPrice, "قيمة السطر");
                if (MoneyMath.RoundAmount(l.Discount) > grossCheck) throw new ValidationException("خصم السطر أكبر من قيمته.");
            }

            await using var db = await _factory.CreateDbContextAsync(ct);

            var supplier = await db.Suppliers.AsNoTracking().FirstOrDefaultAsync(s => s.Id == dto.SupplierId, ct)
                ?? throw new ValidationException("المورد غير موجود.");
            if (!supplier.IsActive) throw new ValidationException("المورد موقوف.");
            var wh = await db.Warehouses.AsNoTracking().FirstOrDefaultAsync(w => w.Id == dto.WarehouseId, ct)
                ?? throw new ValidationException("المستودع غير موجود.");
            if (!wh.IsActive) throw new ValidationException("المستودع موقوف.");
            var cur = await db.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.Id == dto.CurrencyId, ct)
                ?? throw new ValidationException("العملة غير موجودة.");
            if (!cur.IsActive) throw new ValidationException("العملة موقوفة.");
            var rate = cur.IsBase ? 1m : dto.ExchangeRate;
            MoneyMath.EnsureRate(rate, "سعر الصرف");

            var itemIds = dto.Lines.Select(l => l.ItemId).Distinct().ToList();
            var items = await db.Items.AsNoTracking().Where(i => itemIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, ct);
            var unitIds = dto.Lines.Select(l => l.ItemUnitId).Distinct().ToList();
            var units = await db.ItemUnits.AsNoTracking().Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, ct);
            foreach (var l in dto.Lines)
            {
                if (!items.TryGetValue(l.ItemId, out var it)) throw new ValidationException("أحد الأصناف غير موجود.");
                if (!it.IsActive) throw new ValidationException($"الصنف «{it.Name}» موقوف.");
                if (!units.TryGetValue(l.ItemUnitId, out var u) || u.ItemId != l.ItemId)
                    throw new ValidationException($"وحدة الصنف «{it.Name}» غير صحيحة.");
            }

            // ---- حساب المبالغ في الخدمة (لا نثق بأرقام الشاشة) ----
            decimal subTotal = 0, totalDisc = 0, totalTax = 0, net = 0;
            var calc = new List<(PurchaseLineDto dto, ItemUnit unit, decimal qty, decimal unitPrice, decimal discount, decimal tax, decimal baseQty, decimal lineNet, decimal unitCost)>();
            foreach (var l in dto.Lines)
            {
                var u = units[l.ItemUnitId];
                var qty = MoneyMath.RoundPrice(l.Quantity);
                var unitPrice = MoneyMath.RoundPrice(l.UnitPrice);
                var disc = MoneyMath.RoundAmount(l.Discount);
                var tax = MoneyMath.RoundAmount(l.Tax);
                var gross = MoneyMath.SafeMultiplyAmount(qty, unitPrice, "قيمة السطر");
                if (disc > gross) throw new ValidationException("خصم السطر أكبر من قيمته.");
                var netBeforeTax = MoneyMath.SafeSubtractAmount(gross, disc, "صافي السطر");
                var lineTotal = MoneyMath.SafeAddAmount(netBeforeTax, tax, "إجمالي السطر");
                var baseQty = MoneyMath.SafeBaseQuantity(qty, u.ConversionFactor, "الكمية الأساسية");
                if (baseQty <= 0) throw new ValidationException("معامل تحويل الوحدة غير صالح.");
                // تكلفة الوحدة الأساسية بالعملة الأساسية = (قيمة السطر بعد الخصم، بدون ضريبة المدخلات) × سعر الصرف ÷ الكمية الأساسية
                var localNetLine = MoneyMath.SafeMultiplyRaw(netBeforeTax, rate, "قيمة السطر بالعملة الأساسية");
                var unitCost = MoneyMath.SafeDividePrice(localNetLine, baseQty, "تكلفة الوحدة");
                if (unitPrice > 0) MoneyMath.SafeMultiplyPrice(unitPrice, rate, "آخر سعر شراء");
                subTotal = MoneyMath.SafeAddAmount(subTotal, gross, "إجمالي الفاتورة قبل الخصم");
                totalDisc = MoneyMath.SafeAddAmount(totalDisc, disc, "إجمالي الخصم");
                totalTax = MoneyMath.SafeAddAmount(totalTax, tax, "إجمالي الضريبة");
                net = MoneyMath.SafeAddAmount(net, lineTotal, "صافي الفاتورة");
                calc.Add((l, u, qty, unitPrice, disc, tax, baseQty, lineTotal, unitCost));
            }

            // الدفع: نقدي وتحويل = دفع كامل؛ آجل = المبلغ المكتوب
            var paid = dto.PaymentMethod is PaymentMethod.Cash or PaymentMethod.Transfer ? net : MoneyMath.RoundAmount(dto.PaidAmount);
            MoneyMath.EnsureAmount(paid, "المبلغ المدفوع");
            if (paid > net) throw new ValidationException("المبلغ المدفوع أكبر من إجمالي الفاتورة.");
            var remaining = MoneyMath.SafeSubtractAmount(net, paid, "المبلغ المتبقي");

            // التحقق من التحويل للعملة الأساسية قبل حجز رقم المستند أو البدء بالمعاملة
            var localNet = MoneyMath.ToLocal(net, rate);
            var localTax = MoneyMath.ToLocal(totalTax, rate);
            var localPaid = MoneyMath.ToLocal(paid, rate);
            var localRemain = MoneyMath.SafeSubtractAmount(localNet, localPaid, "المبلغ المتبقي بالعملة الأساسية");
            var localInventory = MoneyMath.SafeSubtractAmount(localNet, localTax, "قيمة المخزون بالعملة الأساسية");
            Account? cashBox = null;
            if (paid > 0)
            {
                if (dto.CashAccountId == null) throw new ValidationException("اختر الصندوق أو البنك الذي سيُدفع منه.");
                cashBox = await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == dto.CashAccountId, ct)
                    ?? throw new ValidationException("الصندوق المختار غير موجود.");
                if (cashBox.AccountType != AccountType.Sub || !cashBox.IsActive || cashBox.IsSuspended)
                    throw new ValidationException("الصندوق المختار يجب أن يكون حساباً فرعياً نشطاً.");
                if (cashBox.CurrencyId != null && cashBox.CurrencyId != dto.CurrencyId)
                    throw new ValidationException("عملة الصندوق المختار تختلف عن عملة الفاتورة.");
            }

            // ---- شروط الاعتماد ----
            AccountingSetting? st = null;
            if (post)
            {
                st = await db.AccountingSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == 1, ct);
                if (net <= 0) throw new ValidationException("لا يمكن اعتماد فاتورة إجماليها صفر.");
                if (supplier.AccountId == null) throw new ValidationException("المورد غير مربوط بحساب. اربطه من بطاقة المورد قبل الاعتماد.");
                var supAcc = await db.Accounts.AsNoTracking().FirstAsync(a => a.Id == supplier.AccountId, ct);
                if (supAcc.CurrencyId != null && supAcc.CurrencyId != dto.CurrencyId)
                    throw new ValidationException("عملة حساب المورد تختلف عن عملة الفاتورة.");
                var invId = st?.InventoryAccountId ?? throw new ValidationException("حساب المخزون غير مضبوط في إعدادات الحسابات.");
                var accIds = new List<int> { invId, supplier.AccountId.Value };
                if (totalTax > 0) accIds.Add(st.InputTaxAccountId ?? throw new ValidationException("حساب ضريبة المدخلات غير مضبوط في إعدادات الحسابات."));
                var okCount = await db.Accounts.AsNoTracking().CountAsync(a => accIds.Contains(a.Id) && a.IsActive && !a.IsSuspended && a.AccountType == AccountType.Sub, ct);
                if (okCount != accIds.Distinct().Count()) throw new ValidationException("أحد حسابات القيد (المخزون أو المورد أو الضريبة) غير فرعي أو موقوف.");
            }

            // الرقم يُحجز مرة واحدة عند أول حفظ (قد يُترك فراغ في الترقيم لو فشل الحفظ بعده)
            var docNumber = isNew ? await _seq.NextNumberAsync(DocumentType.PurchaseInvoice, ct) : string.Empty;
            string? jeNumber = null;

            var strategy = db.Database.CreateExecutionStrategy();
            try
            {
                return await strategy.ExecuteAsync(async () =>
                {
                    db.ChangeTracker.Clear();
                    await using var tx = await db.Database.BeginTransactionAsync(ct);
                    if (post)
                    {
                        // القفل أول تعليمة في المعاملة (قبل أي كتابة) لتفادي تشابك الأقفال مع شاشات أخرى
                        await db.Database.ExecuteSqlRawAsync("DECLARE @r int; EXEC @r = sp_getapplock @Resource = N'KATA_Stock', @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 10000; IF @r < 0 THROW 50003, N'تعذر الحصول على قفل المخزون، أعد المحاولة.', 1;", ct);
                        jeNumber = await _seq.NextNumberAsync(DocumentType.JournalEntry, ct);
                    }

                    PurchaseInvoice inv;
                    string? old = null;
                    if (isNew)
                    {
                        inv = new PurchaseInvoice { DocumentNumber = docNumber, CreatedAt = DateTime.Now, CreatedByUserId = _user.Id };
                        db.PurchaseInvoices.Add(inv);
                    }
                    else
                    {
                        inv = await db.PurchaseInvoices.Include(p => p.Lines).FirstOrDefaultAsync(p => p.Id == dto.Id, ct)
                            ?? throw new ValidationException("الفاتورة غير موجودة.");
                        if (inv.Status != DocumentStatus.Draft)
                            throw new ValidationException("الفاتورة معتمدة ولا يمكن تعديلها. صحّحها بمرتجع مشتريات.");
                        if (dto.RowVersion != null) db.Entry(inv).Property(p => p.RowVersion).OriginalValue = dto.RowVersion;
                        old = JsonSerializer.Serialize(new { inv.DocumentNumber, inv.SupplierId, inv.NetTotal, inv.PaidAmount });
                        db.PurchaseInvoiceLines.RemoveRange(inv.Lines);
                        inv.Lines.Clear();
                        inv.UpdatedAt = DateTime.Now;
                    }

                    inv.DocumentDate = dto.Date.Date;
                    inv.SupplierId = dto.SupplierId;
                    inv.WarehouseId = dto.WarehouseId;
                    inv.CurrencyId = dto.CurrencyId;
                    inv.ExchangeRate = rate;
                    inv.PaymentMethod = dto.PaymentMethod;
                    inv.CashAccountId = paid > 0 ? dto.CashAccountId : null;
                    inv.Reference = reference.Length == 0 ? null : reference;
                    inv.Description = notes.Length == 0 ? null : notes;
                    inv.SubTotal = subTotal; inv.TotalDiscount = totalDisc; inv.TotalTax = totalTax; inv.NetTotal = net;
                    inv.PaidAmount = paid; inv.RemainingAmount = remaining;
                    foreach (var c in calc)
                    {
                        inv.Lines.Add(new PurchaseInvoiceLine
                        {
                            ItemId = c.dto.ItemId, ItemUnitId = c.dto.ItemUnitId,
                            Quantity = c.qty, ReceivedQuantity = c.qty,
                            ConversionFactor = c.unit.ConversionFactor, BaseQuantity = c.baseQty,
                            UnitPrice = c.unitPrice, DiscountAmount = c.discount, TaxAmount = c.tax,
                            LineTotal = c.lineNet, UnitCost = c.unitCost
                        });
                    }
                    await db.SaveChangesAsync(ct);

                    if (post)
                    {
                        // 1) حركات المخزون والأرصدة (بالوحدة الأساسية)
                        foreach (var g in inv.Lines.GroupBy(l => l.ItemId))
                        {
                            decimal qty = 0m, val = 0m;
                            foreach (var l in g)
                            {
                                qty = MoneyMath.SafeAddStockQuantity(qty, l.BaseQuantity, "إجمالي الكمية الواردة");
                                var lineVal = MoneyMath.SafeMultiplyRaw(l.BaseQuantity, l.UnitCost, "قيمة المخزون الوارد");
                                try { val += lineVal; }
                                catch (OverflowException) { throw new ValidationException($"قيمة المخزون الوارد تتجاوز الحد الأقصى المسموح به ({MoneyMath.MaxAmount:N0})."); }
                            }
                            await StockCosting.ApplyInAsync(db, g.Key, inv.WarehouseId, qty, val, ct);
                        }
                        foreach (var l in inv.Lines)
                        {
                            db.StockMovements.Add(new StockMovement
                            {
                                ItemId = l.ItemId, WarehouseId = inv.WarehouseId, MovementType = StockMovementType.PurchaseIn,
                                Quantity = l.BaseQuantity, UnitCost = l.UnitCost, DocumentType = DocumentType.PurchaseInvoice,
                                DocumentId = inv.Id, DocumentNumber = inv.DocumentNumber, MovementDate = inv.DocumentDate
                            });
                            var iu = await db.ItemUnits.FirstAsync(u => u.Id == l.ItemUnitId, ct);
                            if (l.UnitPrice > 0) iu.LastPurchasePrice = MoneyMath.SafeMultiplyPrice(l.UnitPrice, rate, "آخر سعر شراء");
                        }

                        // 2) القيد المحاسبي: من ح/ المخزون (بعد الخصم) + ضريبة المدخلات ... إلى ح/ المورد (المتبقي) + الصندوق (المدفوع)
                        await PeriodGuard.EnsureOpenAsync(db, inv.DocumentDate, ct);
                        var je = new JournalEntry
                        {
                            DocumentNumber = jeNumber!, EntryDate = inv.DocumentDate, DocumentType = DocumentType.PurchaseInvoice,
                            SourceDocumentId = inv.Id, ReferenceNumber = inv.DocumentNumber,
                            Description = $"فاتورة مشتريات رقم {inv.DocumentNumber} - {supplier.Name}",
                            IsPosted = true, CreatedByUserId = _user.Id, CreatedAt = DateTime.Now,
                            TotalDebit = localNet, TotalCredit = localNet
                        };
                        JournalEntryLine L(int accId, decimal dLocal, decimal dForeign, decimal cLocal, decimal cForeign, int? supId, string desc) => new()
                        {
                            AccountId = accId, CurrencyId = inv.CurrencyId, ExchangeRate = rate,
                            DebitLocal = dLocal, DebitForeign = dForeign, CreditLocal = cLocal, CreditForeign = cForeign,
                            SupplierId = supId, Description = desc
                        };
                        if (localInventory > 0) je.Lines.Add(L(st!.InventoryAccountId!.Value, localInventory, MoneyMath.RoundAmount(net - totalTax), 0, 0, null, "مخزون - مشتريات"));
                        if (totalTax > 0) je.Lines.Add(L(st!.InputTaxAccountId!.Value, localTax, totalTax, 0, 0, null, "ضريبة مدخلات"));
                        if (localRemain > 0 || remaining > 0) je.Lines.Add(L(supplier.AccountId!.Value, 0, 0, localRemain, remaining, supplier.Id, $"مورد: {supplier.Name}"));
                        if (paid > 0) je.Lines.Add(L(cashBox!.Id, 0, 0, localPaid, paid, null, "دفعة نقدية للمورد"));
                        db.JournalEntries.Add(je);
                        await db.SaveChangesAsync(ct);

                        inv.JournalEntryId = je.Id;
                        inv.Status = DocumentStatus.Posted;
                        inv.UpdatedAt = DateTime.Now;
                        await db.SaveChangesAsync(ct);
                    }

                    await _audit.LogAsync(post ? AuditAction.Post : (isNew ? AuditAction.Create : AuditAction.Update), Screen, nameof(PurchaseInvoice), inv.Id.ToString(), old,
                        JsonSerializer.Serialize(new { inv.DocumentNumber, inv.SupplierId, inv.NetTotal, inv.PaidAmount, inv.Status }));
                    await tx.CommitAsync(ct);
                    DataChangeHub.Publish(null);   // بعد تثبيت المعاملة فعلياً
                    return new PurchaseSaveResult
                    {
                        Id = inv.Id, DocumentNumber = inv.DocumentNumber, Status = inv.Status, NetTotal = inv.NetTotal,
                        PaidAmount = inv.PaidAmount, RemainingAmount = inv.RemainingAmount, JournalNumber = jeNumber, RowVersion = inv.RowVersion
                    };
                });
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ValidationException("تغيّرت هذه الفاتورة أو رصيد المخزون من مستخدم آخر. أعد فتحها وحاول من جديد.");
            }
            catch (OverflowException)
            {
                throw new ValidationException($"القيم المدخلة تتجاوز الحد الأقصى المسموح به ({MoneyMath.MaxAmount:N0}).");
            }
        }
    }
}
