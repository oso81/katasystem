using System.Text.Json;
using KATA__System_1._0_Data;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace KATASystem_1_0_Data.Services
{
    public class SalesService : ISalesService
    {
        private const string ScreenInvoice = "Sales.SalesInvoice";
        private const string ScreenQuick = "Sales.QuickSale";
        private const string ScreenManage = "Sales.Management";
        private readonly IDbContextFactory<DBContext> _factory;
        private readonly IPermissionService _perm;
        private readonly IAuditService _audit;
        private readonly ISequenceService _seq;
        private readonly ICurrentUser _user;

        public SalesService(IDbContextFactory<DBContext> factory, IPermissionService perm, IAuditService audit, ISequenceService seq, ICurrentUser user)
        { _factory = factory; _perm = perm; _audit = audit; _seq = seq; _user = user; }

        private static string ScreenOf(SalesInvoiceType t) => t == SalesInvoiceType.Quick ? ScreenQuick : ScreenInvoice;

        private void RequireView(SalesInvoiceType? type = null)
        {
            var ok = type == null
                ? _perm.Can(ScreenInvoice, PermissionAction.View) || _perm.Can(ScreenQuick, PermissionAction.View) || _perm.Can(ScreenManage, PermissionAction.View)
                : _perm.Can(ScreenOf(type.Value), PermissionAction.View) || _perm.Can(ScreenManage, PermissionAction.View);
            if (!ok) throw new ValidationException("ليست لديك صلاحية عرض فواتير المبيعات.");
        }

        public async Task<SalesLookups> GetLookupsAsync(SalesInvoiceType type, CancellationToken ct = default)
        {
            RequireView(type);
            await using var db = await _factory.CreateDbContextAsync(ct);
            var res = new SalesLookups
            {
                Customers = await db.Customers.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.Name).ToListAsync(ct),
                Warehouses = await db.Warehouses.AsNoTracking().Where(w => w.IsActive).OrderBy(w => w.Name).ToListAsync(ct),
                Currencies = await db.Currencies.AsNoTracking().Where(c => c.IsActive).OrderByDescending(c => c.IsBase).ThenBy(c => c.Code).ToListAsync(ct)
            };
            res.DefaultWarehouseId = res.Warehouses.FirstOrDefault(w => w.IsDefault)?.Id ?? res.Warehouses.FirstOrDefault()?.Id;
            res.BaseCurrencyId = res.Currencies.FirstOrDefault(c => c.IsBase)?.Id;
            res.CashBoxes = await CashBoxesAsync(db, ct);
            return res;
        }

        internal static async Task<List<Account>> CashBoxesAsync(DBContext db, CancellationToken ct)
        {
            var st = await db.AccountingSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == 1, ct);
            if (st == null) return new();
            var seeds = new[] { st.CashAccountId, st.BankAccountId }.Where(x => x != null).Select(x => x!.Value).ToList();
            var parents = await db.Accounts.AsNoTracking().Where(a => seeds.Contains(a.Id)).Select(a => a.ParentId).Distinct().ToListAsync(ct);
            var exclude = new[] { st.CustomersAccountId, st.InventoryAccountId, st.InputTaxAccountId, st.SuppliersAccountId, st.OutputTaxAccountId,
                                  st.SalesAccountId, st.SalesReturnAccountId, st.CostOfGoodsSoldAccountId }
                .Where(x => x != null).Select(x => x!.Value).ToList();
            return await db.Accounts.AsNoTracking()
                .Where(a => a.AccountType == AccountType.Sub && a.IsActive && !a.IsSuspended &&
                            (seeds.Contains(a.Id) || (parents.Contains(a.ParentId) && !exclude.Contains(a.Id))))
                .OrderBy(a => a.AccountNumber).ToListAsync(ct);
        }

        public async Task<List<Item>> GetItemChoicesAsync(SalesInvoiceType type, CancellationToken ct = default)
        {
            RequireView(type);
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await db.Items.AsNoTracking().Where(i => i.IsActive)
                .Include(i => i.Units).ThenInclude(u => u.Unit)
                .Include(i => i.Units).ThenInclude(u => u.Barcodes)
                .AsSplitQuery().OrderBy(i => i.Code).ToListAsync(ct);
        }

        public Task<string> PeekNextNumberAsync(CancellationToken ct = default)
            => _seq.PeekNextNumberAsync(DocumentType.SalesInvoice, ct);

        private static IQueryable<SalesInvoice> WithGraph(IQueryable<SalesInvoice> q) => q
            .Include(p => p.Customer).Include(p => p.Warehouse).Include(p => p.Currency)
            .Include(p => p.Lines).ThenInclude(l => l.Item)
            .Include(p => p.Lines).ThenInclude(l => l.ItemUnit).ThenInclude(u => u.Unit)
            .Include(p => p.Lines).ThenInclude(l => l.ItemUnit).ThenInclude(u => u.Barcodes)
            .AsSplitQuery();

        public async Task<List<SalesInvoice>> GetInvoicesAsync(SalesFilter filter, CancellationToken ct = default)
        {
            RequireView(filter.InvoiceType);
            await using var db = await _factory.CreateDbContextAsync(ct);
            var q = db.SalesInvoices.AsNoTracking().AsQueryable();
            if (filter.CustomerId != null) q = q.Where(p => p.CustomerId == filter.CustomerId);
            if (filter.WarehouseId != null) q = q.Where(p => p.WarehouseId == filter.WarehouseId);
            if (filter.PaymentMethod != null) q = q.Where(p => p.PaymentMethod == filter.PaymentMethod);
            if (filter.Status != null) q = q.Where(p => p.Status == filter.Status);
            if (filter.InvoiceType != null) q = q.Where(p => p.InvoiceType == filter.InvoiceType);
            if (filter.OnHold != null) q = q.Where(p => p.IsOnHold == filter.OnHold);
            if (filter.Date != null)
            {
                var d = filter.Date.Value.Date;
                q = q.Where(p => p.DocumentDate >= d && p.DocumentDate < d.AddDays(1));
            }
            return await WithGraph(q.OrderByDescending(p => p.DocumentDate).ThenByDescending(p => p.Id).Take(1000)).ToListAsync(ct);
        }

        public async Task<SalesInvoice?> GetAsync(int id, CancellationToken ct = default)
        {
            RequireView();
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await WithGraph(db.SalesInvoices.AsNoTracking()).FirstOrDefaultAsync(p => p.Id == id, ct);
        }

        public async Task<List<int>> GetIdsAsync(SalesInvoiceType type, CancellationToken ct = default)
        {
            RequireView(type);
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await db.SalesInvoices.AsNoTracking().Where(p => p.InvoiceType == type).OrderBy(p => p.Id).Select(p => p.Id).ToListAsync(ct);
        }

        public async Task<JournalEntry?> GetJournalAsync(int invoiceId, CancellationToken ct = default)
        {
            RequireView();
            await using var db = await _factory.CreateDbContextAsync(ct);
            var jid = await db.SalesInvoices.AsNoTracking().Where(p => p.Id == invoiceId).Select(p => p.JournalEntryId).FirstOrDefaultAsync(ct);
            if (jid == null) return null;
            return await db.JournalEntries.AsNoTracking().Include(j => j.Lines).ThenInclude(l => l.Account).FirstOrDefaultAsync(j => j.Id == jid, ct);
        }

        public async Task DeleteDraftAsync(int id, CancellationToken ct = default)
        {
            await using var db = await _factory.CreateDbContextAsync(ct);
            var inv = await db.SalesInvoices.Include(p => p.Lines).FirstOrDefaultAsync(p => p.Id == id, ct)
                ?? throw new ValidationException("الفاتورة غير موجودة.");
            var screen = ScreenOf(inv.InvoiceType);
            if (!_perm.Can(screen, PermissionAction.Delete) && !_perm.Can(ScreenManage, PermissionAction.Delete))
                throw new ValidationException("ليست لديك صلاحية حذف فواتير المبيعات.");
            if (inv.Status != DocumentStatus.Draft)
                throw new ValidationException("لا يمكن حذف فاتورة معتمدة. صحّحها بمرتجع مبيعات.");
            var number = inv.DocumentNumber;
            db.SalesInvoices.Remove(inv);
            await db.SaveChangesAsync(ct);
            await _audit.LogAsync(AuditAction.Delete, screen, nameof(SalesInvoice), id.ToString(), notes: number, force: true);
        }

        // =====================================================================
        // التكلفة: متوسط مرجّح لكل صنف من حركات المخزون (بالوحدة الأساسية وبالعملة الأساسية).
        // = (قيمة الوارد من مشتريات وأرصدة افتتاحية - قيمة مرتجعات المشتريات) / (كميتها). لا تغيير في قاعدة البيانات.
        // احتياطي إن لم تكن هناك كمية صافية: آخر تكلفة شراء أو افتتاحية، وإلا صفر (مع تحذير).
        // =====================================================================
        internal static async Task<Dictionary<int, decimal>> AverageCostsAsync(DBContext db, IReadOnlyCollection<int> itemIds, CancellationToken ct, int? warehouseId = null)
        {
            var stored = new Dictionary<int, decimal>();
            if (warehouseId != null)
            {
                stored = await db.StockBalances.AsNoTracking().Where(b => b.WarehouseId == warehouseId && itemIds.Contains(b.ItemId) && b.AverageCost > 0).ToDictionaryAsync(b => b.ItemId, b => b.AverageCost, ct);
                itemIds = itemIds.Where(i => !stored.ContainsKey(i)).ToList();
                if (itemIds.Count == 0) return stored;
            }
            var rows = await db.StockMovements.AsNoTracking()
                .Where(m => itemIds.Contains(m.ItemId) &&
                            (m.MovementType == StockMovementType.PurchaseIn || m.MovementType == StockMovementType.Opening ||
                             m.MovementType == StockMovementType.PurchaseReturnOut))
                .GroupBy(m => new { m.ItemId, IsOut = m.MovementType == StockMovementType.PurchaseReturnOut })
                .Select(g => new { g.Key.ItemId, g.Key.IsOut, Qty = g.Sum(x => x.Quantity), Val = g.Sum(x => x.Quantity * x.UnitCost) })
                .ToListAsync(ct);
            var res = new Dictionary<int, decimal>(stored);
            foreach (var id in itemIds)
            {
                var inn = rows.FirstOrDefault(r => r.ItemId == id && !r.IsOut);
                var outt = rows.FirstOrDefault(r => r.ItemId == id && r.IsOut);
                var q = (inn?.Qty ?? 0m) - (outt?.Qty ?? 0m);
                var v = (inn?.Val ?? 0m) - (outt?.Val ?? 0m);
                if (q > 0 && v > 0) { res[id] = MoneyMath.RoundPrice(v / q); continue; }
                var last = await db.StockMovements.AsNoTracking()
                    .Where(m => m.ItemId == id && (m.MovementType == StockMovementType.PurchaseIn || m.MovementType == StockMovementType.Opening) && m.UnitCost > 0)
                    .OrderByDescending(m => m.MovementDate).ThenByDescending(m => m.Id).Select(m => (decimal?)m.UnitCost).FirstOrDefaultAsync(ct);
                res[id] = last ?? 0m;
            }
            return res;
        }

        private sealed record Calc(SalesLineDto Dto, ItemUnit Unit, Item Item, decimal BaseQty, decimal LineTotal, decimal Gross, decimal UnitCost);

        /// <summary>الحساب المشترك (يُستخدم في التحذيرات والحفظ): يتحقق من المدخلات ويحسب المبالغ والتكلفة</summary>
        private async Task<(List<Calc> calc, decimal sub, decimal disc, decimal tax, decimal net, decimal rate, Customer? customer, Warehouse wh, Currency cur)>
            PrepareAsync(DBContext db, SalesInvoiceDto dto, CancellationToken ct)
        {
            var notes = (dto.Notes ?? string.Empty).Trim();
            if (notes.Length > 500) throw new ValidationException("البيان لا يزيد عن 500 خانة.");
            if (dto.Date.Date > DateTime.Today) throw new ValidationException("لا يمكن أن يكون تاريخ الفاتورة في المستقبل.");
            if (!Enum.IsDefined(dto.PaymentMethod)) throw new ValidationException("طريقة الدفع غير صالحة (نقدي أو آجل أو تحويل).");
            if (!Enum.IsDefined(dto.InvoiceType)) throw new ValidationException("نوع الفاتورة غير صالح.");
            if (dto.WarehouseId <= 0) throw new ValidationException("اختر المستودع.");
            if (dto.CurrencyId <= 0) throw new ValidationException("اختر العملة.");
            if (dto.ExchangeRate <= 0) throw new ValidationException("سعر الصرف يجب أن يكون أكبر من صفر.");
            MoneyMath.EnsureRate(dto.ExchangeRate, "سعر الصرف");
            if (dto.Lines.Count == 0) throw new ValidationException("أضف صنفاً واحداً على الأقل.");
            if (dto.PaidAmount < 0) throw new ValidationException("المبلغ المستلم لا يكون سالباً.");
            MoneyMath.EnsureAmount(dto.PaidAmount, "المبلغ المستلم");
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

            Customer? customer = null;
            if (dto.CustomerId != null)
            {
                customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == dto.CustomerId, ct)
                    ?? throw new ValidationException("العميل غير موجود.");
                if (!customer.IsActive) throw new ValidationException("العميل موقوف.");
            }
            else if (dto.InvoiceType == SalesInvoiceType.Normal) throw new ValidationException("اختر العميل.");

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
            var avg = await AverageCostsAsync(db, itemIds, ct, dto.WarehouseId);

            decimal sub = 0, disc = 0, tax = 0, net = 0;
            var calc = new List<Calc>();
            foreach (var l in dto.Lines)
            {
                var u = units[l.ItemUnitId];
                var qty = MoneyMath.RoundPrice(l.Quantity);
                var unitPrice = MoneyMath.RoundPrice(l.UnitPrice);
                var lineDisc = MoneyMath.RoundAmount(l.Discount);
                var lineTax = MoneyMath.RoundAmount(l.Tax);
                var gross = MoneyMath.SafeMultiplyAmount(qty, unitPrice, "قيمة السطر");
                if (lineDisc > gross) throw new ValidationException("خصم السطر أكبر من قيمته.");
                var lineTotal = MoneyMath.SafeAddAmount(MoneyMath.SafeSubtractAmount(gross, lineDisc, "صافي السطر"), lineTax, "إجمالي السطر");
                var baseQty = MoneyMath.SafeBaseQuantity(qty, u.ConversionFactor, "الكمية الأساسية");
                if (baseQty <= 0) throw new ValidationException("معامل تحويل الوحدة غير صالح.");
                sub = MoneyMath.SafeAddAmount(sub, gross, "إجمالي الفاتورة قبل الخصم");
                disc = MoneyMath.SafeAddAmount(disc, lineDisc, "إجمالي الخصم");
                tax = MoneyMath.SafeAddAmount(tax, lineTax, "إجمالي الضريبة");
                net = MoneyMath.SafeAddAmount(net, lineTotal, "صافي الفاتورة");
                var cleanLine = new SalesLineDto { ItemId = l.ItemId, ItemUnitId = l.ItemUnitId, Quantity = qty, UnitPrice = unitPrice, Discount = lineDisc, Tax = lineTax };
                calc.Add(new Calc(cleanLine, u, items[l.ItemId], baseQty, lineTotal, gross, avg[l.ItemId]));
            }
            _ = MoneyMath.ToLocal(net, rate);
            _ = MoneyMath.ToLocal(tax, rate);
            return (calc, sub, disc, tax, net, rate, customer, wh, cur);
        }

        private static (decimal paid, decimal remaining) Settle(SalesInvoiceDto dto, decimal net)
        {
            var paid = dto.PaymentMethod is PaymentMethod.Cash or PaymentMethod.Transfer ? net : MoneyMath.RoundAmount(dto.PaidAmount);
            MoneyMath.EnsureAmount(paid, "المبلغ المستلم");
            if (paid > net) throw new ValidationException("المبلغ المستلم أكبر من إجمالي الفاتورة.");
            return (paid, MoneyMath.SafeSubtractAmount(net, paid, "المبلغ المتبقي"));
        }

        private static async Task<List<string>> BuildWarningsAsync(DBContext db, SalesInvoiceDto dto, List<Calc> calc, decimal rate, Customer? customer,
            decimal localRemaining, CancellationToken ct)
        {
            var w = new List<string>();
            foreach (var g in calc.GroupBy(c => c.Item.Id))
            {
                decimal qty = 0m;
                foreach (var c in g) qty = MoneyMath.SafeAddStockQuantity(qty, c.BaseQty, "إجمالي الكمية المباعة");
                var bal = await db.StockBalances.AsNoTracking().Where(b => b.ItemId == g.Key && b.WarehouseId == dto.WarehouseId).Select(b => (decimal?)b.Quantity).FirstOrDefaultAsync(ct) ?? 0m;
                if (bal < qty)
                {
                    var afterBal = MoneyMath.SafeAddStockQuantity(bal, -qty, "رصيد المخزون");
                    w.Add($"رصيد الصنف «{g.First().Item.Name}» في المستودع ({bal:0.###}) أقل من الكمية المباعة ({qty:0.###}). سيصبح الرصيد {afterBal:0.###}.");
                }
            }
            foreach (var c in calc)
            {
                if (c.UnitCost <= 0) { w.Add($"لا توجد تكلفة معروفة للصنف «{c.Item.Name}». ستُسجَّل التكلفة صفراً."); continue; }
                // سعر بيع الوحدة الأساسية بعد الخصم (بدون ضريبة) بالعملة الأساسية
                var priceBase = MoneyMath.SafeDividePrice(
                    MoneyMath.SafeMultiplyRaw(c.Gross - c.Dto.Discount, rate, "سعر البيع بالعملة الأساسية"),
                    c.BaseQty, "سعر بيع الوحدة الأساسية");
                if (priceBase < c.UnitCost) w.Add($"الصنف «{c.Item.Name}» يُباع بأقل من التكلفة (سعر {priceBase:0.##} مقابل تكلفة {c.UnitCost:0.##} للوحدة الأساسية).");
            }
            if (customer?.AccountId != null && customer.CreditLimit > 0 && localRemaining > 0)
            {
                var bal = await db.JournalEntryLines.AsNoTracking().Where(l => l.AccountId == customer.AccountId && l.JournalEntry.IsPosted)
                    .SumAsync(l => (decimal?)(l.DebitLocal - l.CreditLocal), ct) ?? 0m;
                if (MoneyMath.TryAddAmount(bal, localRemaining, out var afterCredit))
                {
                    if (afterCredit > customer.CreditLimit)
                        w.Add($"رصيد العميل بعد الفاتورة ({afterCredit:N2}) يتجاوز حده الائتماني ({customer.CreditLimit:N2}).");
                }
                else
                {
                    w.Add($"رصيد العميل بعد الفاتورة يتجاوز حده الائتماني ({customer.CreditLimit:N2}).");
                }
            }
            return w;
        }

        public async Task<List<string>> CheckWarningsAsync(SalesInvoiceDto dto, CancellationToken ct = default)
        {
            RequireView(dto.InvoiceType);
            await using var db = await _factory.CreateDbContextAsync(ct);
            var p = await PrepareAsync(db, dto, ct);
            var (paid, remaining) = Settle(dto, p.net);
            return await BuildWarningsAsync(db, dto, p.calc, p.rate, p.customer, MoneyMath.ToLocal(remaining, p.rate), ct);
        }

        public Task<SalesSaveResult> SaveDraftAsync(SalesInvoiceDto dto, CancellationToken ct = default) => SaveCoreAsync(dto, post: false, ct);
        public Task<SalesSaveResult> PostAsync(SalesInvoiceDto dto, CancellationToken ct = default) => SaveCoreAsync(dto, post: true, ct);

        private async Task<SalesSaveResult> SaveCoreAsync(SalesInvoiceDto dto, bool post, CancellationToken ct)
        {
            var isNew = dto.Id == 0;
            var screen = ScreenOf(dto.InvoiceType);
            if (!_perm.Can(screen, isNew ? PermissionAction.Add : PermissionAction.Edit))
                throw new ValidationException("ليست لديك صلاحية حفظ فواتير المبيعات.");
            if (post && !_perm.Can(screen, PermissionAction.Post))
                throw new ValidationException("ليست لديك صلاحية اعتماد فواتير المبيعات.");
            if (post && dto.IsOnHold) throw new ValidationException("الفاتورة المعلّقة لا تُعتمد. ألغِ التعليق أولاً.");
            if (!isNew && dto.RowVersion == null) throw new ValidationException("أعد فتح الفاتورة قبل الحفظ.");
            var notes = (dto.Notes ?? string.Empty).Trim();

            await using var db = await _factory.CreateDbContextAsync(ct);
            var p = await PrepareAsync(db, dto, ct);
            var (calc, subTotal, totalDisc, totalTax, net, rate, customer, wh, cur) = p;
            var (paid, remaining) = Settle(dto, net);
            if (remaining > 0 && customer == null) throw new ValidationException("البيع الآجل يتطلب اختيار عميل.");
            var localNet = MoneyMath.ToLocal(net, rate);
            var localTax = MoneyMath.ToLocal(totalTax, rate);
            var localPaid = MoneyMath.ToLocal(paid, rate);
            var localRemain = MoneyMath.SafeSubtractAmount(localNet, localPaid, "المبلغ المتبقي بالعملة الأساسية");
            var localRevenue = MoneyMath.SafeSubtractAmount(localNet, localTax, "إيراد المبيعات بالعملة الأساسية");

            Account? cashBox = null;
            if (paid > 0)
            {
                if (dto.CashAccountId == null) throw new ValidationException("اختر الصندوق أو البنك الذي سيُستلم فيه المبلغ.");
                cashBox = await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == dto.CashAccountId, ct)
                    ?? throw new ValidationException("الصندوق المختار غير موجود.");
                if (cashBox.AccountType != AccountType.Sub || !cashBox.IsActive || cashBox.IsSuspended)
                    throw new ValidationException("الصندوق المختار يجب أن يكون حساباً فرعياً نشطاً.");
                if (cashBox.CurrencyId != null && cashBox.CurrencyId != dto.CurrencyId)
                    throw new ValidationException("عملة الصندوق المختار تختلف عن عملة الفاتورة.");
            }

            AccountingSetting? st = null;
            if (post)
            {
                st = await db.AccountingSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == 1, ct);
                if (net <= 0) throw new ValidationException("لا يمكن اعتماد فاتورة إجماليها صفر.");
                var accIds = new List<int>
                {
                    st?.SalesAccountId ?? throw new ValidationException("حساب المبيعات غير مضبوط في إعدادات الحسابات."),
                    st.CostOfGoodsSoldAccountId ?? throw new ValidationException("حساب تكلفة البضاعة المباعة غير مضبوط في إعدادات الحسابات."),
                    st.InventoryAccountId ?? throw new ValidationException("حساب المخزون غير مضبوط في إعدادات الحسابات.")
                };
                if (totalTax > 0) accIds.Add(st.OutputTaxAccountId ?? throw new ValidationException("حساب ضريبة المخرجات غير مضبوط في إعدادات الحسابات."));
                if (remaining > 0)
                {
                    if (customer!.AccountId == null) throw new ValidationException("العميل غير مربوط بحساب. اربطه من بطاقة العميل قبل الاعتماد.");
                    var cAcc = await db.Accounts.AsNoTracking().FirstAsync(a => a.Id == customer.AccountId, ct);
                    if (cAcc.CurrencyId != null && cAcc.CurrencyId != dto.CurrencyId)
                        throw new ValidationException("عملة حساب العميل تختلف عن عملة الفاتورة.");
                    accIds.Add(customer.AccountId.Value);
                }
                var okCount = await db.Accounts.AsNoTracking().CountAsync(a => accIds.Contains(a.Id) && a.IsActive && !a.IsSuspended && a.AccountType == AccountType.Sub, ct);
                if (okCount != accIds.Distinct().Count()) throw new ValidationException("أحد حسابات القيد (المبيعات أو التكلفة أو المخزون أو العميل أو الضريبة) غير فرعي أو موقوف.");
            }

            var docNumber = isNew ? await _seq.NextNumberAsync(DocumentType.SalesInvoice, ct) : string.Empty;
            string? jeNumber = null;
            var warnings = new List<string>();

            var strategy = db.Database.CreateExecutionStrategy();
            try
            {
                return await strategy.ExecuteAsync(async () =>
                {
                    db.ChangeTracker.Clear();
                    warnings.Clear();
                    await using var tx = await db.Database.BeginTransactionAsync(ct);
                    if (post)
                    {
                        // القفل أول تعليمة في المعاملة، وبعده نعيد حساب التكلفة والتحذيرات لأن الرصيد قد يتغير
                        await db.Database.ExecuteSqlRawAsync("DECLARE @r int; EXEC @r = sp_getapplock @Resource = N'KATA_Stock', @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 10000; IF @r < 0 THROW 50003, N'تعذر الحصول على قفل المخزون، أعد المحاولة.', 1;", ct);
                        jeNumber = await _seq.NextNumberAsync(DocumentType.JournalEntry, ct);
                        var fresh = await AverageCostsAsync(db, calc.Select(c => c.Item.Id).Distinct().ToList(), ct, dto.WarehouseId);
                        calc = calc.Select(c => c with { UnitCost = fresh[c.Item.Id] }).ToList();
                    }

                    SalesInvoice inv;
                    string? old = null;
                    if (isNew)
                    {
                        inv = new SalesInvoice { DocumentNumber = docNumber, CreatedAt = DateTime.Now, CreatedByUserId = _user.Id };
                        db.SalesInvoices.Add(inv);
                    }
                    else
                    {
                        inv = await db.SalesInvoices.Include(x => x.Lines).FirstOrDefaultAsync(x => x.Id == dto.Id, ct)
                            ?? throw new ValidationException("الفاتورة غير موجودة.");
                        if (inv.Status != DocumentStatus.Draft)
                            throw new ValidationException("الفاتورة معتمدة ولا يمكن تعديلها. صحّحها بمرتجع مبيعات.");
                        if (inv.InvoiceType != dto.InvoiceType) throw new ValidationException("لا يمكن تغيير نوع الفاتورة.");
                        if (dto.RowVersion != null) db.Entry(inv).Property(x => x.RowVersion).OriginalValue = dto.RowVersion;
                        old = JsonSerializer.Serialize(new { inv.DocumentNumber, inv.CustomerId, inv.NetTotal, inv.PaidAmount });
                        db.SalesInvoiceLines.RemoveRange(inv.Lines);
                        inv.Lines.Clear();
                        inv.UpdatedAt = DateTime.Now;
                    }

                    inv.InvoiceType = dto.InvoiceType;
                    inv.IsOnHold = dto.IsOnHold;
                    inv.DocumentDate = dto.Date.Date;
                    inv.CustomerId = dto.CustomerId;
                    inv.WarehouseId = dto.WarehouseId;
                    inv.CurrencyId = dto.CurrencyId;
                    inv.ExchangeRate = rate;
                    inv.PaymentMethod = dto.PaymentMethod;
                    inv.CashAccountId = paid > 0 ? dto.CashAccountId : null;
                    inv.Description = notes.Length == 0 ? null : notes;
                    inv.SubTotal = subTotal; inv.TotalDiscount = totalDisc; inv.TotalTax = totalTax; inv.NetTotal = net;
                    inv.PaidAmount = paid; inv.RemainingAmount = remaining;
                    inv.ReceivedAmount = paid; inv.ChangeAmount = 0;
                    foreach (var c in calc)
                    {
                        inv.Lines.Add(new SalesInvoiceLine
                        {
                            ItemId = c.Dto.ItemId, ItemUnitId = c.Dto.ItemUnitId, Quantity = c.Dto.Quantity,
                            ConversionFactor = c.Unit.ConversionFactor, BaseQuantity = c.BaseQty,
                            UnitPrice = c.Dto.UnitPrice, DiscountAmount = c.Dto.Discount, TaxAmount = c.Dto.Tax,
                            LineTotal = c.LineTotal, UnitCost = post ? c.UnitCost : 0m
                        });
                    }
                    await db.SaveChangesAsync(ct);

                    if (post)
                    {
                        warnings.AddRange(await BuildWarningsAsync(db, dto, calc, rate, customer, localRemain, ct));

                        // 1) إخراج من المخزون (الرصيد السالب مسموح مع تحذير، قرار المستخدم)
                        foreach (var g in inv.Lines.GroupBy(l => l.ItemId))
                        {
                            decimal qty = 0m;
                            foreach (var l in g) qty = MoneyMath.SafeAddStockQuantity(qty, l.BaseQuantity, "إجمالي الكمية المباعة");
                            var bal = await db.StockBalances.FirstOrDefaultAsync(b => b.ItemId == g.Key && b.WarehouseId == inv.WarehouseId, ct);
                            if (bal == null)
                            {
                                MoneyMath.EnsureStockQuantity(-qty, "رصيد المخزون");
                                db.StockBalances.Add(new StockBalance { ItemId = g.Key, WarehouseId = inv.WarehouseId, Quantity = -qty });
                            }
                            else bal.Quantity = MoneyMath.SafeAddStockQuantity(bal.Quantity, -qty, "رصيد المخزون");
                        }
                        decimal localCost = 0m;
                        foreach (var l in inv.Lines)
                        {
                            db.StockMovements.Add(new StockMovement
                            {
                                ItemId = l.ItemId, WarehouseId = inv.WarehouseId, MovementType = StockMovementType.SaleOut,
                                Quantity = l.BaseQuantity, UnitCost = l.UnitCost, DocumentType = DocumentType.SalesInvoice,
                                DocumentId = inv.Id, DocumentNumber = inv.DocumentNumber, MovementDate = inv.DocumentDate
                            });
                            var lineCost = MoneyMath.SafeMultiplyAmount(l.BaseQuantity, l.UnitCost, "تكلفة البضاعة المباعة");
                            localCost = MoneyMath.SafeAddAmount(localCost, lineCost, "إجمالي تكلفة البضاعة المباعة");
                        }
                        var totalJournal = MoneyMath.SafeAddAmount(localNet, localCost, "إجمالي القيد المحاسبي");

                        // 2) القيد: من العميل (المتبقي) + الصندوق (المستلم) إلى المبيعات + ضريبة المخرجات؛ ومن ح/ التكلفة إلى ح/ المخزون
                        await PeriodGuard.EnsureOpenAsync(db, inv.DocumentDate, ct);
                        var je = new JournalEntry
                        {
                            DocumentNumber = jeNumber!, EntryDate = inv.DocumentDate, DocumentType = DocumentType.SalesInvoice,
                            SourceDocumentId = inv.Id, ReferenceNumber = inv.DocumentNumber,
                            Description = $"فاتورة مبيعات رقم {inv.DocumentNumber}" + (customer != null ? $" - {customer.Name}" : " - بيع سريع"),
                            IsPosted = true, CreatedByUserId = _user.Id, CreatedAt = DateTime.Now,
                            TotalDebit = totalJournal, TotalCredit = totalJournal
                        };
                        JournalEntryLine L(int accId, decimal dLocal, decimal dForeign, decimal cLocal, decimal cForeign, int? custId, string desc) => new()
                        {
                            AccountId = accId, CurrencyId = inv.CurrencyId, ExchangeRate = rate,
                            DebitLocal = dLocal, DebitForeign = dForeign, CreditLocal = cLocal, CreditForeign = cForeign,
                            CustomerId = custId, Description = desc
                        };
                        if (localRemain > 0 || remaining > 0) je.Lines.Add(L(customer!.AccountId!.Value, localRemain, remaining, 0, 0, customer.Id, $"عميل: {customer.Name}"));
                        if (paid > 0) je.Lines.Add(L(cashBox!.Id, localPaid, paid, 0, 0, null, "مبلغ مستلم من البيع"));
                        if (localRevenue > 0) je.Lines.Add(L(st!.SalesAccountId!.Value, 0, 0, localRevenue, MoneyMath.RoundAmount(net - totalTax), null, "إيراد مبيعات"));
                        if (totalTax > 0) je.Lines.Add(L(st!.OutputTaxAccountId!.Value, 0, 0, localTax, totalTax, null, "ضريبة مخرجات"));
                        if (localCost > 0)
                        {
                            // التكلفة محسوبة بالعملة الأساسية؛ المقابل الأجنبي مشتق من سعر صرف الفاتورة للعرض فقط
                            var foreignCost = rate == 1m ? localCost : MoneyMath.SafeDivideAmount(localCost, rate, "التكلفة بالعملة الأجنبية");
                            je.Lines.Add(L(st!.CostOfGoodsSoldAccountId!.Value, localCost, foreignCost, 0, 0, null, "تكلفة البضاعة المباعة"));
                            je.Lines.Add(L(st.InventoryAccountId!.Value, 0, 0, localCost, foreignCost, null, "مخزون - بضاعة مباعة"));
                        }
                        db.JournalEntries.Add(je);
                        await db.SaveChangesAsync(ct);

                        inv.JournalEntryId = je.Id;
                        inv.Status = DocumentStatus.Posted;
                        inv.UpdatedAt = DateTime.Now;
                        await db.SaveChangesAsync(ct);
                    }

                    await _audit.LogAsync(post ? AuditAction.Post : (isNew ? AuditAction.Create : AuditAction.Update), screen, nameof(SalesInvoice), inv.Id.ToString(), old,
                        JsonSerializer.Serialize(new { inv.DocumentNumber, inv.CustomerId, inv.NetTotal, inv.PaidAmount, inv.Status }));
                    await tx.CommitAsync(ct);
                    DataChangeHub.Publish(null);
                    return new SalesSaveResult
                    {
                        Id = inv.Id, DocumentNumber = inv.DocumentNumber, Status = inv.Status, NetTotal = inv.NetTotal,
                        PaidAmount = inv.PaidAmount, RemainingAmount = inv.RemainingAmount, JournalNumber = jeNumber, RowVersion = inv.RowVersion,
                        Warnings = warnings.ToList()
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
