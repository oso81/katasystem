using KATA__System_1._0_Data;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace KATASystem_1_0_Data.Services
{
    public class OperationalReportService : IOperationalReportService
    {
        private const string SalesScreen = "Sales.Reports";
        private const string PurchasesScreen = "Purchases.Reports";
        private const string WarehouseScreen = "Warehouse.Reports";

        private readonly IDbContextFactory<DBContext> _factory;
        private readonly IPermissionService _perm;

        public OperationalReportService(IDbContextFactory<DBContext> factory, IPermissionService perm)
        {
            _factory = factory;
            _perm = perm;
        }

        private void Need(string screen, string msg)
        {
            if (!_perm.Can(screen, PermissionAction.View))
                throw new ValidationException(msg);
        }

        private static string MapDocStatus(DocumentStatus s, decimal remaining) => s switch
        {
            DocumentStatus.Draft => "مسودة",
            DocumentStatus.Cancelled => "ملغاة",
            DocumentStatus.Posted => remaining <= 0m ? "مسددة" : "آجل / جزئي",
            _ => "معتمدة"
        };

        private static void ScaleBars<T>(IList<T> items, Func<T, decimal> val, Action<T, double> setHeight, double maxPx = 190d)
        {
            if (items.Count == 0) return;
            var max = items.Max(val);
            foreach (var it in items)
            {
                var v = val(it);
                var h = max <= 0m ? 14d : Math.Max(14d, Math.Round((double)(v / max) * maxPx, 1));
                setHeight(it, h);
            }
        }

        // ==================== تقارير المبيعات ====================

        public async Task<SalesInvoicesReportResult> GetSalesInvoicesReportAsync(int? customerId, DateTime? from, DateTime? to, CancellationToken ct = default)
        {
            Need(SalesScreen, "ليست لديك صلاحية عرض تقارير المبيعات.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var q = db.SalesInvoices.AsNoTracking().Include(x => x.Customer).Where(x => x.Status == DocumentStatus.Posted);
            if (customerId is > 0) q = q.Where(x => x.CustomerId == customerId);
            if (from != null) q = q.Where(x => x.DocumentDate >= from.Value.Date);
            if (to != null) q = q.Where(x => x.DocumentDate < to.Value.Date.AddDays(1));

            var list = await q.OrderByDescending(x => x.DocumentDate).ThenByDescending(x => x.Id).Take(2000).ToListAsync(ct);
            var res = new SalesInvoicesReportResult
            {
                TotalInvoicesCount = list.Count,
                TotalSalesAmount = list.Sum(x => x.NetTotal),
                TotalCollectedAmount = list.Sum(x => x.PaidAmount),
                TotalRemainingAmount = list.Sum(x => x.RemainingAmount)
            };
            for (int i = 0; i < list.Count; i++)
            {
                var x = list[i];
                res.Rows.Add(new SalesInvoiceReportRow
                {
                    RowNumber = i + 1,
                    InvoiceNumber = x.DocumentNumber,
                    InvoiceDate = x.DocumentDate,
                    CustomerName = x.Customer?.Name ?? "عميل نقدي",
                    TotalAmount = x.NetTotal,
                    PaidAmount = x.PaidAmount,
                    RemainingAmount = x.RemainingAmount,
                    Status = MapDocStatus(x.Status, x.RemainingAmount)
                });
            }
            return res;
        }

        public async Task<List<SalesByCustomerRow>> GetSalesByCustomerAsync(int? customerId, DateTime? from, DateTime? to, CancellationToken ct = default)
        {
            Need(SalesScreen, "ليست لديك صلاحية عرض تقارير المبيعات.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var q = db.SalesInvoices.AsNoTracking().Include(x => x.Customer).Where(x => x.Status == DocumentStatus.Posted);
            if (customerId is > 0) q = q.Where(x => x.CustomerId == customerId);
            if (from != null) q = q.Where(x => x.DocumentDate >= from.Value.Date);
            if (to != null) q = q.Where(x => x.DocumentDate < to.Value.Date.AddDays(1));

            var rows = await q
                .GroupBy(x => x.Customer != null ? x.Customer.Name : "عميل نقدي")
                .Select(g => new SalesByCustomerRow
                {
                    CustomerName = g.Key,
                    InvoicesCount = g.Count(),
                    TotalSales = g.Sum(x => x.NetTotal)
                })
                .OrderByDescending(r => r.TotalSales)
                .Take(12)
                .ToListAsync(ct);

            ScaleBars(rows, r => r.TotalSales, (r, h) => r.BarHeight = h);
            return rows;
        }

        public async Task<SalesPeriodReportResult> GetSalesPeriodReportAsync(DateTime from, DateTime to, bool byMonth, CancellationToken ct = default)
        {
            Need(SalesScreen, "ليست لديك صلاحية عرض تقارير المبيعات.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var start = from.Date;
            var endExcl = to.Date.AddDays(1);

            var invs = await db.SalesInvoices.AsNoTracking()
                .Include(x => x.Lines)
                .Where(x => x.Status == DocumentStatus.Posted && x.DocumentDate >= start && x.DocumentDate < endExcl)
                .ToListAsync(ct);

            decimal totalSales = invs.Sum(x => MoneyMath.ToLocal(x.NetTotal, x.ExchangeRate));
            decimal totalTax = invs.Sum(x => MoneyMath.ToLocal(x.TotalTax, x.ExchangeRate));
            decimal totalCost = invs.SelectMany(x => x.Lines).Sum(l => MoneyMath.RoundAmount(l.BaseQuantity * l.UnitCost));

            var points = byMonth
                ? invs.GroupBy(x => new { x.DocumentDate.Year, x.DocumentDate.Month })
                    .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
                    .Select(g => new PeriodTrendPoint { PeriodLabel = $"{g.Key.Year}/{g.Key.Month:00}", Value = g.Sum(x => x.NetTotal) })
                    .ToList()
                : invs.GroupBy(x => x.DocumentDate.Date)
                    .OrderBy(g => g.Key)
                    .Select(g => new PeriodTrendPoint { PeriodLabel = g.Key.ToString("MM/dd"), Value = g.Sum(x => x.NetTotal) })
                    .TakeLast(12)
                    .ToList();

            ScaleBars(points, p => p.Value, (p, h) => p.BarHeight = h);

            return new SalesPeriodReportResult
            {
                TotalSales = totalSales,
                InvoicesCount = invs.Count,
                EstimatedNetProfit = MoneyMath.RoundAmount((totalSales - totalTax) - totalCost),
                Points = points
            };
        }

        public async Task<List<CustomerStatementSummaryRow>> GetCustomerStatementsSummaryAsync(int? customerId, DateTime? from, DateTime? to, CancellationToken ct = default)
        {
            Need(SalesScreen, "ليست لديك صلاحية عرض تقارير المبيعات.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var cq = db.Customers.AsNoTracking().Include(c => c.Account).Where(c => c.IsActive);
            if (customerId is > 0) cq = cq.Where(c => c.Id == customerId);
            var customers = await cq.OrderBy(c => c.Name).ToListAsync(ct);
            var ids = customers.Select(c => c.Id).ToList();
            if (ids.Count == 0) return new();

            var start = from?.Date;
            var endExcl = to?.Date.AddDays(1);

            var salesAll = await db.SalesInvoices.AsNoTracking()
                .Where(x => x.Status == DocumentStatus.Posted && x.CustomerId != null && ids.Contains(x.CustomerId.Value))
                .Select(x => new { CustomerId = x.CustomerId!.Value, x.DocumentDate, LocalNet = x.NetTotal * x.ExchangeRate, LocalPaid = x.PaidAmount * x.ExchangeRate })
                .ToListAsync(ct);

            var returnsAll = await db.SalesReturns.AsNoTracking()
                .Where(x => x.Status == DocumentStatus.Posted && x.CustomerId != null && ids.Contains(x.CustomerId.Value))
                .Select(x => new { CustomerId = x.CustomerId!.Value, x.DocumentDate, LocalNet = x.NetTotal * x.ExchangeRate, LocalRefund = x.RefundedAmount * x.ExchangeRate })
                .ToListAsync(ct);

            var vouchersAll = await db.Vouchers.AsNoTracking()
                .Where(v => v.Status == DocumentStatus.Posted && v.VoucherType == VoucherType.Receipt && v.CustomerId != null && ids.Contains(v.CustomerId.Value))
                .Select(v => new { CustomerId = v.CustomerId!.Value, v.VoucherDate, LocalAmt = v.Amount * v.ExchangeRate })
                .ToListAsync(ct);

            var rows = new List<CustomerStatementSummaryRow>();
            int idx = 1;
            foreach (var c in customers)
            {
                var cSales = salesAll.Where(x => x.CustomerId == c.Id).ToList();
                var cRets = returnsAll.Where(x => x.CustomerId == c.Id).ToList();
                var cVchs = vouchersAll.Where(x => x.CustomerId == c.Id).ToList();

                decimal open = c.Account?.OpeningBalance ?? 0m;
                if (start != null)
                {
                    open += cSales.Where(x => x.DocumentDate < start).Sum(x => x.LocalNet - x.LocalPaid);
                    open -= cRets.Where(x => x.DocumentDate < start).Sum(x => x.LocalNet - x.LocalRefund);
                    open -= cVchs.Where(x => x.VoucherDate < start).Sum(x => x.LocalAmt);
                }

                var pSales = cSales.Where(x => (start == null || x.DocumentDate >= start) && (endExcl == null || x.DocumentDate < endExcl)).ToList();
                var pRets = cRets.Where(x => (start == null || x.DocumentDate >= start) && (endExcl == null || x.DocumentDate < endExcl)).ToList();
                var pVchs = cVchs.Where(x => (start == null || x.VoucherDate >= start) && (endExcl == null || x.VoucherDate < endExcl)).ToList();

                decimal totSales = pSales.Sum(x => x.LocalNet);
                decimal totRets = pRets.Sum(x => x.LocalNet);
                decimal totVchs = pVchs.Sum(x => x.LocalAmt) + pSales.Sum(x => x.LocalPaid);
                decimal closing = open + totSales - totRets - totVchs + pRets.Sum(x => x.LocalRefund);

                rows.Add(new CustomerStatementSummaryRow
                {
                    RowNumber = idx++,
                    CustomerName = c.Name,
                    OpeningBalance = MoneyMath.RoundAmount(open),
                    TotalSales = MoneyMath.RoundAmount(totSales),
                    SalesReturns = MoneyMath.RoundAmount(totRets),
                    ReceiptVouchers = MoneyMath.RoundAmount(totVchs),
                    ClosingBalance = MoneyMath.RoundAmount(closing)
                });
            }
            return rows;
        }

        // ==================== تقارير المشتريات ====================

        public async Task<PurchaseInvoicesReportResult> GetPurchaseInvoicesReportAsync(int? supplierId, DateTime? from, DateTime? to, CancellationToken ct = default)
        {
            Need(PurchasesScreen, "ليست لديك صلاحية عرض تقارير المشتريات.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var q = db.PurchaseInvoices.AsNoTracking().Include(x => x.Supplier).Where(x => x.Status == DocumentStatus.Posted);
            if (supplierId is > 0) q = q.Where(x => x.SupplierId == supplierId);
            if (from != null) q = q.Where(x => x.DocumentDate >= from.Value.Date);
            if (to != null) q = q.Where(x => x.DocumentDate < to.Value.Date.AddDays(1));

            var list = await q.OrderByDescending(x => x.DocumentDate).ThenByDescending(x => x.Id).Take(2000).ToListAsync(ct);
            var paid = list.Where(x => x.RemainingAmount <= 0m).ToList();
            var unpaid = list.Where(x => x.RemainingAmount > 0m).ToList();

            var res = new PurchaseInvoicesReportResult
            {
                TotalPurchasesAmount = list.Sum(x => x.NetTotal),
                TotalInvoicesCount = list.Count,
                PaidInvoicesCount = paid.Count,
                PaidInvoicesAmount = list.Sum(x => x.PaidAmount),
                UnpaidInvoicesCount = unpaid.Count,
                UnpaidInvoicesAmount = unpaid.Sum(x => x.RemainingAmount)
            };

            for (int i = 0; i < list.Count; i++)
            {
                var x = list[i];
                res.Rows.Add(new PurchaseInvoiceReportRow
                {
                    RowNumber = i + 1,
                    InvoiceNumber = x.DocumentNumber,
                    InvoiceDate = x.DocumentDate,
                    SupplierName = x.Supplier?.Name ?? "-",
                    TotalAmount = x.NetTotal,
                    PaidAmount = x.PaidAmount,
                    RemainingAmount = x.RemainingAmount,
                    DueDate = x.DocumentDate.AddDays(30),
                    Status = MapDocStatus(x.Status, x.RemainingAmount)
                });
            }
            return res;
        }

        public async Task<List<PurchasesBySupplierRow>> GetPurchasesBySupplierAsync(int? supplierId, DateTime? from, DateTime? to, CancellationToken ct = default)
        {
            Need(PurchasesScreen, "ليست لديك صلاحية عرض تقارير المشتريات.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var q = db.PurchaseInvoices.AsNoTracking().Include(x => x.Supplier).Where(x => x.Status == DocumentStatus.Posted);
            if (supplierId is > 0) q = q.Where(x => x.SupplierId == supplierId);
            if (from != null) q = q.Where(x => x.DocumentDate >= from.Value.Date);
            if (to != null) q = q.Where(x => x.DocumentDate < to.Value.Date.AddDays(1));

            var rows = await q
                .GroupBy(x => x.Supplier.Name)
                .Select(g => new PurchasesBySupplierRow
                {
                    SupplierName = g.Key,
                    InvoicesCount = g.Count(),
                    TotalPurchases = g.Sum(x => x.NetTotal)
                })
                .OrderByDescending(r => r.TotalPurchases)
                .Take(12)
                .ToListAsync(ct);

            ScaleBars(rows, r => r.TotalPurchases, (r, h) => r.BarHeight = h);
            return rows;
        }

        public async Task<PurchasesPeriodReportResult> GetPurchasesPeriodReportAsync(DateTime from, DateTime to, bool byMonth, CancellationToken ct = default)
        {
            Need(PurchasesScreen, "ليست لديك صلاحية عرض تقارير المشتريات.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var start = from.Date;
            var endExcl = to.Date.AddDays(1);

            var invs = await db.PurchaseInvoices.AsNoTracking()
                .Where(x => x.Status == DocumentStatus.Posted && x.DocumentDate >= start && x.DocumentDate < endExcl)
                .ToListAsync(ct);

            var points = byMonth
                ? invs.GroupBy(x => new { x.DocumentDate.Year, x.DocumentDate.Month })
                    .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
                    .Select(g => new PeriodTrendPoint { PeriodLabel = $"{g.Key.Year}/{g.Key.Month:00}", Value = g.Sum(x => x.NetTotal) })
                    .ToList()
                : invs.GroupBy(x => x.DocumentDate.Date)
                    .OrderBy(g => g.Key)
                    .Select(g => new PeriodTrendPoint { PeriodLabel = g.Key.ToString("MM/dd"), Value = g.Sum(x => x.NetTotal) })
                    .TakeLast(12)
                    .ToList();

            ScaleBars(points, p => p.Value, (p, h) => p.BarHeight = h);

            return new PurchasesPeriodReportResult
            {
                TotalPurchases = invs.Sum(x => MoneyMath.ToLocal(x.NetTotal, x.ExchangeRate)),
                InvoicesCount = invs.Count,
                Points = points
            };
        }

        public async Task<List<PurchaseInvoiceReportRow>> GetUnpaidPurchaseInvoicesAsync(DateTime? from, DateTime? to, CancellationToken ct = default)
        {
            Need(PurchasesScreen, "ليست لديك صلاحية عرض تقارير المشتريات.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var q = db.PurchaseInvoices.AsNoTracking().Include(x => x.Supplier)
                .Where(x => x.Status == DocumentStatus.Posted && x.RemainingAmount > 0m);
            if (from != null) q = q.Where(x => x.DocumentDate >= from.Value.Date);
            if (to != null) q = q.Where(x => x.DocumentDate < to.Value.Date.AddDays(1));

            var list = await q.OrderBy(x => x.DocumentDate).ThenBy(x => x.Id).Take(1000).ToListAsync(ct);
            return list.Select((x, i) =>
            {
                var due = x.DocumentDate.AddDays(30);
                return new PurchaseInvoiceReportRow
                {
                    RowNumber = i + 1,
                    InvoiceNumber = x.DocumentNumber,
                    InvoiceDate = x.DocumentDate,
                    SupplierName = x.Supplier?.Name ?? "-",
                    TotalAmount = x.NetTotal,
                    PaidAmount = x.PaidAmount,
                    RemainingAmount = x.RemainingAmount,
                    DueDate = due,
                    Status = due < DateTime.Today ? "متأخرة" : "مستحقة"
                };
            }).ToList();
        }

        public async Task<List<PurchaseReturnReportRow>> GetPurchaseReturnsReportAsync(DateTime? from, DateTime? to, CancellationToken ct = default)
        {
            Need(PurchasesScreen, "ليست لديك صلاحية عرض تقارير المشتريات.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var q = db.PurchaseReturns.AsNoTracking().Include(x => x.Supplier).Include(x => x.OriginalInvoice)
                .Where(x => x.Status == DocumentStatus.Posted);
            if (from != null) q = q.Where(x => x.DocumentDate >= from.Value.Date);
            if (to != null) q = q.Where(x => x.DocumentDate < to.Value.Date.AddDays(1));

            var list = await q.OrderByDescending(x => x.DocumentDate).ThenByDescending(x => x.Id).Take(1000).ToListAsync(ct);
            return list.Select((x, i) => new PurchaseReturnReportRow
            {
                RowNumber = i + 1,
                ReturnNumber = x.DocumentNumber,
                SupplierName = x.Supplier?.Name ?? "-",
                OriginalInvoiceNumber = x.OriginalInvoice?.DocumentNumber ?? "-",
                ReturnTotal = x.NetTotal,
                ReturnReason = string.IsNullOrWhiteSpace(x.Description) ? "-" : x.Description
            }).ToList();
        }

        public async Task<List<SupplierStatementSummaryRow>> GetSupplierStatementsSummaryAsync(int? supplierId, DateTime? from, DateTime? to, CancellationToken ct = default)
        {
            Need(PurchasesScreen, "ليست لديك صلاحية عرض تقارير المشتريات.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var sq = db.Suppliers.AsNoTracking().Include(s => s.Account).Where(s => s.IsActive);
            if (supplierId is > 0) sq = sq.Where(s => s.Id == supplierId);
            var suppliers = await sq.OrderBy(s => s.Name).ToListAsync(ct);
            var ids = suppliers.Select(s => s.Id).ToList();
            if (ids.Count == 0) return new();

            var start = from?.Date;
            var endExcl = to?.Date.AddDays(1);

            var purchAll = await db.PurchaseInvoices.AsNoTracking()
                .Where(x => x.Status == DocumentStatus.Posted && ids.Contains(x.SupplierId))
                .Select(x => new { x.SupplierId, x.DocumentDate, LocalNet = x.NetTotal * x.ExchangeRate, LocalPaid = x.PaidAmount * x.ExchangeRate })
                .ToListAsync(ct);

            var retsAll = await db.PurchaseReturns.AsNoTracking()
                .Where(x => x.Status == DocumentStatus.Posted && ids.Contains(x.SupplierId))
                .Select(x => new { x.SupplierId, x.DocumentDate, LocalNet = x.NetTotal * x.ExchangeRate, LocalPaid = x.PaidAmount * x.ExchangeRate })
                .ToListAsync(ct);

            var vchsAll = await db.Vouchers.AsNoTracking()
                .Where(v => v.Status == DocumentStatus.Posted && v.VoucherType == VoucherType.Payment && v.SupplierId != null && ids.Contains(v.SupplierId.Value))
                .Select(v => new { SupplierId = v.SupplierId!.Value, v.VoucherDate, LocalAmt = v.Amount * v.ExchangeRate })
                .ToListAsync(ct);

            var rows = new List<SupplierStatementSummaryRow>();
            int idx = 1;
            foreach (var s in suppliers)
            {
                var sp = purchAll.Where(x => x.SupplierId == s.Id).ToList();
                var sr = retsAll.Where(x => x.SupplierId == s.Id).ToList();
                var sv = vchsAll.Where(x => x.SupplierId == s.Id).ToList();

                decimal open = s.Account?.OpeningBalance ?? 0m;
                if (start != null)
                {
                    open += sp.Where(x => x.DocumentDate < start).Sum(x => x.LocalNet - x.LocalPaid);
                    open -= sr.Where(x => x.DocumentDate < start).Sum(x => x.LocalNet - x.LocalPaid);
                    open -= sv.Where(x => x.VoucherDate < start).Sum(x => x.LocalAmt);
                }

                var pp = sp.Where(x => (start == null || x.DocumentDate >= start) && (endExcl == null || x.DocumentDate < endExcl)).ToList();
                var pr = sr.Where(x => (start == null || x.DocumentDate >= start) && (endExcl == null || x.DocumentDate < endExcl)).ToList();
                var pv = sv.Where(x => (start == null || x.VoucherDate >= start) && (endExcl == null || x.VoucherDate < endExcl)).ToList();

                decimal totRet = pr.Sum(x => x.LocalNet);
                decimal totPay = pv.Sum(x => x.LocalAmt) + pp.Sum(x => x.LocalPaid);
                decimal closing = open + pp.Sum(x => x.LocalNet) - totRet - totPay + pr.Sum(x => x.LocalPaid);

                rows.Add(new SupplierStatementSummaryRow
                {
                    RowNumber = idx++,
                    SupplierName = s.Name,
                    OpeningBalance = MoneyMath.RoundAmount(open),
                    PurchaseReturns = MoneyMath.RoundAmount(totRet),
                    PaymentVouchers = MoneyMath.RoundAmount(totPay),
                    ClosingBalance = MoneyMath.RoundAmount(closing)
                });
            }
            return rows;
        }

        // ==================== تقارير المستودعات ====================

        public async Task<StockValuationReportResult> GetStockValuationReportAsync(int? warehouseId, int? categoryId, int? itemId, CancellationToken ct = default)
        {
            Need(WarehouseScreen, "ليست لديك صلاحية عرض تقارير المستودعات.");
            await using var db = await _factory.CreateDbContextAsync(ct);

            var iq = db.Items.AsNoTracking()
                .Include(i => i.Category)
                .Include(i => i.Units).ThenInclude(u => u.Unit)
                .AsSplitQuery()
                .Where(i => i.IsActive);

            if (categoryId is > 0) iq = iq.Where(i => i.CategoryId == categoryId);
            if (itemId is > 0) iq = iq.Where(i => i.Id == itemId);

            var items = await iq.OrderBy(i => i.Code).ToListAsync(ct);
            var itemIds = items.Select(i => i.Id).ToList();

            var bq = db.StockBalances.AsNoTracking().Where(b => itemIds.Contains(b.ItemId));
            if (warehouseId is > 0) bq = bq.Where(b => b.WarehouseId == warehouseId);
            var balances = await bq.ToListAsync(ct);

            var grouped = balances.GroupBy(b => b.ItemId).ToDictionary(
                g => g.Key,
                g =>
                {
                    var qty = g.Sum(x => x.Quantity);
                    var val = g.Sum(x => x.Quantity * x.AverageCost);
                    var cost = qty > 0m && val > 0m ? MoneyMath.RoundPrice(val / qty) : g.Where(x => x.AverageCost > 0).Select(x => x.AverageCost).FirstOrDefault();
                    return (Qty: qty, Cost: cost, Val: MoneyMath.RoundAmount(qty * cost));
                });

            var res = new StockValuationReportResult();
            int idx = 1;
            foreach (var it in items)
            {
                grouped.TryGetValue(it.Id, out var st);
                var defUnit = it.Units.OrderByDescending(u => u.IsDefault).FirstOrDefault()?.Unit?.Name ?? "-";
                bool low = it.MinQuantity > 0m && st.Qty <= it.MinQuantity;
                if (low) res.LowStockCount++;

                res.Rows.Add(new StockValuationReportRow
                {
                    RowNumber = idx++,
                    ItemName = it.Name,
                    CategoryName = it.Category?.Name ?? "-",
                    UnitName = defUnit,
                    Quantity = st.Qty,
                    UnitCost = st.Cost,
                    TotalValue = st.Val,
                    Status = low ? "تحت الحد" : "طبيعي"
                });
            }

            res.TotalItemsCount = res.Rows.Count;
            res.TotalStockQuantity = res.Rows.Sum(r => r.Quantity);
            res.TotalInventoryValue = res.Rows.Sum(r => r.TotalValue);
            return res;
        }

        private static string MovementLabel(StockMovementType t) => t switch
        {
            StockMovementType.PurchaseIn => "وارد مشتريات",
            StockMovementType.PurchaseReturnOut => "مرتجع مشتريات",
            StockMovementType.SaleOut => "منصرف مبيعات",
            StockMovementType.SaleReturnIn => "مرتجع مبيعات",
            StockMovementType.TransferIn => "وارد تحويل",
            StockMovementType.TransferOut => "منصرف تحويل",
            StockMovementType.CountAdjustment => "تسوية جرد",
            StockMovementType.Opening => "رصيد افتتاحي",
            _ => t.ToString()
        };

        private static bool IsInMovement(StockMovementType t, decimal qty) => t switch
        {
            StockMovementType.PurchaseIn or StockMovementType.SaleReturnIn or StockMovementType.TransferIn or StockMovementType.Opening => true,
            StockMovementType.CountAdjustment => qty >= 0m,
            _ => false
        };

        public async Task<ItemMovementReportResult> GetItemMovementReportAsync(int itemId, int? warehouseId, DateTime? from, DateTime? to, CancellationToken ct = default)
        {
            Need(WarehouseScreen, "ليست لديك صلاحية عرض تقارير المستودعات.");
            if (itemId <= 0) throw new ValidationException("اختر الصنف أولاً لعرض حركة كارت الصنف.");

            await using var db = await _factory.CreateDbContextAsync(ct);
            var q = db.StockMovements.AsNoTracking().Include(m => m.Warehouse).Where(m => m.ItemId == itemId);
            if (warehouseId is > 0) q = q.Where(m => m.WarehouseId == warehouseId);

            var all = await q.OrderBy(m => m.MovementDate).ThenBy(m => m.Id).ToListAsync(ct);
            var start = from?.Date;
            var endExcl = to?.Date.AddDays(1);

            decimal running = 0m;
            var res = new ItemMovementReportResult();
            int idx = 1;

            foreach (var m in all)
            {
                bool isIn = IsInMovement(m.MovementType, m.Quantity);
                decimal absQty = Math.Abs(m.Quantity);
                decimal delta = isIn ? absQty : -absQty;

                if (start != null && m.MovementDate < start)
                {
                    running += delta;
                    continue;
                }
                if (endExcl != null && m.MovementDate >= endExcl) continue;

                running += delta;
                if (isIn) res.TotalInQuantity += absQty;
                else res.TotalOutQuantity += absQty;

                res.Rows.Add(new ItemMovementReportRow
                {
                    RowNumber = idx++,
                    MovementDate = m.MovementDate,
                    MovementType = MovementLabel(m.MovementType),
                    ReferenceNumber = m.DocumentNumber ?? "-",
                    WarehouseName = m.Warehouse?.Name ?? "-",
                    QuantityIn = isIn ? absQty : 0m,
                    QuantityOut = isIn ? 0m : absQty,
                    RunningBalance = running
                });
            }

            res.FinalBalanceQuantity = running;
            return res;
        }

        public async Task<StockExpiryReportResult> GetExpiryReportAsync(int? warehouseId, int? categoryId, string? filterMode, int alertDays = 30, CancellationToken ct = default)
        {
            Need(WarehouseScreen, "ليست لديك صلاحية عرض تقارير المستودعات.");
            await using var db = await _factory.CreateDbContextAsync(ct);

            var iq = db.Items.AsNoTracking().Include(i => i.DefaultWarehouse).Where(i => i.IsActive && (i.TracksExpiry || i.ExpiryDate != null));
            if (categoryId is > 0) iq = iq.Where(i => i.CategoryId == categoryId);
            var items = await iq.OrderBy(i => i.ExpiryDate).ToListAsync(ct);

            var ids = items.Select(i => i.Id).ToList();
            var bq = db.StockBalances.AsNoTracking().Include(b => b.Warehouse).Where(b => ids.Contains(b.ItemId));
            if (warehouseId is > 0) bq = bq.Where(b => b.WarehouseId == warehouseId);
            var balances = await bq.ToListAsync(ct);

            var res = new StockExpiryReportResult();
            var today = DateTime.Today;
            int idx = 1;

            foreach (var it in items)
            {
                var itemBals = balances.Where(b => b.ItemId == it.Id).ToList();
                var entries = itemBals.Count > 0
                    ? itemBals.Select(b => (Wh: b.Warehouse?.Name ?? "-", Qty: b.Quantity)).ToList()
                    : (warehouseId is > 0 ? new List<(string Wh, decimal Qty)>() : new List<(string Wh, decimal Qty)> { (it.DefaultWarehouse?.Name ?? "-", 0m) });

                foreach (var e in entries)
                {
                    int remDays = it.ExpiryDate.HasValue ? (it.ExpiryDate.Value.Date - today).Days : 9999;
                    string status = !it.ExpiryDate.HasValue ? "سليم"
                        : remDays < 0 ? "منتهي"
                        : remDays <= alertDays ? "قريب الانتهاء"
                        : "سليم";

                    if (status == "منتهي") res.ExpiredItemsCount++;
                    else if (status == "قريب الانتهاء") res.ExpiringSoonCount++;
                    else res.ValidItemsCount++;

                    if (filterMode == "منتهي الصلاحية" && status != "منتهي") continue;
                    if (filterMode == "قريب الانتهاء" && status != "قريب الانتهاء") continue;
                    if (filterMode == "سليم" && status != "سليم") continue;

                    res.Rows.Add(new StockExpiryReportRow
                    {
                        RowNumber = idx++,
                        ItemName = it.Name,
                        WarehouseName = e.Wh,
                        Quantity = e.Qty,
                        ValidityDate = it.ProductionDate,
                        ExpiryDate = it.ExpiryDate,
                        RemainingDays = it.ExpiryDate.HasValue ? remDays : 0,
                        ExpiryStatus = status
                    });
                }
            }

            return res;
        }
    }
}
