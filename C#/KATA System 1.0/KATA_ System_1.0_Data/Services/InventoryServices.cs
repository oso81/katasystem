using System.Numerics;
using System.Text.Json;
using KATA__System_1._0_Data;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace KATASystem_1_0_Data.Services
{
    /// <summary>فحص ديناميكي مشترك: أي جدول يشير للسجل بمفتاح أجنبي يمنع حذفه، بأسماء عربية مقروءة</summary>
    internal static class DeleteGuard
    {
        internal static string Label(string? table) => table switch
        {
            "Items" => "الأصناف",
            "ItemUnits" => "وحدات الأصناف",
            "ItemBarcodes" => "الباركود",
            "ItemCategories" => "التصنيفات",
            "StockBalances" => "أرصدة المخزون",
            "StockMovements" => "حركات المخزون",
            "StockTransfers" => "التحويلات المخزنية",
            "InventoryCountLines" => "سطور الجرد",
            "AccountingSettings" => "إعدادات الحسابات الافتراضية",
            "Customers" => "سجلات العملاء",
            "suppliers" => "سجلات الموردين",
            "JournalEntryLines" => "قيود اليومية",
            _ => $"سجلات أخرى ({table})"
        };

        /// <summary>يرمي ValidationException إذا كان أي جدول آخر يشير للسجل. skip = جداول فُحصت يدوياً</summary>
        internal static async Task ThrowIfReferencedAsync(DBContext db, Type clrType, int id, string message, CancellationToken ct, params Type[] skip)
        {
            var entityType = db.Model.FindEntityType(clrType)!;
            foreach (var fk in entityType.GetReferencingForeignKeys())
            {
                if (fk.DeclaringEntityType.ClrType == clrType) continue;      // مرجع ذاتي (الأب) يُفحص يدوياً
                if (skip.Contains(fk.DeclaringEntityType.ClrType)) continue;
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
                if (used > 0) throw new ValidationException(string.Format(message, Label(table)));
            }
        }
    }

    public class WarehouseService : IWarehouseService
    {
        private const string Screen = "Warehouse.Warehouses";
        private readonly IDbContextFactory<DBContext> _factory;
        private readonly IPermissionService _perm;
        private readonly IAuditService _audit;

        public WarehouseService(IDbContextFactory<DBContext> factory, IPermissionService perm, IAuditService audit)
        { _factory = factory; _perm = perm; _audit = audit; }

        private void Require(PermissionAction a)
        {
            if (!_perm.Can(Screen, a)) throw new ValidationException("ليست لديك صلاحية لتنفيذ هذه العملية على المستودعات.");
        }

        public async Task<List<Warehouse>> GetAllAsync(CancellationToken ct = default)
        {
            // تُستخدم القائمة أيضاً في كومبو بطاقة الصنف، لذا تكفي صلاحية أي من الشاشتين
            if (!_perm.Can(Screen, PermissionAction.View) && !_perm.Can("Warehouse.ItemCard", PermissionAction.View))
                throw new ValidationException("ليست لديك صلاحية عرض المستودعات.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await db.Warehouses.AsNoTracking().OrderBy(w => w.Code).ToListAsync(ct);
        }

        public async Task<int> SaveAsync(Warehouse input, CancellationToken ct = default)
        {
            Require(input.Id == 0 ? PermissionAction.Add : PermissionAction.Edit);
            var code = (input.Code ?? string.Empty).Trim();
            var name = (input.Name ?? string.Empty).Trim();
            if (code.Length == 0) throw new ValidationException("كود المستودع مطلوب.");
            if (code.Length > 20) throw new ValidationException("كود المستودع لا يزيد عن 20 خانة.");
            if (name.Length == 0) throw new ValidationException("اسم المستودع مطلوب.");
            if (name.Length > 150) throw new ValidationException("اسم المستودع لا يزيد عن 150 خانة.");

            await using var db = await _factory.CreateDbContextAsync(ct);
            var strategy = db.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                db.ChangeTracker.Clear();
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                await db.Database.ExecuteSqlRawAsync("DECLARE @r int; EXEC @r = sp_getapplock @Resource = N'KATA_Warehouses', @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 10000; IF @r < 0 THROW 50003, N'تعذر الحصول على قفل المستودعات، أعد المحاولة.', 1;", ct);

                if (await db.Warehouses.AnyAsync(w => w.Code == code && w.Id != input.Id, ct))
                    throw new ValidationException("كود المستودع مستخدم من قبل.");

                Warehouse entity;
                string? old = null;
                if (input.Id == 0) { entity = new Warehouse(); db.Warehouses.Add(entity); }
                else
                {
                    entity = await db.Warehouses.FirstOrDefaultAsync(w => w.Id == input.Id, ct) ?? throw new ValidationException("المستودع غير موجود.");
                    old = JsonSerializer.Serialize(new { entity.Code, entity.Name, entity.IsDefault, entity.IsActive });
                    // لا يبقى النظام بلا مستودع افتراضي: إلغاء الافتراضية يتطلب تعيين غيره أولاً
                    if (entity.IsDefault && !input.IsDefault)
                        throw new ValidationException("هذا هو المستودع الافتراضي. عيّن مستودعاً آخر افتراضياً قبل إلغاء افتراضيته.");
                }

                entity.Code = code;
                entity.Name = name;
                entity.Phone = input.Phone;
                entity.Location = input.Location;
                entity.ManagerName = input.ManagerName;
                entity.Notes = input.Notes;
                entity.IsDefault = input.IsDefault;
                entity.IsActive = input.IsActive;

                // مستودع افتراضي واحد فقط: تعيين هذا يلغي افتراضية الباقي
                if (entity.IsDefault)
                    foreach (var w in await db.Warehouses.Where(w => w.Id != entity.Id && w.IsDefault).ToListAsync(ct)) w.IsDefault = false;

                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                DataChangeHub.Publish(null);   // بعد تثبيت المعاملة فعلياً
                await _audit.LogAsync(input.Id == 0 ? AuditAction.Create : AuditAction.Update, Screen, nameof(Warehouse), entity.Id.ToString(), old,
                    JsonSerializer.Serialize(new { entity.Code, entity.Name, entity.IsDefault, entity.IsActive }));
                return entity.Id;
            });
        }

        public async Task DeleteAsync(int id, CancellationToken ct = default)
        {
            Require(PermissionAction.Delete);
            await using var db = await _factory.CreateDbContextAsync(ct);
            var wh = await db.Warehouses.FirstOrDefaultAsync(w => w.Id == id, ct) ?? throw new ValidationException("المستودع غير موجود.");
            if (wh.IsDefault) throw new ValidationException("المستودع الافتراضي لا يُحذف. عيّن مستودعاً آخر افتراضياً أولاً.");
            if (await db.StockMovements.AnyAsync(m => m.WarehouseId == id, ct))
                throw new ValidationException("للمستودع حركات مخزون ولا يمكن حذفه. يمكنك إيقافه.");
            if (await db.StockBalances.AnyAsync(b => b.WarehouseId == id && b.Quantity != 0, ct))
                throw new ValidationException("للمستودع أرصدة أصناف ولا يمكن حذفه. يمكنك إيقافه.");
            await DeleteGuard.ThrowIfReferencedAsync(db, typeof(Warehouse), id, "المستودع مستخدم في {0} ولا يمكن حذفه. يمكنك إيقافه.", ct);
            db.Warehouses.Remove(wh);
            await db.SaveChangesAsync(ct);
            await _audit.LogAsync(AuditAction.Delete, Screen, nameof(Warehouse), id.ToString(), notes: $"{wh.Code} {wh.Name}", force: true);
        }
    }

    public class ItemCategoryService : IItemCategoryService
    {
        private const string Screen = "Warehouse.ItemCard";
        private readonly IDbContextFactory<DBContext> _factory;
        private readonly IPermissionService _perm;
        private readonly IAuditService _audit;

        public ItemCategoryService(IDbContextFactory<DBContext> factory, IPermissionService perm, IAuditService audit)
        { _factory = factory; _perm = perm; _audit = audit; }

        public async Task<List<ItemCategory>> GetAllAsync(CancellationToken ct = default)
        {
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await db.ItemCategories.AsNoTracking().OrderBy(c => c.Name).ToListAsync(ct);
        }

        public async Task<int> AddAsync(string name, int? parentId, CancellationToken ct = default)
        {
            if (!_perm.Can(Screen, PermissionAction.Add)) throw new ValidationException("ليست لديك صلاحية إضافة تصنيفات.");
            name = (name ?? string.Empty).Trim();
            if (name.Length == 0) throw new ValidationException("اسم التصنيف مطلوب.");
            if (name.Length > 150) throw new ValidationException("اسم التصنيف لا يزيد عن 150 خانة.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            if (await db.ItemCategories.AnyAsync(c => c.Name == name, ct)) throw new ValidationException("اسم التصنيف موجود من قبل.");
            if (parentId != null && !await db.ItemCategories.AnyAsync(c => c.Id == parentId, ct)) throw new ValidationException("التصنيف الأب غير موجود.");
            var cat = new ItemCategory { Name = name, ParentId = parentId, IsActive = true };
            db.ItemCategories.Add(cat);
            await db.SaveChangesAsync(ct);
            await _audit.LogAsync(AuditAction.Create, Screen, nameof(ItemCategory), cat.Id.ToString(), null, JsonSerializer.Serialize(new { cat.Name, cat.ParentId }));
            return cat.Id;
        }

        public async Task RenameAsync(int id, string name, int? parentId, CancellationToken ct = default)
        {
            if (!_perm.Can(Screen, PermissionAction.Edit)) throw new ValidationException("ليست لديك صلاحية تعديل التصنيفات.");
            name = (name ?? string.Empty).Trim();
            if (name.Length == 0) throw new ValidationException("اسم التصنيف مطلوب.");
            if (name.Length > 150) throw new ValidationException("اسم التصنيف لا يزيد عن 150 خانة.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var cat = await db.ItemCategories.FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw new ValidationException("التصنيف غير موجود.");
            if (await db.ItemCategories.AnyAsync(c => c.Name == name && c.Id != id, ct)) throw new ValidationException("اسم التصنيف موجود من قبل.");
            if (parentId != null)
            {
                if (parentId == id) throw new ValidationException("لا يمكن أن يكون التصنيف أباً لنفسه.");
                var all = await db.ItemCategories.AsNoTracking().Select(c => new { c.Id, c.ParentId }).ToListAsync(ct);
                if (!all.Any(c => c.Id == parentId)) throw new ValidationException("التصنيف الأب غير موجود.");
                var cur = parentId; int guard = 0;
                while (cur != null && guard++ < 1000) { if (cur == id) throw new ValidationException("لا يمكن نقل التصنيف تحت أحد فروعه."); cur = all.FirstOrDefault(c => c.Id == cur)?.ParentId; }
            }
            var old = JsonSerializer.Serialize(new { cat.Name, cat.ParentId });
            cat.Name = name; cat.ParentId = parentId;
            await db.SaveChangesAsync(ct);
            await _audit.LogAsync(AuditAction.Update, Screen, nameof(ItemCategory), id.ToString(), old, JsonSerializer.Serialize(new { cat.Name, cat.ParentId }));
        }

        public async Task DeleteAsync(int id, CancellationToken ct = default)
        {
            if (!_perm.Can(Screen, PermissionAction.Delete)) throw new ValidationException("ليست لديك صلاحية حذف التصنيفات.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var cat = await db.ItemCategories.FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw new ValidationException("التصنيف غير موجود.");
            if (await db.ItemCategories.AnyAsync(c => c.ParentId == id, ct)) throw new ValidationException("التصنيف له تصنيفات فرعية. احذفها أولاً.");
            await DeleteGuard.ThrowIfReferencedAsync(db, typeof(ItemCategory), id, "التصنيف مستخدم في {0} ولا يمكن حذفه.", ct);
            db.ItemCategories.Remove(cat);
            await db.SaveChangesAsync(ct);
            await _audit.LogAsync(AuditAction.Delete, Screen, nameof(ItemCategory), id.ToString(), notes: cat.Name, force: true);
        }
    }

    public class UnitService : IUnitService
    {
        private const string Screen = "Warehouse.ItemCard";
        private readonly IDbContextFactory<DBContext> _factory;
        private readonly IPermissionService _perm;
        private readonly IAuditService _audit;

        public UnitService(IDbContextFactory<DBContext> factory, IPermissionService perm, IAuditService audit)
        { _factory = factory; _perm = perm; _audit = audit; }

        public async Task<List<Unit>> GetAllAsync(CancellationToken ct = default)
        {
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await db.Units.AsNoTracking().OrderBy(u => u.Name).ToListAsync(ct);
        }

        public async Task<int> AddAsync(string name, CancellationToken ct = default)
        {
            if (!_perm.Can(Screen, PermissionAction.Add)) throw new ValidationException("ليست لديك صلاحية إضافة وحدات.");
            name = (name ?? string.Empty).Trim();
            if (name.Length == 0) throw new ValidationException("اسم الوحدة مطلوب.");
            if (name.Length > 50) throw new ValidationException("اسم الوحدة لا يزيد عن 50 خانة.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            if (await db.Units.AnyAsync(u => u.Name == name, ct)) throw new ValidationException("اسم الوحدة موجود من قبل.");
            var unit = new Unit { Name = name, IsActive = true };
            db.Units.Add(unit);
            await db.SaveChangesAsync(ct);
            await _audit.LogAsync(AuditAction.Create, Screen, nameof(Unit), unit.Id.ToString(), null, JsonSerializer.Serialize(new { unit.Name }));
            return unit.Id;
        }

        public async Task RenameAsync(int id, string name, CancellationToken ct = default)
        {
            if (!_perm.Can(Screen, PermissionAction.Edit)) throw new ValidationException("ليست لديك صلاحية تعديل الوحدات.");
            name = (name ?? string.Empty).Trim();
            if (name.Length == 0) throw new ValidationException("اسم الوحدة مطلوب.");
            if (name.Length > 50) throw new ValidationException("اسم الوحدة لا يزيد عن 50 خانة.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var unit = await db.Units.FirstOrDefaultAsync(u => u.Id == id, ct) ?? throw new ValidationException("الوحدة غير موجودة.");
            if (await db.Units.AnyAsync(u => u.Name == name && u.Id != id, ct)) throw new ValidationException("اسم الوحدة موجود من قبل.");
            var old = unit.Name;
            unit.Name = name;
            await db.SaveChangesAsync(ct);
            await _audit.LogAsync(AuditAction.Update, Screen, nameof(Unit), id.ToString(), JsonSerializer.Serialize(new { Name = old }), JsonSerializer.Serialize(new { unit.Name }));
        }

        public async Task DeleteAsync(int id, CancellationToken ct = default)
        {
            if (!_perm.Can(Screen, PermissionAction.Delete)) throw new ValidationException("ليست لديك صلاحية حذف الوحدات.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var unit = await db.Units.FirstOrDefaultAsync(u => u.Id == id, ct) ?? throw new ValidationException("الوحدة غير موجودة.");
            await DeleteGuard.ThrowIfReferencedAsync(db, typeof(Unit), id, "الوحدة مستخدمة في {0} ولا يمكن حذفها.", ct);
            db.Units.Remove(unit);
            await db.SaveChangesAsync(ct);
            await _audit.LogAsync(AuditAction.Delete, Screen, nameof(Unit), id.ToString(), notes: unit.Name, force: true);
        }
    }

    public class ItemService : IItemService
    {
        private const string Screen = "Warehouse.ItemCard";
        private readonly IDbContextFactory<DBContext> _factory;
        private readonly IPermissionService _perm;
        private readonly IAuditService _audit;

        public ItemService(IDbContextFactory<DBContext> factory, IPermissionService perm, IAuditService audit)
        { _factory = factory; _perm = perm; _audit = audit; }

        private void RequireWrite(PermissionAction a)
        {
            if (!_perm.Can(Screen, a)) throw new ValidationException("ليست لديك صلاحية لتنفيذ هذه العملية على الأصناف.");
        }

        private static IQueryable<Item> WithGraph(IQueryable<Item> q) => q
            .Include(i => i.Category)
            .Include(i => i.DefaultWarehouse)
            .Include(i => i.Units).ThenInclude(u => u.Unit)
            .Include(i => i.Units).ThenInclude(u => u.Barcodes);

        public async Task<List<Item>> GetAllAsync(CancellationToken ct = default)
        {
            if (!_perm.Can(Screen, PermissionAction.View) && !_perm.Can("Warehouse.ItemsManagement", PermissionAction.View))
                throw new ValidationException("ليست لديك صلاحية عرض الأصناف.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await WithGraph(db.Items.AsNoTracking()).OrderBy(i => i.Code).ToListAsync(ct);
        }

        public async Task<Item?> GetAsync(int id, CancellationToken ct = default)
        {
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await WithGraph(db.Items.AsNoTracking()).FirstOrDefaultAsync(i => i.Id == id, ct);
        }

        public async Task<string> GenerateNextCodeAsync(CancellationToken ct = default)
        {
            await using var db = await _factory.CreateDbContextAsync(ct);
            var codes = await db.Items.AsNoTracking().Select(i => i.Code).ToListAsync(ct);
            var numeric = codes.Where(s => BigInteger.TryParse(s, out _)).Select(BigInteger.Parse).ToList();
            var next = numeric.Count > 0 ? numeric.Max() + 1 : BigInteger.One;
            var code = next.ToString();
            while (code.Length <= 30 && await db.Items.AnyAsync(i => i.Code == code, ct)) code = (BigInteger.Parse(code) + 1).ToString();
            if (code.Length > 30) throw new ValidationException("تعذر توليد رقم صنف تلقائي ضمن 30 خانة.");
            return code;
        }

        public async Task<Dictionary<int, decimal>> GetStockTotalsAsync(CancellationToken ct = default)
        {
            if (!_perm.Can("Warehouse.ItemsManagement", PermissionAction.View) && !_perm.Can(Screen, PermissionAction.View))
                throw new ValidationException("ليست لديك صلاحية عرض الأصناف.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await db.StockBalances.AsNoTracking()
                .GroupBy(b => b.ItemId)
                .Select(g => new { Id = g.Key, Qty = g.Sum(x => x.Quantity) })
                .ToDictionaryAsync(x => x.Id, x => x.Qty, ct);
        }

        public async Task<int> SaveAsync(Item input, CancellationToken ct = default)
        {
            RequireWrite(input.Id == 0 ? PermissionAction.Add : PermissionAction.Edit);
            var code = (input.Code ?? string.Empty).Trim();
            var name = (input.Name ?? string.Empty).Trim();
            if (code.Length == 0) throw new ValidationException("رقم الصنف مطلوب.");
            if (code.Length > 30) throw new ValidationException("رقم الصنف لا يزيد عن 30 خانة.");
            if (name.Length == 0) throw new ValidationException("اسم الصنف مطلوب.");
            if (input.MinQuantity < 0 || input.MaxQuantity < 0) throw new ValidationException("حدود الكمية لا تكون سالبة.");
            MoneyMath.EnsureStockQuantity(input.MinQuantity, "الحد الأدنى للكمية");
            MoneyMath.EnsureStockQuantity(input.MaxQuantity, "الحد الأعلى للكمية");
            if (input.MaxQuantity > 0 && input.MinQuantity > input.MaxQuantity) throw new ValidationException("الحد الأدنى أكبر من الحد الأعلى.");
            if (input.DefaultTaxRate < 0 || input.DefaultTaxRate > 100) throw new ValidationException("نسبة الضريبة بين 0 و 100.");
            if (input.ExpiryDate != null && input.ProductionDate != null && input.ProductionDate > input.ExpiryDate)
                throw new ValidationException("تاريخ الإنتاج بعد تاريخ الانتهاء.");

            var inUnits = input.Units ?? new List<ItemUnit>();
            if (inUnits.Count == 0) throw new ValidationException("أضف وحدة واحدة على الأقل للصنف.");
            if (inUnits.Select(u => u.UnitId).Distinct().Count() != inUnits.Count) throw new ValidationException("تكررت نفس الوحدة أكثر من مرة للصنف.");
            if (inUnits.Any(u => u.UnitId == 0)) throw new ValidationException("اختر الوحدة لكل سطر.");
            if (inUnits.Count(u => u.IsDefault) != 1) throw new ValidationException("حدد وحدة افتراضية واحدة فقط.");
            if (inUnits.Any(u => u.ConversionFactor <= 0)) throw new ValidationException("معامل التحويل يجب أن يكون أكبر من صفر.");
            if (inUnits.First(u => u.IsDefault).ConversionFactor != 1m) throw new ValidationException("معامل تحويل الوحدة الافتراضية (الأساسية) يجب أن يساوي 1.");
            if (inUnits.Any(u => u.PurchasePrice < 0 || u.WholesalePrice < 0 || u.RetailPrice < 0)) throw new ValidationException("الأسعار لا تكون سالبة.");
            foreach (var u in inUnits)
            {
                MoneyMath.EnsureRate(u.ConversionFactor, "معامل التحويل");
                MoneyMath.EnsurePrice(u.PurchasePrice, "سعر الشراء");
                MoneyMath.EnsurePrice(u.WholesalePrice, "سعر الجملة");
                MoneyMath.EnsurePrice(u.RetailPrice, "سعر التجزئة");
            }
            var barcodes = inUnits.SelectMany(u => u.Barcodes).ToList();
            if (barcodes.Any(b => string.IsNullOrWhiteSpace(b.Barcode))) throw new ValidationException("أدخل رقم الباركود لكل سطر.");
            if (barcodes.Select(b => b.Barcode.Trim()).Distinct().Count() != barcodes.Count) throw new ValidationException("تكرر نفس الباركود داخل الصنف.");
            if (inUnits.Any(u => u.Barcodes.Count(b => b.IsPrimary) > 1)) throw new ValidationException("باركود أساسي واحد فقط لكل وحدة.");

            await using var db = await _factory.CreateDbContextAsync(ct);
            var strategy = db.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                db.ChangeTracker.Clear();
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                await db.Database.ExecuteSqlRawAsync("DECLARE @r int; EXEC @r = sp_getapplock @Resource = N'KATA_Items', @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 10000; IF @r < 0 THROW 50004, N'تعذر الحصول على قفل الأصناف، أعد المحاولة.', 1;", ct);

                if (await db.Items.AnyAsync(i => i.Code == code && i.Id != input.Id, ct))
                {
                    // صنف جديد برقم مولّد تزامن مع مستخدم آخر: نولّد الرقم التالي داخل القفل بدل فشل الحفظ
                    if (input.Id != 0) throw new ValidationException("رقم الصنف مستخدم من قبل.");
                    code = await GenerateNextCodeAsync(ct);
                }
                if (input.CategoryId != null && !await db.ItemCategories.AnyAsync(c => c.Id == input.CategoryId, ct))
                    throw new ValidationException("التصنيف المختار غير موجود.");
                if (input.DefaultWarehouseId != null && !await db.Warehouses.AnyAsync(w => w.Id == input.DefaultWarehouseId, ct))
                    throw new ValidationException("المستودع المختار غير موجود.");
                var unitIds = inUnits.Select(u => u.UnitId).ToList();
                if (await db.Units.CountAsync(u => unitIds.Contains(u.Id), ct) != unitIds.Distinct().Count())
                    throw new ValidationException("إحدى الوحدات المختارة غير موجودة.");
                foreach (var bc in barcodes.Select(b => b.Barcode.Trim()))
                    if (await db.ItemBarcodes.AnyAsync(b => b.Barcode == bc && b.ItemUnit.ItemId != input.Id, ct))
                        throw new ValidationException($"الباركود {bc} مستخدم لصنف آخر.");

                Item entity;
                string? old = null;
                if (input.Id == 0) { entity = new Item { CreatedAt = DateTime.Now }; db.Items.Add(entity); }
                else
                {
                    entity = await db.Items.Include(i => i.Units).ThenInclude(u => u.Barcodes).FirstOrDefaultAsync(i => i.Id == input.Id, ct)
                        ?? throw new ValidationException("الصنف غير موجود.");
                    // رمز التزامن من النسخة التي عرضها المستخدم: يفشل الحفظ إن حفظ مستخدم آخر أثناء عمله
                    if (input.RowVersion != null) db.Entry(entity).Property(e => e.RowVersion).OriginalValue = input.RowVersion;
                    old = JsonSerializer.Serialize(new { entity.Code, entity.Name, entity.CategoryId, entity.IsActive });
                    var hasMoves = await db.StockMovements.AnyAsync(m => m.ItemId == entity.Id, ct);
                    if (hasMoves)
                    {
                        // صنف عليه حركات: يُمنع تغيير رقمه وحذف وحداته أو تغيير معاملاتها أو نقل الافتراضية؛
                        // إضافة وحدة جديدة غير افتراضية مسموحة لأنها لا تؤثر على الحركات التاريخية ولا الرصيد بالوحدة الأساسية
                        if (entity.Code != code) throw new ValidationException("الصنف عليه حركات مخزون: لا يمكن تغيير رقمه.");
                        if (inUnits.Any(u => u.Id != 0 && !entity.Units.Any(o => o.Id == u.Id)))
                            throw new ValidationException("وحدات الصنف تغيّرت من جلسة أخرى. أعد تحميل البطاقة.");
                        foreach (var o in entity.Units)
                        {
                            var nu = inUnits.FirstOrDefault(u => u.Id == o.Id);
                            if (nu == null) throw new ValidationException("الصنف عليه حركات مخزون: لا يمكن حذف وحداته الحالية.");
                            if (nu.ConversionFactor != o.ConversionFactor) throw new ValidationException("الصنف عليه حركات مخزون: لا يمكن تغيير معاملات التحويل.");
                            if (nu.IsDefault != o.IsDefault) throw new ValidationException("الصنف عليه حركات مخزون: لا يمكن تغيير الوحدة الافتراضية.");
                        }
                        if (inUnits.Any(u => u.Id == 0 && u.IsDefault)) throw new ValidationException("الصنف عليه حركات مخزون: الوحدة الجديدة لا تكون افتراضية.");
                    }
                }

                entity.Code = code;
                entity.Name = name;
                entity.CategoryId = input.CategoryId;
                entity.IsActive = input.IsActive;
                entity.Description = input.Description;
                entity.MinQuantity = MoneyMath.RoundPrice(input.MinQuantity);
                entity.MaxQuantity = MoneyMath.RoundPrice(input.MaxQuantity);
                entity.DefaultWarehouseId = input.DefaultWarehouseId;
                entity.DefaultTaxRate = input.DefaultTaxRate;
                entity.Notes = input.Notes;
                entity.ImagePath = input.ImagePath;
                entity.ProductionDate = input.ProductionDate;
                entity.ExpiryDate = input.ExpiryDate;
                entity.TracksExpiry = input.ExpiryDate != null;

                // مزامنة الوحدات على مرحلتين: حذف السطور المحذوفة أولاً وتفريغها، ثم الإضافة والتحديث.
                // يمنع تصادم فهرس الباركود الفريد عند نقل باركود من وحدة لأخرى في نفس الحفظة
                if (input.Id != 0)
                {
                    var keepIds = inUnits.Where(u => u.Id != 0).Select(u => u.Id).ToHashSet();
                    foreach (var removed in entity.Units.Where(u => !keepIds.Contains(u.Id)).ToList()) db.ItemUnits.Remove(removed);
                    foreach (var u in inUnits.Where(u => u.Id != 0))
                    {
                        var row = entity.Units.First(x => x.Id == u.Id);
                        var inBar = u.Barcodes ?? new List<ItemBarcode>();
                        var keepBar = inBar.Where(b => b.Id != 0).Select(b => b.Id).ToHashSet();
                        foreach (var removed in row.Barcodes.Where(b => !keepBar.Contains(b.Id)).ToList()) db.ItemBarcodes.Remove(removed);
                    }
                    try
                    {
                        await db.SaveChangesAsync(ct);
                    }
                    catch (DbUpdateConcurrencyException)
                    {
                        throw new ValidationException("حفظ مستخدم آخر تعديلاً على هذا الصنف أثناء عملك. أعد فتح البطاقة وحاول مجدداً.");
                    }
                }
                foreach (var u in inUnits)
                {
                    ItemUnit row;
                    if (u.Id == 0) { row = new ItemUnit { Item = entity }; db.ItemUnits.Add(row); }
                    else row = entity.Units.First(x => x.Id == u.Id);
                    row.UnitId = u.UnitId;
                    row.ConversionFactor = MoneyMath.RoundPrice(u.ConversionFactor);
                    row.IsDefault = u.IsDefault;
                    row.IsSaleUnit = u.IsSaleUnit;
                    row.IsPurchaseUnit = u.IsPurchaseUnit;
                    row.IsStorageUnit = u.IsStorageUnit;
                    row.PurchasePrice = MoneyMath.RoundAmount(u.PurchasePrice);
                    row.WholesalePrice = MoneyMath.RoundAmount(u.WholesalePrice);
                    row.RetailPrice = MoneyMath.RoundAmount(u.RetailPrice);
                    // آخر سعر شراء يحدثه قسم المشتريات فقط

                    foreach (var b in u.Barcodes ?? new List<ItemBarcode>())
                    {
                        ItemBarcode bar;
                        if (b.Id == 0) { bar = new ItemBarcode { ItemUnit = row }; db.ItemBarcodes.Add(bar); }
                        else bar = row.Barcodes.First(x => x.Id == b.Id);
                        bar.Barcode = b.Barcode.Trim();
                        bar.IsPrimary = b.IsPrimary;
                    }
                }

                try
                {
                    await db.SaveChangesAsync(ct);
                }
                catch (DbUpdateConcurrencyException)
                {
                    throw new ValidationException("حفظ مستخدم آخر تعديلاً على هذا الصنف أثناء عملك. أعد فتح البطاقة وحاول مجدداً.");
                }
                await tx.CommitAsync(ct);
                DataChangeHub.Publish(null);   // بعد تثبيت المعاملة فعلياً
                await _audit.LogAsync(input.Id == 0 ? AuditAction.Create : AuditAction.Update, Screen, nameof(Item), entity.Id.ToString(), old,
                    JsonSerializer.Serialize(new { entity.Code, entity.Name, entity.CategoryId, entity.IsActive, Units = inUnits.Count, Barcodes = barcodes.Count }));
                return entity.Id;
            });
        }

        public async Task DeleteAsync(int id, CancellationToken ct = default)
        {
            RequireWrite(PermissionAction.Delete);
            await using var db = await _factory.CreateDbContextAsync(ct);
            var item = await db.Items.FirstOrDefaultAsync(i => i.Id == id, ct) ?? throw new ValidationException("الصنف غير موجود.");
            if (await db.StockMovements.AnyAsync(m => m.ItemId == id, ct))
                throw new ValidationException("للصنف حركات مخزون ولا يمكن حذفه. يمكنك إيقافه.");
            if (await db.StockBalances.AnyAsync(b => b.ItemId == id && b.Quantity != 0, ct))
                throw new ValidationException("للصنف رصيد في المخزون ولا يمكن حذفه. يمكنك إيقافه.");
            await DeleteGuard.ThrowIfReferencedAsync(db, typeof(Item), id, "الصنف مستخدم في {0} ولا يمكن حذفه. يمكنك إيقافه.", ct, typeof(StockBalance), typeof(StockMovement));
            db.Items.Remove(item);
            await db.SaveChangesAsync(ct);
            await _audit.LogAsync(AuditAction.Delete, Screen, nameof(Item), id.ToString(), notes: $"{item.Code} {item.Name}", force: true);
        }
    }
}
