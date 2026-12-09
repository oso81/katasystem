using System.Text.Json;
using KATA__System_1._0_Data;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace KATASystem_1_0_Data.Services
{
    /// <summary>تحديث الرصيد ومتوسط التكلفة المتحرك المخزَّن في StockBalances.</summary>
    internal static class StockCosting
    {
        /// <summary>وارد: يرفع الكمية ويعيد حساب المتوسط المتحرك. value = القيمة الكلية للوارد بالعملة الأساسية.</summary>
        public static async Task ApplyInAsync(DBContext db, int itemId, int warehouseId, decimal qty, decimal value, CancellationToken ct)
        {
            MoneyMath.EnsureStockQuantity(qty, "الكمية الواردة للمخزون");
            var bal = await db.StockBalances.FirstOrDefaultAsync(b => b.ItemId == itemId && b.WarehouseId == warehouseId, ct);
            if (bal == null)
            {
                bal = new StockBalance { ItemId = itemId, WarehouseId = warehouseId, Quantity = 0, AverageCost = 0 };
                db.StockBalances.Add(bal);
            }
            var newQty = MoneyMath.SafeAddStockQuantity(bal.Quantity, qty, "رصيد المخزون");
            if (qty > 0)
            {
                var have = bal.Quantity > 0 ? bal.Quantity : 0m;
                var total = MoneyMath.SafeAddStockQuantity(have, qty, "إجمالي كمية المخزون");
                if (total > 0)
                {
                    try
                    {
                        var totalValue = have * bal.AverageCost + value;
                        bal.AverageCost = MoneyMath.SafeDividePrice(totalValue, total, "متوسط تكلفة الصنف");
                    }
                    catch (OverflowException)
                    {
                        throw new ValidationException($"قيمة تكلفة المخزون تتجاوز الحد الأقصى المسموح به ({MoneyMath.MaxAmount:N0}).");
                    }
                }
            }
            bal.Quantity = newQty;
        }
    }

    public class StockService : IStockService
    {
        private const string BalScreen = "Warehouse.StockBalance";
        private const string TrScreen = "Warehouse.StockTransfer";
        private const string CtScreen = "Warehouse.InventoryCount";
        private const string LockSql = "DECLARE @r int; EXEC @r = sp_getapplock @Resource = N'KATA_Stock', @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 10000; IF @r < 0 RAISERROR('تعذر الحصول على قفل المخزون، حاول بعد لحظات.', 16, 1);";

        private readonly IDbContextFactory<DBContext> _factory;
        private readonly IPermissionService _perm;
        private readonly IAuditService _audit;
        private readonly ISequenceService _seq;
        private readonly ICurrentUser _user;

        public StockService(IDbContextFactory<DBContext> factory, IPermissionService perm, IAuditService audit, ISequenceService seq, ICurrentUser user)
        { _factory = factory; _perm = perm; _audit = audit; _seq = seq; _user = user; }

        private void Need(string screen, PermissionAction a, string msg)
        { if (!_perm.Can(screen, a)) throw new ValidationException(msg); }

        // ================= بحث وأرصدة =================
        public async Task<StockLookups> GetLookupsAsync(CancellationToken ct = default)
        {
            await using var db = await _factory.CreateDbContextAsync(ct);
            var res = new StockLookups
            {
                Warehouses = await db.Warehouses.AsNoTracking().Where(w => w.IsActive).OrderBy(w => w.Name).ToListAsync(ct),
                Categories = await db.ItemCategories.AsNoTracking().Where(c => c.IsActive).OrderBy(c => c.Name).ToListAsync(ct)
            };
            var items = await db.Items.AsNoTracking().Where(i => i.IsActive).OrderBy(i => i.Name)
                .Select(i => new { i.Id, i.Code, i.Name, Units = i.Units.Select(u => new { u.Id, UnitName = u.Unit.Name, u.ConversionFactor, u.IsDefault }).ToList() }).ToListAsync(ct);
            res.Items = items.Select(i => new StockItemOption
            {
                Id = i.Id, Code = i.Code, Name = i.Name,
                Units = i.Units.OrderByDescending(u => u.IsDefault).ThenBy(u => u.ConversionFactor)
                    .Select(u => new StockUnitOption { ItemUnitId = u.Id, UnitName = u.UnitName, ConversionFactor = u.ConversionFactor, IsDefault = u.IsDefault }).ToList()
            }).ToList();
            res.DefaultWarehouseId = res.Warehouses.FirstOrDefault()?.Id;
            return res;
        }

        public async Task<List<StockBalanceRow>> GetBalancesAsync(int? warehouseId, int? categoryId, int? itemId, CancellationToken ct = default)
        {
            Need(BalScreen, PermissionAction.View, "ليست لديك صلاحية عرض أرصدة المخزون.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var q = db.Items.AsNoTracking().Where(i => i.IsActive);
            if (categoryId != null) q = q.Where(i => i.CategoryId == categoryId);
            if (itemId != null) q = q.Where(i => i.Id == itemId);
            var items = await q.OrderBy(i => i.Name).Select(i => new
            {
                i.Id, i.Code, i.Name, Category = i.Category != null ? i.Category.Name : string.Empty, i.MinQuantity, i.MaxQuantity,
                Units = i.Units.Select(u => new { u.ConversionFactor, u.IsDefault, UnitName = u.Unit.Name }).ToList()
            }).ToListAsync(ct);
            var bq = db.StockBalances.AsNoTracking().AsQueryable();
            if (warehouseId != null) bq = bq.Where(b => b.WarehouseId == warehouseId);
            var bals = await bq.Select(b => new { b.ItemId, b.Quantity, b.AverageCost }).ToListAsync(ct);
            var canCost = _perm.CanViewCost;
            var rows = new List<StockBalanceRow>();
            foreach (var i in items)
            {
                var mine = bals.Where(b => b.ItemId == i.Id).ToList();
                var qty = mine.Sum(b => b.Quantity);
                var pos = mine.Where(b => b.Quantity > 0).ToList();
                var posQty = pos.Sum(b => b.Quantity);
                var avg = posQty > 0 ? MoneyMath.RoundPrice(pos.Sum(b => b.Quantity * b.AverageCost) / posQty) : (mine.FirstOrDefault()?.AverageCost ?? 0m);
                var unit = i.Units.OrderBy(u => u.ConversionFactor != 1m).ThenByDescending(u => u.IsDefault).FirstOrDefault()?.UnitName ?? string.Empty;
                var status = qty <= 0 ? "تحت الحد" : (i.MinQuantity > 0 && qty < i.MinQuantity) ? "تحت الحد" : (i.MaxQuantity > 0 && qty > i.MaxQuantity) ? "زائد" : "متوفر";
                var rowVal = canCost && MoneyMath.TryMultiplyAmount(Math.Max(qty, 0), avg, out var v) ? v : 0m;
                rows.Add(new StockBalanceRow
                {
                    ItemId = i.Id, ItemCode = i.Code, ItemName = i.Name, CategoryName = i.Category, UnitName = unit, Quantity = qty,
                    MinLimit = i.MinQuantity, MaxLimit = i.MaxQuantity, AverageCost = canCost ? avg : 0m,
                    Value = rowVal, Status = status
                });
            }
            return rows;
        }

        public async Task<Dictionary<int, decimal>> GetWarehouseQuantitiesAsync(int warehouseId, CancellationToken ct = default)
        {
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await db.StockBalances.AsNoTracking().Where(b => b.WarehouseId == warehouseId).ToDictionaryAsync(b => b.ItemId, b => b.Quantity, ct);
        }

        // ================= مشترك =================
        private async Task<Dictionary<int, ItemUnit>> LoadUnitsAsync(DBContext db, StockDocDto dto, CancellationToken ct)
        {
            if (dto.Lines.Count == 0) throw new ValidationException("أضف صنفاً واحداً على الأقل.");
            var unitIds = dto.Lines.Select(l => l.ItemUnitId).Distinct().ToList();
            var units = await db.ItemUnits.AsNoTracking().Where(u => unitIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, ct);
            var n = 0;
            foreach (var l in dto.Lines)
            {
                n++;
                if (l.ItemId == 0 || !units.TryGetValue(l.ItemUnitId, out var u) || u.ItemId != l.ItemId) throw new ValidationException($"السطر {n}: اختر الصنف والوحدة.");
                if (l.Quantity < 0) throw new ValidationException($"السطر {n}: الكمية لا تكون سالبة.");
                MoneyMath.EnsureQuantity(l.Quantity, $"السطر {n} - الكمية");
                if (u.ConversionFactor <= 0) throw new ValidationException($"السطر {n}: معامل تحويل الوحدة غير صالح.");
                _ = MoneyMath.SafeBaseQuantity(l.Quantity, u.ConversionFactor, $"السطر {n} - الكمية الأساسية");
                if (l.Notes != null && l.Notes.Length > 200) throw new ValidationException($"السطر {n}: الملاحظة أطول من 200 خانة.");
            }
            return units;
        }

        private static async Task<Dictionary<int, decimal>> CostsAsync(DBContext db, int warehouseId, IReadOnlyCollection<int> itemIds, CancellationToken ct)
        {
            var res = await db.StockBalances.AsNoTracking().Where(b => b.WarehouseId == warehouseId && itemIds.Contains(b.ItemId) && b.AverageCost > 0)
                .ToDictionaryAsync(b => b.ItemId, b => b.AverageCost, ct);
            var missing = itemIds.Where(id => !res.ContainsKey(id)).ToList();
            if (missing.Count > 0)
            {
                var legacy = await SalesService.AverageCostsAsync(db, missing, ct);
                foreach (var kv in legacy) res[kv.Key] = kv.Value;
            }
            return res;
        }

        // ================= التحويل =================
        public Task<string> PeekTransferNumberAsync(CancellationToken ct = default) => _seq.PeekNextNumberAsync(DocumentType.StockTransfer, ct);
        public async Task<List<int>> GetTransferIdsAsync(CancellationToken ct = default)
        { await using var db = await _factory.CreateDbContextAsync(ct); return await db.StockTransfers.AsNoTracking().OrderBy(x => x.Id).Select(x => x.Id).ToListAsync(ct); }

        private static StockDocView ToView(StockTransfer t) => new()
        {
            Id = t.Id, RowVersion = t.RowVersion, DocumentNumber = t.DocumentNumber, Date = t.TransferDate, WarehouseId = t.FromWarehouseId, ToWarehouseId = t.ToWarehouseId,
            Notes = t.Notes, Status = t.Status, JournalEntryId = t.JournalEntryId,
            Lines = t.Lines.OrderBy(l => l.Id).Select(l => new StockDocLine { ItemId = l.ItemId, ItemUnitId = l.ItemUnitId, Quantity = l.Quantity, Notes = l.Notes }).ToList()
        };

        public async Task<StockDocView?> GetTransferAsync(int id, CancellationToken ct = default)
        {
            Need(TrScreen, PermissionAction.View, "ليست لديك صلاحية عرض التحويلات.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var t = await db.StockTransfers.AsNoTracking().Include(x => x.Lines).FirstOrDefaultAsync(x => x.Id == id, ct);
            return t == null ? null : ToView(t);
        }

        public async Task<StockDocView?> FindTransferAsync(string number, CancellationToken ct = default)
        {
            Need(TrScreen, PermissionAction.View, "ليست لديك صلاحية عرض التحويلات.");
            number = (number ?? string.Empty).Trim();
            await using var db = await _factory.CreateDbContextAsync(ct);
            var t = await db.StockTransfers.AsNoTracking().Include(x => x.Lines).FirstOrDefaultAsync(x => x.DocumentNumber == number, ct);
            return t == null ? null : ToView(t);
        }

        public async Task<StockSaveResult> SaveTransferAsync(StockDocDto dto, bool post, CancellationToken ct = default)
        {
            Need(TrScreen, dto.Id == 0 ? PermissionAction.Add : PermissionAction.Edit, "ليست لديك صلاحية حفظ التحويلات.");
            if (post) Need(TrScreen, PermissionAction.Post, "ليست لديك صلاحية اعتماد التحويلات.");
            if (dto.Date.Date > DateTime.Today) throw new ValidationException("لا يمكن أن يكون تاريخ التحويل في المستقبل.");
            if (dto.WarehouseId == 0 || dto.ToWarehouseId == 0) throw new ValidationException("اختر المخزن المصدر والمخزن الهدف.");
            if (dto.WarehouseId == dto.ToWarehouseId) throw new ValidationException("المخزن المصدر والهدف يجب أن يختلفا.");
            var notes = (dto.Notes ?? string.Empty).Trim();
            if (notes.Length > 500) throw new ValidationException("الملاحظة أطول من 500 خانة.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var units = await LoadUnitsAsync(db, dto, ct);
            if (dto.Lines.Any(l => l.Quantity <= 0)) throw new ValidationException("كمية كل سطر يجب أن تكون أكبر من صفر.");
            var whs = await db.Warehouses.AsNoTracking().Where(w => w.Id == dto.WarehouseId || w.Id == dto.ToWarehouseId).ToListAsync(ct);
            if (whs.Count != 2 || whs.Any(w => !w.IsActive)) throw new ValidationException("أحد المخزنين غير موجود أو موقوف.");
            var strategy = db.Database.CreateExecutionStrategy();
            try
            {
                return await strategy.ExecuteAsync(async () =>
                {
                    db.ChangeTracker.Clear();
                    await using var tx = await db.Database.BeginTransactionAsync(ct);
                    await db.Database.ExecuteSqlRawAsync(LockSql, ct);
                    StockTransfer t;
                    if (dto.Id == 0)
                    {
                        t = new StockTransfer { DocumentNumber = await _seq.NextNumberAsync(DocumentType.StockTransfer, ct), CreatedByUserId = _user.Id };
                        db.StockTransfers.Add(t);
                    }
                    else
                    {
                        t = await db.StockTransfers.Include(x => x.Lines).FirstOrDefaultAsync(x => x.Id == dto.Id, ct) ?? throw new ValidationException("التحويل غير موجود.");
                        if (t.Status != DocumentStatus.Draft) throw new ValidationException("التحويل المعتمد لا يُعدَّل.");
                        if (dto.RowVersion != null) db.Entry(t).Property(x => x.RowVersion).OriginalValue = dto.RowVersion;
                        db.StockTransferLines.RemoveRange(t.Lines); t.Lines.Clear();
                    }
                    t.TransferDate = dto.Date.Date; t.FromWarehouseId = dto.WarehouseId; t.ToWarehouseId = dto.ToWarehouseId; t.Notes = notes.Length == 0 ? null : notes;
                    foreach (var l in dto.Lines)
                    {
                        var u = units[l.ItemUnitId];
                        var qty = MoneyMath.RoundPrice(l.Quantity);
                        var netQty = MoneyMath.SafeBaseQuantity(qty, u.ConversionFactor, "الكمية الأساسية");
                        t.Lines.Add(new StockTransferLine { ItemId = l.ItemId, ItemUnitId = l.ItemUnitId, Quantity = qty, ConversionFactor = u.ConversionFactor,
                            NetQuantity = netQty, Notes = string.IsNullOrWhiteSpace(l.Notes) ? null : l.Notes.Trim() });
                    }
                    await db.SaveChangesAsync(ct);

                    if (post)
                    {
                        var groups = t.Lines.GroupBy(l => l.ItemId).Select(g =>
                        {
                            decimal sum = 0m;
                            foreach (var x in g) sum = MoneyMath.SafeAddStockQuantity(sum, x.NetQuantity, "إجمالي الكمية المحوّلة");
                            return new { ItemId = g.Key, Qty = sum };
                        }).ToList();
                        var costs = await CostsAsync(db, t.FromWarehouseId, groups.Select(g => g.ItemId).ToList(), ct);
                        var names = await db.Items.AsNoTracking().Where(i => groups.Select(g => g.ItemId).Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Name, ct);
                        foreach (var g in groups)
                        {
                            var src = await db.StockBalances.FirstOrDefaultAsync(b => b.ItemId == g.ItemId && b.WarehouseId == t.FromWarehouseId, ct);
                            if (src == null || src.Quantity < g.Qty)
                                throw new ValidationException($"رصيد الصنف {names[g.ItemId]} في المخزن المصدر ({(src?.Quantity ?? 0m):0.###}) لا يكفي لتحويل {g.Qty:0.###}.");
                            var cost = costs.TryGetValue(g.ItemId, out var c) ? c : 0m;
                            src.Quantity = MoneyMath.SafeAddStockQuantity(src.Quantity, -g.Qty, "رصيد المخزن المصدر");
                            var transferVal = MoneyMath.SafeMultiplyAmount(g.Qty, cost, "قيمة التحويل المخزني");
                            await StockCosting.ApplyInAsync(db, g.ItemId, t.ToWarehouseId, g.Qty, transferVal, ct);
                            db.StockMovements.Add(new StockMovement { ItemId = g.ItemId, WarehouseId = t.FromWarehouseId, MovementType = StockMovementType.TransferOut, Quantity = g.Qty, UnitCost = cost,
                                DocumentType = DocumentType.StockTransfer, DocumentId = t.Id, DocumentNumber = t.DocumentNumber, MovementDate = t.TransferDate });
                            db.StockMovements.Add(new StockMovement { ItemId = g.ItemId, WarehouseId = t.ToWarehouseId, MovementType = StockMovementType.TransferIn, Quantity = g.Qty, UnitCost = cost,
                                DocumentType = DocumentType.StockTransfer, DocumentId = t.Id, DocumentNumber = t.DocumentNumber, MovementDate = t.TransferDate });
                        }
                        t.Status = DocumentStatus.Posted;
                        await db.SaveChangesAsync(ct);
                    }
                    await _audit.LogAsync(post ? AuditAction.Post : (dto.Id == 0 ? AuditAction.Create : AuditAction.Update), TrScreen, nameof(StockTransfer), t.Id.ToString(), null,
                        JsonSerializer.Serialize(new { t.DocumentNumber, t.FromWarehouseId, t.ToWarehouseId, Lines = t.Lines.Count, t.Status }));
                    await tx.CommitAsync(ct);
                    DataChangeHub.Publish(null);
                    return new StockSaveResult { Id = t.Id, DocumentNumber = t.DocumentNumber, Status = t.Status };
                });
            }
            catch (DbUpdateConcurrencyException) { throw new ValidationException("تغيّر هذا التحويل من مستخدم آخر. أعد فتحه وحاول من جديد."); }
            catch (OverflowException) { throw new ValidationException($"القيم المدخلة تتجاوز الحد الأقصى المسموح به ({MoneyMath.MaxAmount:N0})."); }
        }

        public async Task DeleteTransferDraftAsync(int id, CancellationToken ct = default)
        {
            Need(TrScreen, PermissionAction.Delete, "ليست لديك صلاحية حذف التحويلات.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var t = await db.StockTransfers.Include(x => x.Lines).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new ValidationException("التحويل غير موجود.");
            if (t.Status != DocumentStatus.Draft) throw new ValidationException("لا يمكن حذف تحويل معتمد.");
            var number = t.DocumentNumber;
            db.StockTransferLines.RemoveRange(t.Lines); db.StockTransfers.Remove(t);
            await db.SaveChangesAsync(ct);
            await _audit.LogAsync(AuditAction.Delete, TrScreen, nameof(StockTransfer), id.ToString(), notes: number, force: true);
            DataChangeHub.Publish(null);
        }

        // ================= الجرد =================
        public Task<string> PeekCountNumberAsync(CancellationToken ct = default) => _seq.PeekNextNumberAsync(DocumentType.InventoryCount, ct);
        public async Task<List<int>> GetCountIdsAsync(CancellationToken ct = default)
        { await using var db = await _factory.CreateDbContextAsync(ct); return await db.InventoryCounts.AsNoTracking().OrderBy(x => x.Id).Select(x => x.Id).ToListAsync(ct); }

        private static StockDocView ToView(InventoryCount c, Dictionary<int, decimal> factors) => new()
        {
            Id = c.Id, RowVersion = c.RowVersion, DocumentNumber = c.DocumentNumber, Date = c.CountDate, WarehouseId = c.WarehouseId, Notes = c.Notes,
            Status = c.Status, JournalEntryId = c.JournalEntryId,
            Lines = c.Lines.OrderBy(l => l.Id).Select(l =>
            {
                var f = factors.TryGetValue(l.ItemUnitId, out var ff) && ff > 0 ? ff : 1m;
                return new StockDocLine { ItemId = l.ItemId, ItemUnitId = l.ItemUnitId, Quantity = l.ActualQuantity / f, SystemQuantity = l.SystemQuantity / f, Notes = l.Notes };
            }).ToList()
        };

        public async Task<StockDocView?> GetCountAsync(int id, CancellationToken ct = default)
        {
            Need(CtScreen, PermissionAction.View, "ليست لديك صلاحية عرض الجرد.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var c = await db.InventoryCounts.AsNoTracking().Include(x => x.Lines).FirstOrDefaultAsync(x => x.Id == id, ct);
            if (c == null) return null;
            var ids = c.Lines.Select(l => l.ItemUnitId).ToList();
            var f = await db.ItemUnits.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.ConversionFactor, ct);
            return ToView(c, f);
        }

        public async Task<StockDocView?> FindCountAsync(string number, CancellationToken ct = default)
        {
            Need(CtScreen, PermissionAction.View, "ليست لديك صلاحية عرض الجرد.");
            number = (number ?? string.Empty).Trim();
            await using var db = await _factory.CreateDbContextAsync(ct);
            var id = await db.InventoryCounts.AsNoTracking().Where(x => x.DocumentNumber == number).Select(x => (int?)x.Id).FirstOrDefaultAsync(ct);
            return id == null ? null : await GetCountAsync(id.Value, ct);
        }

        public async Task<StockSaveResult> SaveCountAsync(StockDocDto dto, bool post, CancellationToken ct = default)
        {
            Need(CtScreen, dto.Id == 0 ? PermissionAction.Add : PermissionAction.Edit, "ليست لديك صلاحية حفظ الجرد.");
            if (post) Need(CtScreen, PermissionAction.Post, "ليست لديك صلاحية اعتماد الجرد.");
            if (dto.Date.Date > DateTime.Today) throw new ValidationException("لا يمكن أن يكون تاريخ الجرد في المستقبل.");
            if (dto.WarehouseId == 0) throw new ValidationException("اختر المخزن.");
            var notes = (dto.Notes ?? string.Empty).Trim();
            if (notes.Length > 500) throw new ValidationException("الملاحظة أطول من 500 خانة.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var units = await LoadUnitsAsync(db, dto, ct);
            if (dto.Lines.GroupBy(l => l.ItemId).Any(g => g.Count() > 1)) throw new ValidationException("الصنف نفسه مكرر في الجرد. اجمع كميته في سطر واحد.");
            var wh = await db.Warehouses.AsNoTracking().FirstOrDefaultAsync(w => w.Id == dto.WarehouseId, ct);
            if (wh == null || !wh.IsActive) throw new ValidationException("المخزن غير موجود أو موقوف.");
            string? jeNumber = post ? await _seq.NextNumberAsync(DocumentType.JournalEntry, ct) : null;
            var warnings = new List<string>();
            var strategy = db.Database.CreateExecutionStrategy();
            try
            {
                return await strategy.ExecuteAsync(async () =>
                {
                    db.ChangeTracker.Clear(); warnings.Clear();
                    await using var tx = await db.Database.BeginTransactionAsync(ct);
                    await db.Database.ExecuteSqlRawAsync(LockSql, ct);
                    InventoryCount c;
                    if (dto.Id == 0)
                    {
                        c = new InventoryCount { DocumentNumber = await _seq.NextNumberAsync(DocumentType.InventoryCount, ct), CreatedByUserId = _user.Id };
                        db.InventoryCounts.Add(c);
                    }
                    else
                    {
                        c = await db.InventoryCounts.Include(x => x.Lines).FirstOrDefaultAsync(x => x.Id == dto.Id, ct) ?? throw new ValidationException("الجرد غير موجود.");
                        if (c.Status != DocumentStatus.Draft) throw new ValidationException("الجرد المعتمد لا يُعدَّل.");
                        if (dto.RowVersion != null) db.Entry(c).Property(x => x.RowVersion).OriginalValue = dto.RowVersion;
                        db.InventoryCountLines.RemoveRange(c.Lines); c.Lines.Clear();
                    }
                    var itemIds = dto.Lines.Select(l => l.ItemId).ToList();
                    var sys = await db.StockBalances.AsNoTracking().Where(b => b.WarehouseId == dto.WarehouseId && itemIds.Contains(b.ItemId)).ToDictionaryAsync(b => b.ItemId, b => b.Quantity, ct);
                    c.CountDate = dto.Date.Date; c.WarehouseId = dto.WarehouseId; c.Notes = notes.Length == 0 ? null : notes;
                    foreach (var l in dto.Lines)
                    {
                        var f = units[l.ItemUnitId].ConversionFactor;
                        var s = sys.TryGetValue(l.ItemId, out var q) ? q : 0m;
                        var actual = MoneyMath.SafeBaseQuantity(MoneyMath.RoundPrice(l.Quantity), f, "الكمية الفعلية");
                        var diff = MoneyMath.SafeAddStockQuantity(actual, -s, "فرق الجرد");
                        c.Lines.Add(new InventoryCountLine { ItemId = l.ItemId, ItemUnitId = l.ItemUnitId, SystemQuantity = s, ActualQuantity = actual, Difference = diff,
                            Notes = string.IsNullOrWhiteSpace(l.Notes) ? null : l.Notes.Trim() });
                    }
                    await db.SaveChangesAsync(ct);

                    if (post)
                    {
                        var diffs = c.Lines.Where(l => l.Difference != 0).ToList();
                        var costs = await CostsAsync(db, c.WarehouseId, diffs.Select(l => l.ItemId).ToList(), ct);
                        var names = await db.Items.AsNoTracking().Where(i => itemIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id, i => i.Name, ct);
                        decimal net = 0m;
                        foreach (var l in diffs)
                        {
                            var cost = costs.TryGetValue(l.ItemId, out var cc) ? cc : 0m;
                            if (cost == 0m) warnings.Add($"الصنف {names[l.ItemId]} بلا تكلفة مسجلة، لم تُحتسب قيمة فرقه في القيد.");
                            var diffVal = MoneyMath.SafeMultiplyAmount(l.Difference, cost, "قيمة فرق الجرد");
                            if (l.Difference > 0) await StockCosting.ApplyInAsync(db, l.ItemId, c.WarehouseId, l.Difference, diffVal, ct);
                            else
                            {
                                var b = await db.StockBalances.FirstAsync(x => x.ItemId == l.ItemId && x.WarehouseId == c.WarehouseId, ct);
                                b.Quantity = MoneyMath.SafeAddStockQuantity(b.Quantity, l.Difference, "رصيد المخزون");
                            }
                            db.StockMovements.Add(new StockMovement { ItemId = l.ItemId, WarehouseId = c.WarehouseId, MovementType = StockMovementType.CountAdjustment, Quantity = l.Difference, UnitCost = cost,
                                DocumentType = DocumentType.InventoryCount, DocumentId = c.Id, DocumentNumber = c.DocumentNumber, MovementDate = c.CountDate });
                            net = MoneyMath.SafeAddAmount(net, diffVal, "إجمالي تسوية الجرد");
                        }
                        if (net != 0m)
                        {
                            var st = await db.AccountingSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Id == 1, ct);
                            var invId = st?.InventoryAccountId ?? throw new ValidationException("حساب المخزون غير مضبوط في إعدادات الحسابات.");
                            var adjId = st.InventoryAdjustmentAccountId ?? throw new ValidationException("حساب تسوية المخزون (فروقات الجرد) غير مضبوط في إعدادات الحسابات.");
                            var cur = await db.Currencies.AsNoTracking().FirstOrDefaultAsync(x => x.IsBase, ct) ?? throw new ValidationException("العملة الأساسية غير محددة.");
                            var amt = Math.Abs(net);
                            JournalEntryLine L(int acc, bool debit) => new()
                            {
                                AccountId = acc, CurrencyId = cur.Id, ExchangeRate = 1m,
                                DebitLocal = debit ? amt : 0, DebitForeign = debit ? amt : 0, CreditLocal = debit ? 0 : amt, CreditForeign = debit ? 0 : amt,
                                Description = net > 0 ? "زيادة جرد" : "عجز جرد"
                            };
                            await PeriodGuard.EnsureOpenAsync(db, c.CountDate, ct);
                        var je = new JournalEntry
                            {
                                DocumentNumber = jeNumber!, EntryDate = c.CountDate, DocumentType = DocumentType.InventoryCount, SourceDocumentId = c.Id, ReferenceNumber = c.DocumentNumber,
                                Description = $"تسوية جرد رقم {c.DocumentNumber} - {wh.Name}", IsPosted = true, CreatedByUserId = _user.Id, CreatedAt = DateTime.Now,
                                TotalDebit = amt, TotalCredit = amt
                            };
                            je.Lines.Add(L(invId, net > 0)); je.Lines.Add(L(adjId, net < 0));
                            db.JournalEntries.Add(je);
                            await db.SaveChangesAsync(ct);
                            c.JournalEntryId = je.Id;
                        }
                        c.Status = DocumentStatus.Posted;
                        await db.SaveChangesAsync(ct);
                    }
                    await _audit.LogAsync(post ? AuditAction.Post : (dto.Id == 0 ? AuditAction.Create : AuditAction.Update), CtScreen, nameof(InventoryCount), c.Id.ToString(), null,
                        JsonSerializer.Serialize(new { c.DocumentNumber, c.WarehouseId, Lines = c.Lines.Count, c.Status }));
                    await tx.CommitAsync(ct);
                    DataChangeHub.Publish(null);
                    return new StockSaveResult { Id = c.Id, DocumentNumber = c.DocumentNumber, Status = c.Status, Warnings = warnings.ToList() };
                });
            }
            catch (DbUpdateConcurrencyException) { throw new ValidationException("تغيّر هذا الجرد من مستخدم آخر. أعد فتحه وحاول من جديد."); }
            catch (OverflowException) { throw new ValidationException($"القيم المدخلة تتجاوز الحد الأقصى المسموح به ({MoneyMath.MaxAmount:N0})."); }
        }

        public async Task DeleteCountDraftAsync(int id, CancellationToken ct = default)
        {
            Need(CtScreen, PermissionAction.Delete, "ليست لديك صلاحية حذف الجرد.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var c = await db.InventoryCounts.Include(x => x.Lines).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new ValidationException("الجرد غير موجود.");
            if (c.Status != DocumentStatus.Draft) throw new ValidationException("لا يمكن حذف جرد معتمد.");
            var number = c.DocumentNumber;
            db.InventoryCountLines.RemoveRange(c.Lines); db.InventoryCounts.Remove(c);
            await db.SaveChangesAsync(ct);
            await _audit.LogAsync(AuditAction.Delete, CtScreen, nameof(InventoryCount), id.ToString(), notes: number, force: true);
            DataChangeHub.Publish(null);
        }

        public async Task<JournalEntry?> GetCountJournalAsync(int id, CancellationToken ct = default)
        {
            Need(CtScreen, PermissionAction.View, "ليست لديك صلاحية عرض الجرد.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var jid = await db.InventoryCounts.AsNoTracking().Where(x => x.Id == id).Select(x => x.JournalEntryId).FirstOrDefaultAsync(ct);
            if (jid == null) return null;
            return await db.JournalEntries.AsNoTracking().Include(j => j.Lines).ThenInclude(l => l.Account).FirstOrDefaultAsync(j => j.Id == jid, ct);
        }
    }
}
