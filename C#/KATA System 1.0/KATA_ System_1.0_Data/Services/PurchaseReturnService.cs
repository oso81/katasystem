using System.Text.Json;
using KATA__System_1._0_Data;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace KATASystem_1_0_Data.Services
{
    public class PurchaseReturnService : IPurchaseReturnService
    {
        private const string Screen = "Purchases.PurchaseReturn";
        private readonly IDbContextFactory<DBContext> _factory;
        private readonly IPermissionService _perm;
        private readonly IAuditService _audit;
        private readonly ISequenceService _seq;
        private readonly ICurrentUser _user;

        public PurchaseReturnService(IDbContextFactory<DBContext> factory, IPermissionService perm, IAuditService audit, ISequenceService seq, ICurrentUser user)
        { _factory = factory; _perm = perm; _audit = audit; _seq = seq; _user = user; }

        private void RequireView()
        {
            if (!_perm.Can(Screen, PermissionAction.View)) throw new ValidationException("ليست لديك صلاحية عرض مرتجعات المشتريات.");
        }

        public async Task<List<ReturnInvoiceOption>> GetInvoiceOptionsAsync(int supplierId, CancellationToken ct = default)
        {
            RequireView();
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await db.PurchaseInvoices.AsNoTracking()
                .Where(p => p.SupplierId == supplierId && p.Status == DocumentStatus.Posted)
                .OrderByDescending(p => p.DocumentDate).ThenByDescending(p => p.Id).Take(300)
                .Select(p => new ReturnInvoiceOption { Id = p.Id, InvoiceNumber = p.DocumentNumber, Date = p.DocumentDate, NetTotal = p.NetTotal }).ToListAsync(ct);
        }

        // يجمع سطور الفاتورة حسب وحدة الصنف ويطرح ما سبق إرجاعه (مرتجعات معتمدة فقط)
        private static async Task<Dictionary<int, decimal>> ReturnedByUnitAsync(DBContext db, int invoiceId, CancellationToken ct)
            => await db.PurchaseReturnLines.AsNoTracking()
                .Where(l => l.PurchaseReturn.OriginalInvoiceId == invoiceId && l.PurchaseReturn.Status == DocumentStatus.Posted)
                .GroupBy(l => l.ItemUnitId).Select(g => new { g.Key, Qty = g.Sum(x => x.Quantity) })
                .ToDictionaryAsync(x => x.Key, x => x.Qty, ct);

        private static IQueryable<PurchaseInvoice> InvoiceGraph(IQueryable<PurchaseInvoice> q) => q
            .Include(p => p.Lines).ThenInclude(l => l.Item)
            .Include(p => p.Lines).ThenInclude(l => l.ItemUnit).ThenInclude(u => u.Unit)
            .Include(p => p.Lines).ThenInclude(l => l.ItemUnit).ThenInclude(u => u.Barcodes)
            .AsSplitQuery();

        public async Task<ReturnableInvoice?> GetReturnableAsync(int invoiceId, CancellationToken ct = default)
        {
            RequireView();
            await using var db = await _factory.CreateDbContextAsync(ct);
            var inv = await InvoiceGraph(db.PurchaseInvoices.AsNoTracking()).FirstOrDefaultAsync(p => p.Id == invoiceId, ct);
            if (inv == null) return null;
            if (inv.Status != DocumentStatus.Posted) throw new ValidationException("الفاتورة الأصلية غير معتمدة.");
            var returned = await ReturnedByUnitAsync(db, invoiceId, ct);
            var res = new ReturnableInvoice
            {
                InvoiceId = inv.Id, InvoiceNumber = inv.DocumentNumber, SupplierId = inv.SupplierId,
                WarehouseId = inv.WarehouseId, CurrencyId = inv.CurrencyId, ExchangeRate = inv.ExchangeRate
            };
            foreach (var g in inv.Lines.GroupBy(l => l.ItemUnitId))
            {
                var first = g.First();
                var q = g.Sum(l => l.Quantity);
                if (q <= 0) continue;
                var gross = g.Sum(l => MoneyMath.RoundAmount(l.Quantity * l.UnitPrice));
                res.Lines.Add(new ReturnableLineInfo
                {
                    ItemId = first.ItemId, ItemUnitId = g.Key, ItemName = first.Item.Name, UnitName = first.ItemUnit.Unit?.Name ?? string.Empty,
                    Barcode = first.ItemUnit.Barcodes.OrderByDescending(b => b.IsPrimary).Select(b => b.Barcode).FirstOrDefault() ?? string.Empty,
                    BoughtQuantity = q, ReturnedQuantity = returned.TryGetValue(g.Key, out var r) ? r : 0m,
                    UnitPrice = MoneyMath.RoundPrice(gross / q),
                    DiscountPerUnit = g.Sum(l => l.DiscountAmount) / q, TaxPerUnit = g.Sum(l => l.TaxAmount) / q
                });
            }
            return res;
        }

        public Task<string> PeekNextNumberAsync(CancellationToken ct = default)
            => _seq.PeekNextNumberAsync(DocumentType.PurchaseReturn, ct);

        private static IQueryable<PurchaseReturn> ReturnGraph(IQueryable<PurchaseReturn> q) => q
            .Include(p => p.Supplier).Include(p => p.Warehouse).Include(p => p.OriginalInvoice)
            .Include(p => p.Lines).ThenInclude(l => l.Item)
            .Include(p => p.Lines).ThenInclude(l => l.ItemUnit).ThenInclude(u => u.Unit)
            .Include(p => p.Lines).ThenInclude(l => l.ItemUnit).ThenInclude(u => u.Barcodes)
            .AsSplitQuery();

        public async Task<PurchaseReturn?> GetAsync(int id, CancellationToken ct = default)
        {
            RequireView();
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await ReturnGraph(db.PurchaseReturns.AsNoTracking()).FirstOrDefaultAsync(p => p.Id == id, ct);
        }

        public async Task<List<PurchaseReturn>> FindByNumberAsync(string key, CancellationToken ct = default)
        {
            RequireView();
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await ReturnGraph(db.PurchaseReturns.AsNoTracking().Where(p => p.DocumentNumber.Contains(key)).OrderByDescending(p => p.Id).Take(5)).ToListAsync(ct);
        }

        public async Task<List<int>> GetIdsAsync(CancellationToken ct = default)
        {
            RequireView();
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await db.PurchaseReturns.AsNoTracking().OrderBy(p => p.Id).Select(p => p.Id).ToListAsync(ct);
        }

        public async Task<JournalEntry?> GetJournalAsync(int returnId, CancellationToken ct = default)
        {
            RequireView();
            await using var db = await _factory.CreateDbContextAsync(ct);
            var jid = await db.PurchaseReturns.AsNoTracking().Where(p => p.Id == returnId).Select(p => p.JournalEntryId).FirstOrDefaultAsync(ct);
            if (jid == null) return null;
            return await db.JournalEntries.AsNoTracking().Include(j => j.Lines).ThenInclude(l => l.Account).FirstOrDefaultAsync(j => j.Id == jid, ct);
        }

        public async Task DeleteDraftAsync(int id, CancellationToken ct = default)
        {
            if (!_perm.Can(Screen, PermissionAction.Delete)) throw new ValidationException("ليست لديك صلاحية حذف مرتجعات المشتريات.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var ret = await db.PurchaseReturns.Include(p => p.Lines).FirstOrDefaultAsync(p => p.Id == id, ct)
                ?? throw new ValidationException("المرتجع غير موجود.");
            if (ret.Status != DocumentStatus.Draft) throw new ValidationException("لا يمكن حذف مرتجع معتمد.");
            var number = ret.DocumentNumber;
            db.PurchaseReturns.Remove(ret);
            await db.SaveChangesAsync(ct);
            await _audit.LogAsync(AuditAction.Delete, Screen, nameof(PurchaseReturn), id.ToString(), notes: number, force: true);
        }

        public Task<PurchaseSaveResult> SaveDraftAsync(PurchaseReturnDto dto, CancellationToken ct = default) => SaveCoreAsync(dto, false, ct);
        public Task<PurchaseSaveResult> PostAsync(PurchaseReturnDto dto, CancellationToken ct = default) => SaveCoreAsync(dto, true, ct);

        private async Task<PurchaseSaveResult> SaveCoreAsync(PurchaseReturnDto dto, bool post, CancellationToken ct)
        {
            var isNew = dto.Id == 0;
            if (!_perm.Can(Screen, isNew ? PermissionAction.Add : PermissionAction.Edit))
                throw new ValidationException("ليست لديك صلاحية حفظ مرتجعات المشتريات.");
            if (post && !_perm.Can(Screen, PermissionAction.Post))
                throw new ValidationException("ليست لديك صلاحية اعتماد مرتجعات المشتريات.");

            // ---- تحقق من المدخلات ----
            var notes = (dto.Notes ?? string.Empty).Trim();
            if (notes.Length > 500) throw new ValidationException("البيان لا يزيد عن 500 خانة.");
            if (dto.Date.Date > DateTime.Today) throw new ValidationException("لا يمكن أن يكون تاريخ المرتجع في المستقبل.");
            if (!isNew && dto.RowVersion == null) throw new ValidationException("أعد فتح المرتجع قبل الحفظ.");
            if (!Enum.IsDefined(dto.PaymentMethod)) throw new ValidationException("طريقة الدفع غير صالحة (نقدي أو آجل أو تحويل).");
            if (dto.OriginalInvoiceId <= 0) throw new ValidationException("اختر الفاتورة الأصلية.");
            if (dto.WarehouseId <= 0) throw new ValidationException("اختر المستودع.");
            if (dto.RefundedAmount < 0) throw new ValidationException("المبلغ المسترد لا يكون سالباً.");
            MoneyMath.EnsureAmount(dto.RefundedAmount, "المبلغ المسترد");
            var lines = dto.Lines.Where(l => l.Quantity != 0).ToList();
            if (lines.Count == 0) throw new ValidationException("أدخل كمية مرتجعة لصنف واحد على الأقل.");
            if (lines.Any(l => l.Quantity < 0)) throw new ValidationException("كمية المرتجع لا تكون سالبة.");
            foreach (var l in lines) MoneyMath.EnsureQuantity(l.Quantity, "كمية المرتجع");
            if (lines.GroupBy(l => l.ItemUnitId).Any(g => g.Count() > 1)) throw new ValidationException("صنف مكرر في المرتجع.");

            await using var db = await _factory.CreateDbContextAsync(ct);
            var inv = await InvoiceGraph(db.PurchaseInvoices.AsNoTracking()).FirstOrDefaultAsync(p => p.Id == dto.OriginalInvoiceId, ct)
                ?? throw new ValidationException("الفاتورة الأصلية غير موجودة.");
            if (inv.Status != DocumentStatus.Posted) throw new ValidationException("الفاتورة الأصلية غير معتمدة.");
            var supplier = await db.Suppliers.AsNoTracking().FirstAsync(s => s.Id == inv.SupplierId, ct);
            var wh = await db.Warehouses.AsNoTracking().FirstOrDefaultAsync(w => w.Id == dto.WarehouseId, ct)
                ?? throw new ValidationException("المستودع غير موجود.");
            if (!wh.IsActive) throw new ValidationException("المستودع موقوف.");
            if (dto.Date.Date < inv.DocumentDate.Date) throw new ValidationException("لا يمكن أن يكون تاريخ المرتجع قبل تاريخ الفاتورة الأصلية.");
            var rate = inv.ExchangeRate;      // العملة وسعر الصرف من الفاتورة الأصلية
            MoneyMath.EnsureRate(rate, "سعر الصرف");

            // ---- تجميع سطور الفاتورة حسب الوحدة، وحساب سطور المرتجع بالنسبة والتناسب ----
            var byUnit = inv.Lines.GroupBy(l => l.ItemUnitId).ToDictionary(g => g.Key, g => g.ToList());
            // ما سبق إرجاعه لكل وحدة (كمية وإجماليات) لإغلاق الفاتورة بدقة عند آخر مرتجع
            var prior = (await db.PurchaseReturnLines.AsNoTracking()
                .Where(x => x.PurchaseReturn.OriginalInvoiceId == inv.Id && x.PurchaseReturn.Status == DocumentStatus.Posted)
                .Select(x => new { x.ItemUnitId, x.Quantity, x.DiscountAmount, x.TaxAmount, x.LineTotal }).ToListAsync(ct))
                .GroupBy(x => x.ItemUnitId)
                .ToDictionary(g => g.Key, g => (qty: g.Sum(x => x.Quantity), disc: g.Sum(x => x.DiscountAmount), tax: g.Sum(x => x.TaxAmount), gross: g.Sum(x => x.LineTotal - x.TaxAmount + x.DiscountAmount)));
            var calc = new List<(PurchaseReturnLineDto dto, PurchaseInvoiceLine first, decimal q, decimal baseQty, decimal unitPrice, decimal disc, decimal tax, decimal total, decimal cost, decimal gross)>();
            decimal subTotal = 0, totalDisc = 0, totalTax = 0, net = 0;
            foreach (var l in lines)
            {
                if (!byUnit.TryGetValue(l.ItemUnitId, out var src)) throw new ValidationException("أحد الأصناف ليس في الفاتورة الأصلية.");
                var first = src[0];
                var q = MoneyMath.RoundPrice(l.Quantity);
                var bought = src.Sum(x => x.Quantity);
                if (bought <= 0) throw new ValidationException("كمية الفاتورة الأصلية غير صالحة.");
                prior.TryGetValue(l.ItemUnitId, out var pr);
                var available = MoneyMath.SafeAddStockQuantity(bought, -pr.qty, "الكمية المتاحة للإرجاع");
                if (q > available)
                    throw new ValidationException($"كمية الإرجاع للصنف «{first.Item.Name}» أكبر من المتاح ({available:0.###}).");
                decimal G = 0m, D = 0m, T = 0m;
                foreach (var x in src)
                {
                    G = MoneyMath.SafeAddAmount(G, MoneyMath.SafeMultiplyAmount(x.Quantity, x.UnitPrice, "قيمة سطر الفاتورة"), "إجمالي سطور الفاتورة");
                    D = MoneyMath.SafeAddAmount(D, x.DiscountAmount, "خصم سطور الفاتورة");
                    T = MoneyMath.SafeAddAmount(T, x.TaxAmount, "ضريبة سطور الفاتورة");
                }
                decimal gross, disc, tax;
                if (q == available)   // آخر مرتجع: خذ المتبقي كاملاً لتفادي بواقي التقريب
                {
                    gross = MoneyMath.SafeSubtractAmount(G, pr.gross, "قيمة سطر المرتجع");
                    disc = MoneyMath.SafeSubtractAmount(D, pr.disc, "خصم سطر المرتجع");
                    tax = MoneyMath.SafeSubtractAmount(T, pr.tax, "ضريبة سطر المرتجع");
                }
                else
                {
                    var ratio = q / bought;
                    gross = MoneyMath.SafeMultiplyAmount(G, ratio, "قيمة سطر المرتجع");
                    disc = MoneyMath.SafeMultiplyAmount(D, ratio, "خصم سطر المرتجع");
                    tax = MoneyMath.SafeMultiplyAmount(T, ratio, "ضريبة سطر المرتجع");
                }
                var total = MoneyMath.SafeAddAmount(MoneyMath.SafeSubtractAmount(gross, disc, "صافي سطر المرتجع"), tax, "إجمالي سطر المرتجع");
                var baseQty = MoneyMath.SafeBaseQuantity(q, first.ConversionFactor, "الكمية الأساسية للمرتجع");
                var srcBase = src.Sum(x => x.BaseQuantity);
                decimal srcCostVal = 0m;
                foreach (var x in src) srcCostVal += MoneyMath.SafeMultiplyRaw(x.UnitCost, x.BaseQuantity, "تكلفة سطر الفاتورة");
                var cost = srcBase > 0 ? MoneyMath.SafeDividePrice(srcCostVal, srcBase, "تكلفة الوحدة") : first.UnitCost;
                var unitPrice = MoneyMath.SafeDividePrice(G, bought, "سعر الوحدة");
                subTotal = MoneyMath.SafeAddAmount(subTotal, gross, "إجمالي المرتجع قبل الخصم");
                totalDisc = MoneyMath.SafeAddAmount(totalDisc, disc, "إجمالي الخصم");
                totalTax = MoneyMath.SafeAddAmount(totalTax, tax, "إجمالي الضريبة");
                net = MoneyMath.SafeAddAmount(net, total, "صافي المرتجع");
                calc.Add((l, first, q, baseQty, unitPrice, disc, tax, total, cost, gross));
            }

            // الاسترداد: نقدي وتحويل = استرداد كامل؛ آجل = المبلغ المكتوب (والباقي يخفض رصيد المورد)
            var refunded = dto.PaymentMethod is PaymentMethod.Cash or PaymentMethod.Transfer
                ? net : MoneyMath.RoundAmount(dto.RefundedAmount);
            MoneyMath.EnsureAmount(refunded, "المبلغ المسترد");
            if (refunded > net) throw new ValidationException("المبلغ المسترد أكبر من إجمالي المرتجع.");
            var balanceReduction = MoneyMath.SafeSubtractAmount(net, refunded, "تخفيض الرصيد");

            // التحقق من التحويل للعملة الأساسية قبل حجز رقم المستند أو البدء بالمعاملة
            var localNet = MoneyMath.ToLocal(net, rate);
            var localTax = MoneyMath.ToLocal(totalTax, rate);
            var localRefund = MoneyMath.ToLocal(refunded, rate);
            var localReduce = MoneyMath.SafeSubtractAmount(localNet, localRefund, "تخفيض الرصيد بالعملة الأساسية");
            var localInventory = MoneyMath.SafeSubtractAmount(localNet, localTax, "قيمة المخزون بالعملة الأساسية");
            Account? cashBox = null;
            if (refunded > 0)
            {
                if (dto.CashAccountId == null) throw new ValidationException("اختر الصندوق أو البنك الذي سيدخل إليه المبلغ المسترد.");
                cashBox = await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == dto.CashAccountId, ct)
                    ?? throw new ValidationException("الصندوق المختار غير موجود.");
                if (cashBox.AccountType != AccountType.Sub || !cashBox.IsActive || cashBox.IsSuspended)
                    throw new ValidationException("الصندوق المختار يجب أن يكون حساباً فرعياً نشطاً.");
                if (cashBox.CurrencyId != null && cashBox.CurrencyId != inv.CurrencyId)
                    throw new ValidationException("عملة الصندوق المختار تختلف عن عملة الفاتورة الأصلية.");
            }

            AccountingSetting? st = null;
            if (post)
            {
                st = await db.AccountingSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == 1, ct);
                if (net <= 0) throw new ValidationException("لا يمكن اعتماد مرتجع إجماليه صفر.");
                if (supplier.AccountId == null) throw new ValidationException("المورد غير مربوط بحساب. اربطه من بطاقة المورد قبل الاعتماد.");
                var supAcc = await db.Accounts.AsNoTracking().FirstAsync(a => a.Id == supplier.AccountId, ct);
                if (supAcc.CurrencyId != null && supAcc.CurrencyId != inv.CurrencyId)
                    throw new ValidationException("عملة حساب المورد تختلف عن عملة الفاتورة.");
                var invId = st?.InventoryAccountId ?? throw new ValidationException("حساب المخزون غير مضبوط في إعدادات الحسابات.");
                var accIds = new List<int> { invId, supplier.AccountId.Value };
                if (totalTax > 0) accIds.Add(st.InputTaxAccountId ?? throw new ValidationException("حساب ضريبة المدخلات غير مضبوط في إعدادات الحسابات."));
                var okCount = await db.Accounts.AsNoTracking().CountAsync(a => accIds.Contains(a.Id) && a.IsActive && !a.IsSuspended && a.AccountType == AccountType.Sub, ct);
                if (okCount != accIds.Distinct().Count()) throw new ValidationException("أحد حسابات القيد (المخزون أو المورد أو الضريبة) غير فرعي أو موقوف.");
            }

            var docNumber = isNew ? await _seq.NextNumberAsync(DocumentType.PurchaseReturn, ct) : string.Empty;
            string? jeNumber = null;

            var strategy = db.Database.CreateExecutionStrategy();
            try
            {
                return await strategy.ExecuteAsync(async () =>
                {
                    db.ChangeTracker.Clear();
                    await using var tx = await db.Database.BeginTransactionAsync(ct);
                    // القفل أول تعليمة في المعاملة (نفس قفل المخزون المستخدم في الشراء)
                    await db.Database.ExecuteSqlRawAsync("DECLARE @r int; EXEC @r = sp_getapplock @Resource = N'KATA_Stock', @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 10000; IF @r < 0 THROW 50003, N'تعذر الحصول على قفل المخزون، أعد المحاولة.', 1;", ct);
                    if (post) jeNumber = await _seq.NextNumberAsync(DocumentType.JournalEntry, ct);

                    // الكمية المتاحة للإرجاع تُفحص بعد القفل (المرتجعات المعتمدة فقط تستهلك الكمية)
                    var returned = await ReturnedByUnitAsync(db, inv.Id, ct);
                    foreach (var c in calc)
                    {
                        var bought = byUnit[c.dto.ItemUnitId].Sum(x => x.Quantity);
                        var already = returned.TryGetValue(c.dto.ItemUnitId, out var r) ? r : 0m;
                        var seen = prior.TryGetValue(c.dto.ItemUnitId, out var pp) ? pp.qty : 0m;
                        if (already != seen) throw new ValidationException("تغيّرت المرتجعات السابقة على هذه الفاتورة من مستخدم آخر. أعد فتح المرتجع وحاول من جديد.");
                        if (c.q > bought - already)
                            throw new ValidationException($"كمية الإرجاع للصنف «{c.first.Item.Name}» أكبر من المتاح ({bought - already:0.###}).");
                    }

                    PurchaseReturn ret;
                    string? old = null;
                    if (isNew)
                    {
                        ret = new PurchaseReturn { DocumentNumber = docNumber, CreatedAt = DateTime.Now, CreatedByUserId = _user.Id };
                        db.PurchaseReturns.Add(ret);
                    }
                    else
                    {
                        ret = await db.PurchaseReturns.Include(p => p.Lines).FirstOrDefaultAsync(p => p.Id == dto.Id, ct)
                            ?? throw new ValidationException("المرتجع غير موجود.");
                        if (ret.Status != DocumentStatus.Draft) throw new ValidationException("المرتجع معتمد ولا يمكن تعديله.");
                        if (dto.RowVersion != null) db.Entry(ret).Property(p => p.RowVersion).OriginalValue = dto.RowVersion;
                        old = JsonSerializer.Serialize(new { ret.DocumentNumber, ret.SupplierId, ret.NetTotal, ret.PaidAmount });
                        db.PurchaseReturnLines.RemoveRange(ret.Lines);
                        ret.Lines.Clear();
                        ret.UpdatedAt = DateTime.Now;
                    }

                    ret.DocumentDate = dto.Date.Date;
                    ret.SupplierId = inv.SupplierId;
                    ret.OriginalInvoiceId = inv.Id;
                    ret.WarehouseId = dto.WarehouseId;
                    ret.CurrencyId = inv.CurrencyId;
                    ret.ExchangeRate = rate;
                    ret.PaymentMethod = dto.PaymentMethod;
                    ret.CashAccountId = refunded > 0 ? dto.CashAccountId : null;
                    ret.Description = notes.Length == 0 ? null : notes;
                    ret.SubTotal = subTotal; ret.TotalDiscount = totalDisc; ret.TotalTax = totalTax; ret.NetTotal = net;
                    ret.PaidAmount = refunded; ret.RemainingAmount = balanceReduction;
                    foreach (var c in calc)
                    {
                        ret.Lines.Add(new PurchaseReturnLine
                        {
                            ItemId = c.first.ItemId, ItemUnitId = c.dto.ItemUnitId, Quantity = c.q,
                            ConversionFactor = c.first.ConversionFactor, BaseQuantity = c.baseQty,
                            UnitPrice = c.unitPrice, DiscountAmount = c.disc, TaxAmount = c.tax, LineTotal = c.total, UnitCost = c.cost
                        });
                    }
                    await db.SaveChangesAsync(ct);

                    if (post)
                    {
                        // 1) إخراج من المخزون: يُمنع الرصيد السالب
                        foreach (var g in ret.Lines.GroupBy(l => l.ItemId))
                        {
                            var qty = g.Sum(l => l.BaseQuantity);
                            var bal = await db.StockBalances.FirstOrDefaultAsync(b => b.ItemId == g.Key && b.WarehouseId == ret.WarehouseId, ct);
                            if (bal == null || bal.Quantity < qty)
                            {
                                var name = calc.First(c => c.first.ItemId == g.Key).first.Item.Name;
                                throw new ValidationException($"رصيد الصنف «{name}» في المستودع ({(bal?.Quantity ?? 0m):0.###}) لا يكفي لإرجاع {qty:0.###}.");
                            }
                            bal.Quantity -= qty;
                        }
                        foreach (var l in ret.Lines)
                        {
                            db.StockMovements.Add(new StockMovement
                            {
                                ItemId = l.ItemId, WarehouseId = ret.WarehouseId, MovementType = StockMovementType.PurchaseReturnOut,
                                Quantity = l.BaseQuantity, UnitCost = l.UnitCost, DocumentType = DocumentType.PurchaseReturn,
                                DocumentId = ret.Id, DocumentNumber = ret.DocumentNumber, MovementDate = ret.DocumentDate
                            });
                        }

                        // 2) قيد عكسي: من ح/ المورد (خفض الرصيد) + الصندوق (المسترد) ... إلى ح/ المخزون + ضريبة المدخلات
                        await PeriodGuard.EnsureOpenAsync(db, ret.DocumentDate, ct);
                        var je = new JournalEntry
                        {
                            DocumentNumber = jeNumber!, EntryDate = ret.DocumentDate, DocumentType = DocumentType.PurchaseReturn,
                            SourceDocumentId = ret.Id, ReferenceNumber = ret.DocumentNumber,
                            Description = $"مرتجع مشتريات رقم {ret.DocumentNumber} على الفاتورة {inv.DocumentNumber} - {supplier.Name}",
                            IsPosted = true, CreatedByUserId = _user.Id, CreatedAt = DateTime.Now,
                            TotalDebit = localNet, TotalCredit = localNet
                        };
                        JournalEntryLine L(int accId, decimal dLocal, decimal dForeign, decimal cLocal, decimal cForeign, int? supId, string desc) => new()
                        {
                            AccountId = accId, CurrencyId = ret.CurrencyId, ExchangeRate = rate,
                            DebitLocal = dLocal, DebitForeign = dForeign, CreditLocal = cLocal, CreditForeign = cForeign,
                            SupplierId = supId, Description = desc
                        };
                        if (localReduce > 0 || balanceReduction > 0) je.Lines.Add(L(supplier.AccountId!.Value, localReduce, balanceReduction, 0, 0, supplier.Id, $"مورد: {supplier.Name}"));
                        if (refunded > 0) je.Lines.Add(L(cashBox!.Id, localRefund, refunded, 0, 0, null, "مبلغ مسترد من المورد"));
                        if (localInventory > 0) je.Lines.Add(L(st!.InventoryAccountId!.Value, 0, 0, localInventory, MoneyMath.RoundAmount(net - totalTax), null, "مخزون - مرتجع مشتريات"));
                        if (totalTax > 0) je.Lines.Add(L(st!.InputTaxAccountId!.Value, 0, 0, localTax, totalTax, null, "عكس ضريبة مدخلات"));
                        db.JournalEntries.Add(je);
                        await db.SaveChangesAsync(ct);

                        ret.JournalEntryId = je.Id;
                        ret.Status = DocumentStatus.Posted;
                        ret.UpdatedAt = DateTime.Now;
                        await db.SaveChangesAsync(ct);
                        // متبقي الفاتورة الأصلية يتأثر بتخفيض المرتجع (داخل نفس القفل والمعاملة)
                        await PartyLedgerService.RecomputePurchaseInvoiceAsync(db, inv.Id, ct);
                        await db.SaveChangesAsync(ct);
                    }

                    await _audit.LogAsync(post ? AuditAction.Post : (isNew ? AuditAction.Create : AuditAction.Update), Screen, nameof(PurchaseReturn), ret.Id.ToString(), old,
                        JsonSerializer.Serialize(new { ret.DocumentNumber, ret.SupplierId, ret.NetTotal, ret.PaidAmount, ret.Status }));
                    await tx.CommitAsync(ct);
                    DataChangeHub.Publish(null);   // بعد تثبيت المعاملة فعلياً
                    return new PurchaseSaveResult
                    {
                        Id = ret.Id, DocumentNumber = ret.DocumentNumber, Status = ret.Status, NetTotal = ret.NetTotal,
                        PaidAmount = ret.PaidAmount, RemainingAmount = ret.RemainingAmount, JournalNumber = jeNumber, RowVersion = ret.RowVersion
                    };
                });
            }
            catch (DbUpdateConcurrencyException)
            {
                throw new ValidationException("تغيّر هذا المرتجع أو رصيد المخزون من مستخدم آخر. أعد فتحه وحاول من جديد.");
            }
            catch (OverflowException)
            {
                throw new ValidationException($"القيم المدخلة تتجاوز الحد الأقصى المسموح به ({MoneyMath.MaxAmount:N0}).");
            }
        }
    }
}
