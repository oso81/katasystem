using KATA__System_1._0_Data;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace KATASystem_1_0_Data.Services
{
    public class PostingService : IPostingService
    {
        private const string DocsScreen = "Accounting.DocumentsPosting";
        private const string StockScreen = "Accounting.StockPosting";

        private readonly IDbContextFactory<DBContext> _factory;
        private readonly IPermissionService _perm;
        private readonly IPurchaseService _purchases;
        private readonly IPurchaseReturnService _purchaseReturns;
        private readonly ISalesService _sales;
        private readonly ISalesReturnService _salesReturns;
        private readonly IStockService _stock;

        public PostingService(
            IDbContextFactory<DBContext> factory,
            IPermissionService perm,
            IPurchaseService purchases,
            IPurchaseReturnService purchaseReturns,
            ISalesService sales,
            ISalesReturnService salesReturns,
            IStockService stock)
        {
            _factory = factory;
            _perm = perm;
            _purchases = purchases;
            _purchaseReturns = purchaseReturns;
            _sales = sales;
            _salesReturns = salesReturns;
            _stock = stock;
        }

        private static string MapDocStatus(DocumentStatus s) => s switch
        {
            DocumentStatus.Posted => "مرحلة",
            DocumentStatus.Cancelled => "ملغاة",
            _ => "غير مرحلة"
        };

        private static bool MatchesStatusFilter(DocumentStatus st, DocumentPostingFilter f)
        {
            if (f.Status != null && st != f.Status.Value) return false;
            if (f.PostedOnly == true && st != DocumentStatus.Posted) return false;
            if (f.PostedOnly == false && st == DocumentStatus.Posted) return false;
            return true;
        }

        public async Task<List<DocumentPostingRow>> GetDocumentsAsync(DocumentPostingFilter filter, CancellationToken ct = default)
        {
            if (!_perm.Can(DocsScreen, PermissionAction.View))
                throw new ValidationException("ليست لديك صلاحية عرض شاشة ترحيل الفواتير والمستندات.");

            await using var db = await _factory.CreateDbContextAsync(ct);
            var rows = new List<DocumentPostingRow>();
            var from = filter.FromDate?.Date;
            var toExcl = filter.ToDate?.Date.AddDays(1);

            bool wantPurchases = filter.OperationGroup is null or "الكل" or "المشتريات";
            bool wantSales = filter.OperationGroup is null or "الكل" or "المبيعات";

            if (wantPurchases && filter.DocumentType is null or DocumentType.PurchaseInvoice)
            {
                var q = db.PurchaseInvoices.AsNoTracking().Include(x => x.Supplier).Include(x => x.Warehouse).AsQueryable();
                if (from != null) q = q.Where(x => x.DocumentDate >= from);
                if (toExcl != null) q = q.Where(x => x.DocumentDate < toExcl);
                var list = await q.OrderByDescending(x => x.DocumentDate).ThenByDescending(x => x.Id).Take(500).ToListAsync(ct);
                foreach (var x in list.Where(i => MatchesStatusFilter(i.Status, filter)))
                    rows.Add(new DocumentPostingRow
                    {
                        Id = x.Id, DocumentType = DocumentType.PurchaseInvoice, DocumentNumber = x.DocumentNumber,
                        DocumentDate = x.DocumentDate, PartyName = x.Supplier?.Name ?? "-", WarehouseName = x.Warehouse?.Name ?? "-",
                        TotalAmount = x.NetTotal, RawStatus = x.Status, Status = MapDocStatus(x.Status), JournalEntryId = x.JournalEntryId
                    });
            }

            if (wantPurchases && filter.DocumentType is null or DocumentType.PurchaseReturn)
            {
                var q = db.PurchaseReturns.AsNoTracking().Include(x => x.Supplier).Include(x => x.Warehouse).AsQueryable();
                if (from != null) q = q.Where(x => x.DocumentDate >= from);
                if (toExcl != null) q = q.Where(x => x.DocumentDate < toExcl);
                var list = await q.OrderByDescending(x => x.DocumentDate).ThenByDescending(x => x.Id).Take(500).ToListAsync(ct);
                foreach (var x in list.Where(i => MatchesStatusFilter(i.Status, filter)))
                    rows.Add(new DocumentPostingRow
                    {
                        Id = x.Id, DocumentType = DocumentType.PurchaseReturn, DocumentNumber = x.DocumentNumber,
                        DocumentDate = x.DocumentDate, PartyName = x.Supplier?.Name ?? "-", WarehouseName = x.Warehouse?.Name ?? "-",
                        TotalAmount = x.NetTotal, RawStatus = x.Status, Status = MapDocStatus(x.Status), JournalEntryId = x.JournalEntryId
                    });
            }

            if (wantSales && filter.DocumentType is null or DocumentType.SalesInvoice)
            {
                var q = db.SalesInvoices.AsNoTracking().Include(x => x.Customer).Include(x => x.Warehouse).AsQueryable();
                if (from != null) q = q.Where(x => x.DocumentDate >= from);
                if (toExcl != null) q = q.Where(x => x.DocumentDate < toExcl);
                var list = await q.OrderByDescending(x => x.DocumentDate).ThenByDescending(x => x.Id).Take(500).ToListAsync(ct);
                foreach (var x in list.Where(i => MatchesStatusFilter(i.Status, filter)))
                    rows.Add(new DocumentPostingRow
                    {
                        Id = x.Id, DocumentType = DocumentType.SalesInvoice, DocumentNumber = x.DocumentNumber,
                        DocumentDate = x.DocumentDate, PartyName = x.Customer?.Name ?? "عميل نقدي", WarehouseName = x.Warehouse?.Name ?? "-",
                        TotalAmount = x.NetTotal, RawStatus = x.Status, Status = MapDocStatus(x.Status), JournalEntryId = x.JournalEntryId
                    });
            }

            if (wantSales && filter.DocumentType is null or DocumentType.SalesReturn)
            {
                var q = db.SalesReturns.AsNoTracking().Include(x => x.Customer).Include(x => x.Warehouse).AsQueryable();
                if (from != null) q = q.Where(x => x.DocumentDate >= from);
                if (toExcl != null) q = q.Where(x => x.DocumentDate < toExcl);
                var list = await q.OrderByDescending(x => x.DocumentDate).ThenByDescending(x => x.Id).Take(500).ToListAsync(ct);
                foreach (var x in list.Where(i => MatchesStatusFilter(i.Status, filter)))
                    rows.Add(new DocumentPostingRow
                    {
                        Id = x.Id, DocumentType = DocumentType.SalesReturn, DocumentNumber = x.DocumentNumber,
                        DocumentDate = x.DocumentDate, PartyName = x.Customer?.Name ?? "عميل نقدي", WarehouseName = x.Warehouse?.Name ?? "-",
                        TotalAmount = x.NetTotal, RawStatus = x.Status, Status = MapDocStatus(x.Status), JournalEntryId = x.JournalEntryId
                    });
            }

            return rows.OrderByDescending(r => r.DocumentDate).ThenByDescending(r => r.Id).ToList();
        }

        public async Task<(int Done, List<string> Failed)> PostDocumentsAsync(IEnumerable<DocumentPostingKey> items, CancellationToken ct = default)
        {
            if (!_perm.Can(DocsScreen, PermissionAction.Post))
                throw new ValidationException("ليست لديك صلاحية ترحيل الفواتير والمستندات.");

            int done = 0;
            var failed = new List<string>();

            foreach (var key in items.Distinct())
            {
                try
                {
                    switch (key.DocumentType)
                    {
                        case DocumentType.PurchaseInvoice:
                        {
                            var inv = await _purchases.GetAsync(key.Id, ct) ?? throw new ValidationException($"فاتورة الشراء #{key.Id} غير موجودة.");
                            if (inv.Status != DocumentStatus.Draft) { failed.Add($"{inv.DocumentNumber}: مرحلة مسبقاً."); continue; }
                            await _purchases.PostAsync(new PurchaseInvoiceDto
                            {
                                Id = inv.Id, RowVersion = inv.RowVersion, Date = inv.DocumentDate,
                                SupplierId = inv.SupplierId, WarehouseId = inv.WarehouseId, CurrencyId = inv.CurrencyId,
                                ExchangeRate = inv.ExchangeRate, PaymentMethod = inv.PaymentMethod, CashAccountId = inv.CashAccountId,
                                Reference = inv.Reference, Notes = inv.Description, PaidAmount = inv.PaidAmount,
                                Lines = inv.Lines.Select(l => new PurchaseLineDto
                                {
                                    ItemId = l.ItemId, ItemUnitId = l.ItemUnitId, Quantity = l.Quantity,
                                    UnitPrice = l.UnitPrice, Discount = l.DiscountAmount, Tax = l.TaxAmount
                                }).ToList()
                            }, ct);
                            done++;
                            break;
                        }
                        case DocumentType.PurchaseReturn:
                        {
                            var ret = await _purchaseReturns.GetAsync(key.Id, ct) ?? throw new ValidationException($"مرتجع الشراء #{key.Id} غير موجود.");
                            if (ret.Status != DocumentStatus.Draft) { failed.Add($"{ret.DocumentNumber}: مرحل مسبقاً."); continue; }
                            if (ret.OriginalInvoiceId == null) { failed.Add($"{ret.DocumentNumber}: غير مربوط بفاتورة شراء أصلية."); continue; }
                            await _purchaseReturns.PostAsync(new PurchaseReturnDto
                            {
                                Id = ret.Id, RowVersion = ret.RowVersion, Date = ret.DocumentDate,
                                OriginalInvoiceId = ret.OriginalInvoiceId.Value, WarehouseId = ret.WarehouseId,
                                PaymentMethod = ret.PaymentMethod, CashAccountId = ret.CashAccountId,
                                Notes = ret.Description, RefundedAmount = ret.PaidAmount,
                                Lines = ret.Lines.Select(l => new PurchaseReturnLineDto { ItemUnitId = l.ItemUnitId, Quantity = l.Quantity }).ToList()
                            }, ct);
                            done++;
                            break;
                        }
                        case DocumentType.SalesInvoice:
                        {
                            var inv = await _sales.GetAsync(key.Id, ct) ?? throw new ValidationException($"فاتورة المبيعات #{key.Id} غير موجودة.");
                            if (inv.Status != DocumentStatus.Draft) { failed.Add($"{inv.DocumentNumber}: مرحلة مسبقاً."); continue; }
                            await _sales.PostAsync(new SalesInvoiceDto
                            {
                                Id = inv.Id, RowVersion = inv.RowVersion, InvoiceType = inv.InvoiceType, Date = inv.DocumentDate,
                                CustomerId = inv.CustomerId, WarehouseId = inv.WarehouseId, CurrencyId = inv.CurrencyId,
                                ExchangeRate = inv.ExchangeRate, PaymentMethod = inv.PaymentMethod, CashAccountId = inv.CashAccountId,
                                Notes = inv.Description, PaidAmount = inv.PaidAmount, IsOnHold = inv.IsOnHold,
                                Lines = inv.Lines.Select(l => new SalesLineDto
                                {
                                    ItemId = l.ItemId, ItemUnitId = l.ItemUnitId, Quantity = l.Quantity,
                                    UnitPrice = l.UnitPrice, Discount = l.DiscountAmount, Tax = l.TaxAmount
                                }).ToList()
                            }, ct);
                            done++;
                            break;
                        }
                        case DocumentType.SalesReturn:
                        {
                            var ret = await _salesReturns.GetAsync(key.Id, ct) ?? throw new ValidationException($"مرتجع المبيعات #{key.Id} غير موجود.");
                            if (ret.Status != DocumentStatus.Draft) { failed.Add($"{ret.DocumentNumber}: مرحل مسبقاً."); continue; }
                            if (ret.OriginalInvoiceId == null) { failed.Add($"{ret.DocumentNumber}: غير مربوط بفاتورة بيع أصلية."); continue; }
                            await _salesReturns.PostAsync(new SalesReturnDto
                            {
                                Id = ret.Id, RowVersion = ret.RowVersion, Date = ret.DocumentDate,
                                OriginalInvoiceId = ret.OriginalInvoiceId.Value, WarehouseId = ret.WarehouseId,
                                PaymentMethod = ret.PaymentMethod, CashAccountId = ret.CashAccountId,
                                Notes = ret.Description, RefundedAmount = ret.RefundedAmount,
                                Lines = ret.Lines.Select(l => new SalesReturnLineDto { ItemUnitId = l.ItemUnitId, Quantity = l.Quantity }).ToList()
                            }, ct);
                            done++;
                            break;
                        }
                    }
                }
                catch (Exception ex)
                {
                    failed.Add($"#{key.Id}: {ex.GetBaseException().Message}");
                }
            }

            return (done, failed);
        }

        public async Task<JournalEntry?> GetJournalAsync(int journalEntryId, CancellationToken ct = default)
        {
            if (!_perm.Can(DocsScreen, PermissionAction.View) && !_perm.Can(StockScreen, PermissionAction.View))
                throw new ValidationException("ليست لديك صلاحية عرض القيد المالي.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await db.JournalEntries.AsNoTracking()
                .Include(j => j.Lines).ThenInclude(l => l.Account)
                .FirstOrDefaultAsync(j => j.Id == journalEntryId, ct);
        }

        public async Task<List<StockMovementPostingRow>> GetStockMovementsAsync(StockPostingFilter filter, CancellationToken ct = default)
        {
            if (!_perm.Can(StockScreen, PermissionAction.View))
                throw new ValidationException("ليست لديك صلاحية عرض شاشة ترحيل الحركات المخزنية.");

            await using var db = await _factory.CreateDbContextAsync(ct);
            var rows = new List<StockMovementPostingRow>();
            var from = filter.FromDate?.Date;
            var toExcl = filter.ToDate?.Date.AddDays(1);

            bool wantTransfer = (filter.MovementCategory is null or "الكل" or "تحويل مخزني") && (filter.DocumentType is null or DocumentType.StockTransfer);
            bool wantCount = (filter.MovementCategory is null or "الكل" or "جرد مخزني") && (filter.DocumentType is null or DocumentType.InventoryCount);

            if (wantTransfer)
            {
                var q = db.StockTransfers.AsNoTracking()
                    .Include(t => t.FromWarehouse)
                    .Include(t => t.Lines).ThenInclude(l => l.Item)
                    .Include(t => t.Lines).ThenInclude(l => l.ItemUnit).ThenInclude(u => u.Unit)
                    .AsSplitQuery().AsQueryable();
                if (filter.WarehouseId != null && filter.WarehouseId > 0) q = q.Where(t => t.FromWarehouseId == filter.WarehouseId || t.ToWarehouseId == filter.WarehouseId);
                if (from != null) q = q.Where(t => t.TransferDate >= from);
                if (toExcl != null) q = q.Where(t => t.TransferDate < toExcl);
                if (filter.PostedOnly == true) q = q.Where(t => t.Status == DocumentStatus.Posted);
                if (filter.PostedOnly == false) q = q.Where(t => t.Status != DocumentStatus.Posted);

                var transfers = await q.OrderByDescending(t => t.TransferDate).ThenByDescending(t => t.Id).Take(300).ToListAsync(ct);
                foreach (var t in transfers)
                {
                    bool posted = t.Status == DocumentStatus.Posted;
                    foreach (var l in t.Lines)
                        rows.Add(new StockMovementPostingRow
                        {
                            DocumentId = t.Id, DocumentType = DocumentType.StockTransfer, DocumentNumber = t.DocumentNumber,
                            MovementDate = t.TransferDate, WarehouseName = t.FromWarehouse?.Name ?? "-",
                            ItemName = l.Item?.Name ?? "-", Quantity = l.Quantity, UnitName = l.ItemUnit?.Unit?.Name ?? "-",
                            IsPosted = posted, Status = posted ? "مرحلة" : "غير مرحلة", JournalEntryId = t.JournalEntryId
                        });
                }
            }

            if (wantCount)
            {
                var q = db.InventoryCounts.AsNoTracking()
                    .Include(c => c.Warehouse)
                    .Include(c => c.Lines).ThenInclude(l => l.Item)
                    .Include(c => c.Lines).ThenInclude(l => l.ItemUnit).ThenInclude(u => u.Unit)
                    .AsSplitQuery().AsQueryable();
                if (filter.WarehouseId != null && filter.WarehouseId > 0) q = q.Where(c => c.WarehouseId == filter.WarehouseId);
                if (from != null) q = q.Where(c => c.CountDate >= from);
                if (toExcl != null) q = q.Where(c => c.CountDate < toExcl);
                if (filter.PostedOnly == true) q = q.Where(c => c.Status == DocumentStatus.Posted);
                if (filter.PostedOnly == false) q = q.Where(c => c.Status != DocumentStatus.Posted);

                var counts = await q.OrderByDescending(c => c.CountDate).ThenByDescending(c => c.Id).Take(300).ToListAsync(ct);
                foreach (var c in counts)
                {
                    bool posted = c.Status == DocumentStatus.Posted;
                    foreach (var l in c.Lines)
                        rows.Add(new StockMovementPostingRow
                        {
                            DocumentId = c.Id, DocumentType = DocumentType.InventoryCount, DocumentNumber = c.DocumentNumber,
                            MovementDate = c.CountDate, WarehouseName = c.Warehouse?.Name ?? "-",
                            ItemName = l.Item?.Name ?? "-", Quantity = l.Difference, UnitName = l.ItemUnit?.Unit?.Name ?? "-",
                            IsPosted = posted, Status = posted ? "مرحلة" : "غير مرحلة", JournalEntryId = c.JournalEntryId
                        });
                }
            }

            return rows.OrderByDescending(r => r.MovementDate).ThenByDescending(r => r.DocumentId).ToList();
        }

        public async Task<(int Done, List<string> Failed)> PostStockDocumentsAsync(IEnumerable<DocumentPostingKey> items, CancellationToken ct = default)
        {
            if (!_perm.Can(StockScreen, PermissionAction.Post))
                throw new ValidationException("ليست لديك صلاحية ترحيل الحركات المخزنية.");

            int done = 0;
            var failed = new List<string>();

            foreach (var key in items.Distinct())
            {
                try
                {
                    if (key.DocumentType == DocumentType.StockTransfer)
                    {
                        var doc = await _stock.GetTransferAsync(key.Id, ct) ?? throw new ValidationException($"التحويل #{key.Id} غير موجود.");
                        if (doc.Status != DocumentStatus.Draft) { failed.Add($"{doc.DocumentNumber}: مرحل مسبقاً."); continue; }
                        await _stock.SaveTransferAsync(new StockDocDto
                        {
                            Id = doc.Id, RowVersion = doc.RowVersion, Date = doc.Date,
                            WarehouseId = doc.WarehouseId, ToWarehouseId = doc.ToWarehouseId, Notes = doc.Notes,
                            Lines = doc.Lines.Select(l => new StockLineDto { ItemId = l.ItemId, ItemUnitId = l.ItemUnitId, Quantity = l.Quantity, Notes = l.Notes }).ToList()
                        }, post: true, ct);
                        done++;
                    }
                    else if (key.DocumentType == DocumentType.InventoryCount)
                    {
                        var doc = await _stock.GetCountAsync(key.Id, ct) ?? throw new ValidationException($"الجرد #{key.Id} غير موجود.");
                        if (doc.Status != DocumentStatus.Draft) { failed.Add($"{doc.DocumentNumber}: مرحل مسبقاً."); continue; }
                        await _stock.SaveCountAsync(new StockDocDto
                        {
                            Id = doc.Id, RowVersion = doc.RowVersion, Date = doc.Date,
                            WarehouseId = doc.WarehouseId, Notes = doc.Notes,
                            Lines = doc.Lines.Select(l => new StockLineDto { ItemId = l.ItemId, ItemUnitId = l.ItemUnitId, Quantity = l.Quantity, Notes = l.Notes }).ToList()
                        }, post: true, ct);
                        done++;
                    }
                }
                catch (Exception ex)
                {
                    failed.Add($"#{key.Id}: {ex.GetBaseException().Message}");
                }
            }

            return (done, failed);
        }
    }
}
