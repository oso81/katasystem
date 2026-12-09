using System.Text.Json;
using KATA__System_1._0_Data;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace KATASystem_1_0_Data.Services
{
    /// <summary>
    /// منطق مشترك لربط الطرف (مورد/عميل) بحساب في دليل الحسابات:
    /// ربط حساب فرعي موجود، أو إنشاء حساب فرعي جديد تحت الحساب الافتراضي داخل نفس قفل الدليل.
    /// </summary>
    internal static class PartyAccountLinker
    {
        /// <summary>يتحقق من حساب مختار يدوياً: فرعي ونشط وغير مرتبط بطرف آخر</summary>
        internal static async Task ValidateChosenAccountAsync(DBContext db, int accountId, Type partyType, int partyId, AccountCategory expected, CancellationToken ct)
        {
            var acc = await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == accountId, ct)
                ?? throw new ValidationException("الحساب المختار غير موجود.");
            if (!acc.IsActive) throw new ValidationException("الحساب المختار موقوف.");
            if (acc.IsSuspended) throw new ValidationException("الحساب المختار معلّق.");
            if (acc.AccountType != AccountType.Sub) throw new ValidationException("لا يمكن ربط حساب رئيسي بطرف؛ اختر حساباً فرعياً.");
            if (acc.Category != expected)
                throw new ValidationException(expected == AccountCategory.Liabilities ? "حساب المورد يجب أن يكون من تصنيف الخصوم." : "حساب العميل يجب أن يكون من تصنيف الأصول.");
            var usedBySupplier = await db.Suppliers.AnyAsync(s => s.AccountId == accountId && (partyType != typeof(Supplier) || s.Id != partyId), ct);
            var usedByCustomer = await db.Customers.AnyAsync(c => c.AccountId == accountId && (partyType != typeof(Customer) || c.Id != partyId), ct);
            if (usedBySupplier || usedByCustomer) throw new ValidationException("هذا الحساب مرتبط بمورد أو عميل آخر.");
        }

        /// <summary>
        /// ينشئ حساباً فرعياً باسم الطرف تحت الحساب الافتراضي (الموردون/العملاء).
        /// يُستدعى داخل معاملة تحت قفل KATA_ChartOfAccounts. يرجع الحساب أو null مع سبب التعذر.
        /// </summary>
        internal static async Task<(Account? account, string? warning)> CreateLinkedAccountAsync(
            DBContext db, IAccountService accounts, int? defaultParentId, string partyName, CancellationToken ct)
        {
            if (defaultParentId == null)
                return (null, "لم يُضبط الحساب الافتراضي في إعدادات الحسابات، فحُفظ بدون حساب مرتبط. اربطه يدوياً من دليل الحسابات.");

            var parent = await db.Accounts.FirstOrDefaultAsync(a => a.Id == defaultParentId, ct);
            if (parent == null || !parent.IsActive)
                return (null, "الحساب الافتراضي للأطراف غير موجود أو موقوف، فحُفظ بدون حساب مرتبط.");

            if (parent.AccountType != AccountType.Main)
            {
                // الحساب الافتراضي فرعي: لا يقبل فروعاً. نرقّيه إلى رئيسي إن كان بلا حركات ولا فروع (مطابق لقواعد الدليل)
                var hasMoves = await db.JournalEntryLines.AnyAsync(l => l.AccountId == parent.Id, ct);
                var hasChildren = await db.Accounts.AnyAsync(a => a.ParentId == parent.Id, ct);
                if (hasMoves || hasChildren)
                    return (null, "الحساب الافتراضي فرعي وعليه حركات، لا يمكن الإنشاء تحته. حُفظ بدون حساب؛ اربطه يدوياً.");
                parent.AccountType = AccountType.Main;   // ترقية العملاء/الموردون إلى حساب رئيسي حاضن
            }
            else
            {
                if (await db.JournalEntryLines.AnyAsync(l => l.AccountId == parent.Id, ct))
                    return (null, "الحساب الافتراضي عليه حركات مباشرة ولا يمكن أن يصبح أباً. حُفظ بدون حساب؛ اربطه يدوياً.");
            }

            var number = await NextChildCodeAsync(db, parent, ct);
            var acc = new Account
            {
                AccountNumber = number,
                Name = partyName,
                ParentId = parent.Id,
                Level = parent.Level + 1,
                AccountType = AccountType.Sub,
                Category = parent.Category,
                FinalReport = parent.FinalReport,
                Nature = parent.Nature,
                CurrencyId = parent.CurrencyId,
                IsLinked = true,
                IsActive = true,
                CreatedAt = DateTime.Now
            };
            db.Accounts.Add(acc);
            await db.SaveChangesAsync(ct);
            return (acc, null);
        }

        /// <summary>يولّد رقم الحساب الفرعي بنفس السياق والمعاملة (دون فتح اتصال ثانٍ) تحت قفل الدليل</summary>
        private static async Task<string> NextChildCodeAsync(DBContext db, Account parent, CancellationToken ct)
        {
            var siblings = await db.Accounts.AsNoTracking().Where(a => a.ParentId == parent.Id).Select(a => a.AccountNumber).ToListAsync(ct);
            var parentCode = parent.AccountNumber;
            var numeric = siblings.Where(x => System.Numerics.BigInteger.TryParse(x, out _)).Select(System.Numerics.BigInteger.Parse).ToList();
            System.Numerics.BigInteger next;
            if (numeric.Count > 0) next = numeric.Max() + 1;
            else if (!System.Numerics.BigInteger.TryParse(parentCode, out var pn) || parentCode.Length > 28)
                throw new ValidationException("رقم الحساب الرئيسي غير رقمي، لا يمكن التوليد التلقائي. اربط الطرف بحساب يدوياً.");
            else next = pn * (parentCode.Length <= 1 ? 10 : 100) + 1;
            var code = next.ToString();
            while (await db.Accounts.AnyAsync(a => a.AccountNumber == code, ct)) code = (System.Numerics.BigInteger.Parse(code) + 1).ToString();
            if (code.Length > 30 || !code.StartsWith(parentCode, StringComparison.Ordinal))
                throw new ValidationException("وصل الحساب الافتراضي إلى الحد الأقصى للترقيم التلقائي.");
            return code;
        }

        /// <summary>يزامن اسم الحساب المرتبط مع اسم الطرف (تعديل الاسم مسموح دائماً حتى مع وجود حركات)</summary>
        internal static async Task SyncAccountNameAsync(DBContext db, int? accountId, string? oldPartyName, string partyName, CancellationToken ct)
        {
            if (accountId == null) return;
            var acc = await db.Accounts.FirstOrDefaultAsync(a => a.Id == accountId, ct);
            if (acc != null && acc.Name != partyName && acc.Name == oldPartyName) { acc.Name = partyName; await db.SaveChangesAsync(ct); }
        }

        /// <summary>يمنع حذف طرف لحسابه قيود أو رصيد افتتاحي (الرصيد لا يبقى بلا صاحب)</summary>
        internal static async Task ThrowIfAccountActiveAsync(DBContext db, int? accountId, string what, CancellationToken ct)
        {
            if (accountId == null) return;
            var open = await db.Accounts.AsNoTracking().Where(a => a.Id == accountId).Select(a => a.OpeningBalance).FirstOrDefaultAsync(ct);
            if (open != 0 || await db.JournalEntryLines.AnyAsync(l => l.AccountId == accountId, ct))
                throw new ValidationException($"لا يمكن حذف {what} لأن حسابه المرتبط عليه قيود أو رصيد افتتاحي. أوقفه بدل الحذف.");
        }

        /// <summary>عند حذف الطرف: يحرر الحساب المرتبط إن لم تكن عليه حركات</summary>
        internal static async Task ReleaseAccountAsync(DBContext db, int? accountId, CancellationToken ct)
        {
            if (accountId == null) return;
            var acc = await db.Accounts.FirstOrDefaultAsync(a => a.Id == accountId, ct);
            if (acc == null) return;
            acc.IsLinked = false;
            await db.SaveChangesAsync(ct);
        }
    }

    public class SupplierService : ISupplierService
    {
        private const string ScreenAdd = "Purchases.AddSupplier";
        private const string ScreenManage = "Purchases.SuppliersManagement";
        private readonly IDbContextFactory<DBContext> _factory;
        private readonly IPermissionService _perm;
        private readonly IAuditService _audit;
        private readonly IAccountService _accounts;

        public SupplierService(IDbContextFactory<DBContext> factory, IPermissionService perm, IAuditService audit, IAccountService accounts)
        { _factory = factory; _perm = perm; _audit = audit; _accounts = accounts; }

        public async Task<List<Supplier>> GetAllAsync(CancellationToken ct = default)
        {
            if (!_perm.Can(ScreenManage, PermissionAction.View) && !_perm.Can(ScreenAdd, PermissionAction.View))
                throw new ValidationException("ليست لديك صلاحية عرض الموردين.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await db.Suppliers.AsNoTracking().Include(s => s.Account).OrderBy(s => s.Id).ToListAsync(ct);
        }

        public async Task<Supplier?> GetAsync(int id, CancellationToken ct = default)
        {
            if (!_perm.Can(ScreenManage, PermissionAction.View) && !_perm.Can(ScreenAdd, PermissionAction.View))
                throw new ValidationException("ليست لديك صلاحية عرض الموردين.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await db.Suppliers.AsNoTracking().Include(s => s.Account).FirstOrDefaultAsync(s => s.Id == id, ct);
        }

        public async Task<List<Account>> GetLinkableAccountsAsync(CancellationToken ct = default)
        {
            if (!_perm.Can(ScreenManage, PermissionAction.View) && !_perm.Can(ScreenAdd, PermissionAction.View))
                throw new ValidationException("ليست لديك صلاحية عرض الأطراف.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await db.Accounts.AsNoTracking()
                .Where(a => a.AccountType == AccountType.Sub && a.IsActive && !a.IsSuspended && a.Category == AccountCategory.Liabilities)
                .OrderBy(a => a.AccountNumber).ToListAsync(ct);
        }

        public async Task<PartySaveResult> SaveAsync(Supplier input, CancellationToken ct = default)
        {
            var isNew = input.Id == 0;
            if (!_perm.Can(ScreenAdd, isNew ? PermissionAction.Add : PermissionAction.Edit))
                throw new ValidationException("ليست لديك صلاحية لحفظ الموردين.");

            var name = (input.Name ?? string.Empty).Trim();
            var phone = (input.Phone ?? string.Empty).Trim();
            var mobile = (input.Mobile ?? string.Empty).Trim();
            var address = (input.Address ?? string.Empty).Trim();
            var notes = (input.Notes ?? string.Empty).Trim();
            if (name.Length == 0) throw new ValidationException("اسم المورد مطلوب.");
            if (name.Length > 200) throw new ValidationException("اسم المورد لا يزيد عن 200 خانة.");
            if (phone.Length > 30) throw new ValidationException("رقم الهاتف لا يزيد عن 30 خانة.");
            if (mobile.Length > 30) throw new ValidationException("رقم الجوال لا يزيد عن 30 خانة.");
            if (address.Length > 300) throw new ValidationException("العنوان لا يزيد عن 300 خانة.");
            if (input.CreditLimit < 0) throw new ValidationException("الحد الأعلى للمديونية لا يكون سالباً.");
            MoneyMath.EnsureAmount(input.CreditLimit, "الحد الأعلى للمديونية");

            await using var db = await _factory.CreateDbContextAsync(ct);
            var strategy = db.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                db.ChangeTracker.Clear();
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                // قفل الدليل يمنع تضارب توليد أرقام الحسابات مع أي تعديل آخر على الشجرة
                await db.Database.ExecuteSqlRawAsync("DECLARE @r int; EXEC @r = sp_getapplock @Resource = N'KATA_ChartOfAccounts', @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 10000; IF @r < 0 THROW 50002, N'تعذر الحصول على قفل دليل الحسابات، أعد المحاولة.', 1;", ct);

                string? warning = null;
                int? accountId = input.AccountId;
                string? accountNumber = null;

                if (accountId != null)
                {
                    await PartyAccountLinker.ValidateChosenAccountAsync(db, accountId.Value, typeof(Supplier), input.Id, AccountCategory.Liabilities, ct);
                    accountNumber = await db.Accounts.AsNoTracking().Where(a => a.Id == accountId).Select(a => a.AccountNumber).FirstAsync(ct);
                }
                else if (isNew)
                {
                    var parentId = await db.AccountingSettings.AsNoTracking().Where(s => s.Id == 1).Select(s => s.SuppliersAccountId).FirstOrDefaultAsync(ct);
                    var (acc, warn) = await PartyAccountLinker.CreateLinkedAccountAsync(db, _accounts, parentId, name, ct);
                    warning = warn;
                    accountId = acc?.Id;
                    accountNumber = acc?.AccountNumber;
                }

                Supplier entity;
                string? old = null;
                string? oldName = null;
                if (isNew)
                {
                    entity = new Supplier { CreatedAt = DateTime.Now };
                    db.Suppliers.Add(entity);
                }
                else
                {
                    entity = await db.Suppliers.FirstOrDefaultAsync(s => s.Id == input.Id, ct)
                        ?? throw new ValidationException("المورد غير موجود.");
                    oldName = entity.Name;
                    old = JsonSerializer.Serialize(new { entity.Name, entity.Phone, entity.Mobile, entity.Address, entity.CreditLimit, entity.AccountId, entity.IsActive });
                }

                entity.Name = name;
                entity.Phone = phone;
                entity.Mobile = mobile;
                entity.Address = address;
                entity.Notes = notes;
                entity.CreditLimit = MoneyMath.RoundAmount(input.CreditLimit);
                entity.IsActive = input.IsActive;
                entity.AccountId = accountId;
                await db.SaveChangesAsync(ct);

                if (!isNew) await PartyAccountLinker.SyncAccountNameAsync(db, accountId, oldName, name, ct);

                await _audit.LogAsync(isNew ? AuditAction.Create : AuditAction.Update, ScreenAdd, nameof(Supplier), entity.Id.ToString(), old,
                    JsonSerializer.Serialize(new { entity.Name, entity.Phone, entity.AccountId }),
                    notes: accountNumber != null ? $"الحساب: {accountNumber}" : null);

                await tx.CommitAsync(ct);
                DataChangeHub.Publish(null);   // بعد تثبيت المعاملة فعلياً
                return new PartySaveResult { Id = entity.Id, AccountId = accountId, AccountNumber = accountNumber, Warning = warning };
            });
        }

        public async Task DeleteAsync(int id, CancellationToken ct = default)
        {
            if (!_perm.Can(ScreenManage, PermissionAction.Delete))
                throw new ValidationException("ليست لديك صلاحية حذف الموردين.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var entity = await db.Suppliers.FirstOrDefaultAsync(s => s.Id == id, ct)
                ?? throw new ValidationException("المورد غير موجود.");
            await PartyAccountLinker.ThrowIfAccountActiveAsync(db, entity.AccountId, "المورد", ct);
            await DeleteGuard.ThrowIfReferencedAsync(db, typeof(Supplier), id, "لا يمكن حذف المورد لأنه مستخدم في {0}.", ct);
            db.Suppliers.Remove(entity);
            await db.SaveChangesAsync(ct);
            await PartyAccountLinker.ReleaseAccountAsync(db, entity.AccountId, ct);
            await _audit.LogAsync(AuditAction.Delete, ScreenManage, nameof(Supplier), id.ToString(), notes: entity.Name, force: true);
        }
    }

    public class CustomerService : ICustomerService
    {
        private const string ScreenAdd = "Sales.AddCustomer";
        private const string ScreenManage = "Sales.CustomersManagement";
        private readonly IDbContextFactory<DBContext> _factory;
        private readonly IPermissionService _perm;
        private readonly IAuditService _audit;
        private readonly IAccountService _accounts;

        public CustomerService(IDbContextFactory<DBContext> factory, IPermissionService perm, IAuditService audit, IAccountService accounts)
        { _factory = factory; _perm = perm; _audit = audit; _accounts = accounts; }

        public async Task<List<Customer>> GetAllAsync(CancellationToken ct = default)
        {
            if (!_perm.Can(ScreenManage, PermissionAction.View) && !_perm.Can(ScreenAdd, PermissionAction.View))
                throw new ValidationException("ليست لديك صلاحية عرض العملاء.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await db.Customers.AsNoTracking().Include(c => c.Account).OrderBy(c => c.Id).ToListAsync(ct);
        }

        public async Task<Customer?> GetAsync(int id, CancellationToken ct = default)
        {
            if (!_perm.Can(ScreenManage, PermissionAction.View) && !_perm.Can(ScreenAdd, PermissionAction.View))
                throw new ValidationException("ليست لديك صلاحية عرض العملاء.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await db.Customers.AsNoTracking().Include(c => c.Account).FirstOrDefaultAsync(c => c.Id == id, ct);
        }

        public async Task<List<Account>> GetLinkableAccountsAsync(CancellationToken ct = default)
        {
            if (!_perm.Can(ScreenManage, PermissionAction.View) && !_perm.Can(ScreenAdd, PermissionAction.View))
                throw new ValidationException("ليست لديك صلاحية عرض الأطراف.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            return await db.Accounts.AsNoTracking()
                .Where(a => a.AccountType == AccountType.Sub && a.IsActive && !a.IsSuspended && a.Category == AccountCategory.Assets)
                .OrderBy(a => a.AccountNumber).ToListAsync(ct);
        }

        public async Task<PartySaveResult> SaveAsync(Customer input, CancellationToken ct = default)
        {
            var isNew = input.Id == 0;
            if (!_perm.Can(ScreenAdd, isNew ? PermissionAction.Add : PermissionAction.Edit))
                throw new ValidationException("ليست لديك صلاحية لحفظ العملاء.");

            var name = (input.Name ?? string.Empty).Trim();
            var phone = (input.Phone ?? string.Empty).Trim();
            var mobile = (input.Mobile ?? string.Empty).Trim();
            var address = (input.Address ?? string.Empty).Trim();
            var notes = (input.Notes ?? string.Empty).Trim();
            if (name.Length == 0) throw new ValidationException("اسم العميل مطلوب.");
            if (name.Length > 200) throw new ValidationException("اسم العميل لا يزيد عن 200 خانة.");
            if (phone.Length > 30) throw new ValidationException("رقم الهاتف لا يزيد عن 30 خانة.");
            if (mobile.Length > 30) throw new ValidationException("رقم الجوال لا يزيد عن 30 خانة.");
            if (address.Length > 300) throw new ValidationException("العنوان لا يزيد عن 300 خانة.");
            if (input.CreditLimit < 0) throw new ValidationException("الحد الائتماني لا يكون سالباً.");
            MoneyMath.EnsureAmount(input.CreditLimit, "الحد الائتماني");

            await using var db = await _factory.CreateDbContextAsync(ct);
            var strategy = db.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                db.ChangeTracker.Clear();
                await using var tx = await db.Database.BeginTransactionAsync(ct);
                await db.Database.ExecuteSqlRawAsync("DECLARE @r int; EXEC @r = sp_getapplock @Resource = N'KATA_ChartOfAccounts', @LockMode = N'Exclusive', @LockOwner = N'Transaction', @LockTimeout = 10000; IF @r < 0 THROW 50002, N'تعذر الحصول على قفل دليل الحسابات، أعد المحاولة.', 1;", ct);

                string? warning = null;
                int? accountId = input.AccountId;
                string? accountNumber = null;

                if (accountId != null)
                {
                    await PartyAccountLinker.ValidateChosenAccountAsync(db, accountId.Value, typeof(Customer), input.Id, AccountCategory.Assets, ct);
                    accountNumber = await db.Accounts.AsNoTracking().Where(a => a.Id == accountId).Select(a => a.AccountNumber).FirstAsync(ct);
                }
                else if (isNew)
                {
                    var parentId = await db.AccountingSettings.AsNoTracking().Where(s => s.Id == 1).Select(s => s.CustomersAccountId).FirstOrDefaultAsync(ct);
                    var (acc, warn) = await PartyAccountLinker.CreateLinkedAccountAsync(db, _accounts, parentId, name, ct);
                    warning = warn;
                    accountId = acc?.Id;
                    accountNumber = acc?.AccountNumber;
                }

                Customer entity;
                string? old = null;
                string? oldName = null;
                if (isNew)
                {
                    entity = new Customer { CreatedAt = DateTime.Now };
                    db.Customers.Add(entity);
                }
                else
                {
                    entity = await db.Customers.FirstOrDefaultAsync(c => c.Id == input.Id, ct)
                        ?? throw new ValidationException("العميل غير موجود.");
                    oldName = entity.Name;
                    old = JsonSerializer.Serialize(new { entity.Name, entity.Phone, entity.Mobile, entity.Address, entity.CreditLimit, entity.AccountId, entity.IsActive });
                }

                entity.Name = name;
                entity.Phone = phone;
                entity.Mobile = mobile;
                entity.Address = address;
                entity.Notes = notes;
                entity.CreditLimit = MoneyMath.RoundAmount(input.CreditLimit);
                entity.IsActive = input.IsActive;
                entity.AccountId = accountId;
                await db.SaveChangesAsync(ct);

                if (!isNew) await PartyAccountLinker.SyncAccountNameAsync(db, accountId, oldName, name, ct);

                await _audit.LogAsync(isNew ? AuditAction.Create : AuditAction.Update, ScreenAdd, nameof(Customer), entity.Id.ToString(), old,
                    JsonSerializer.Serialize(new { entity.Name, entity.Phone, entity.AccountId }),
                    notes: accountNumber != null ? $"الحساب: {accountNumber}" : null);

                await tx.CommitAsync(ct);
                DataChangeHub.Publish(null);   // بعد تثبيت المعاملة فعلياً
                return new PartySaveResult { Id = entity.Id, AccountId = accountId, AccountNumber = accountNumber, Warning = warning };
            });
        }

        public async Task DeleteAsync(int id, CancellationToken ct = default)
        {
            if (!_perm.Can(ScreenManage, PermissionAction.Delete))
                throw new ValidationException("ليست لديك صلاحية حذف العملاء.");
            await using var db = await _factory.CreateDbContextAsync(ct);
            var entity = await db.Customers.FirstOrDefaultAsync(c => c.Id == id, ct)
                ?? throw new ValidationException("العميل غير موجود.");
            await PartyAccountLinker.ThrowIfAccountActiveAsync(db, entity.AccountId, "العميل", ct);
            await DeleteGuard.ThrowIfReferencedAsync(db, typeof(Customer), id, "لا يمكن حذف العميل لأنه مستخدم في {0}.", ct);
            db.Customers.Remove(entity);
            await db.SaveChangesAsync(ct);
            await PartyAccountLinker.ReleaseAccountAsync(db, entity.AccountId, ct);
            await _audit.LogAsync(AuditAction.Delete, ScreenManage, nameof(Customer), id.ToString(), notes: entity.Name, force: true);
        }
    }
}
