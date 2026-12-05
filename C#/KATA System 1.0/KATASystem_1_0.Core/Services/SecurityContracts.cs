using KATASystem_1_0.Core.Models;

namespace KATASystem_1_0.Core.Services
{
    public enum PermissionAction { View, Add, Edit, Delete, Print, Post, ViewCost }

    public static class SecuritySettingKeys
    {
        public const string Group = "Security";
        public const string MinPasswordLength = "MinPasswordLength";
        public const string RequireAlphanumeric = "RequireAlphanumeric";
        public const string RequirePeriodicChange = "RequirePeriodicChange";
        public const string EnableLockout = "EnableLockout";
        public const string MaxFailedAttempts = "MaxFailedAttempts";
        public const string LockoutMinutes = "LockoutMinutes";
        public const string EnableAutoLogout = "EnableAutoLogout";
        public const string IdleLogoutMinutes = "IdleLogoutMinutes";
        public const string PreventConcurrentSessions = "PreventConcurrentSessions";
    }

    public class SecurityPolicy
    {
        public int MinPasswordLength { get; set; } = 6;
        public bool RequireAlphanumeric { get; set; }
        public bool RequirePeriodicChange { get; set; }
        public bool EnableLockout { get; set; } = true;
        public int MaxFailedAttempts { get; set; } = 5;
        public int LockoutMinutes { get; set; } = 15;
        public bool EnableAutoLogout { get; set; }
        public int IdleLogoutMinutes { get; set; } = 30;
        public bool PreventConcurrentSessions { get; set; }
    }

    public class LoginResult
    {
        public bool Success { get; init; }
        public string? Error { get; init; }
        public bool MustChangePassword { get; init; }
        public int UserId { get; init; }
        public string? UserName { get; init; }
        public string? FullName { get; init; }
    }

    public interface IAuthService
    {
        Task<LoginResult> LoginAsync(string userName, string password, CancellationToken ct = default);
        /// <summary>تغيير كلمة المرور من المستخدم نفسه (يتطلب الحالية)</summary>
        Task ChangeOwnPasswordAsync(int userId, string currentPassword, string newPassword, CancellationToken ct = default);
        Task LogoutAsync();
        Task<SecurityPolicy> GetPolicyAsync(CancellationToken ct = default);
        Task SavePolicyAsync(SecurityPolicy policy, CancellationToken ct = default);
    }

    public interface IPermissionService
    {
        /// <summary>يحمّل صلاحيات المستخدم (اتحاد صلاحيات كل أدواره) بعد الدخول</summary>
        Task LoadForUserAsync(int userId, CancellationToken ct = default);
        void Clear();
        bool Can(string screenKey, PermissionAction action);
        bool CanViewCost { get; }
    }

    public class UserListItem
    {
        public int Id { get; set; }
        public string UserName { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public int? RoleId { get; set; }
        public string RoleName { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public DateTime? LastLoginAt { get; set; }
        public bool IsActive { get; set; }
        public bool MustChangePassword { get; set; }
    }

    public class PermissionRow
    {
        public string ScreenKey { get; set; } = string.Empty;
        public bool CanView { get; set; }
        public bool CanAdd { get; set; }
        public bool CanEdit { get; set; }
        public bool CanDelete { get; set; }
        public bool CanPrint { get; set; }
        public bool CanPost { get; set; }
        public bool CanViewCost { get; set; }
    }

    public interface IUserService
    {
        Task<List<UserListItem>> GetUsersAsync(CancellationToken ct = default);
        /// <summary>إنشاء (Id=0) أو تعديل مستخدم. كلمة المرور مطلوبة عند الإنشاء فقط.</summary>
        Task<int> SaveUserAsync(UserListItem user, string? newPassword, CancellationToken ct = default);
        /// <summary>إعادة تعيين كلمة مرور مستخدم بواسطة المدير (يُجبر على تغييرها عند الدخول)</summary>
        Task ResetPasswordAsync(int userId, string newPassword, CancellationToken ct = default);

        Task<List<Role>> GetRolesAsync(CancellationToken ct = default);
        Task<int> AddRoleAsync(string name, string? description, CancellationToken ct = default);
        Task<List<PermissionRow>> GetPermissionsAsync(int roleId, CancellationToken ct = default);
        Task SavePermissionsAsync(int roleId, IEnumerable<PermissionRow> rows, CancellationToken ct = default);
    }

    /// <summary>أسماء عربية للشاشات والأقسام (للعرض في مصفوفة الصلاحيات)</summary>
    public static class ScreenCatalog
    {
        public static readonly Dictionary<string, string> Modules = new()
        {
            ["Purchases"] = "المشتريات", ["Warehouse"] = "المستودعات", ["Sales"] = "المبيعات",
            ["Accounting"] = "الحسابات", ["Settings"] = "الإعدادات", ["Database"] = "قاعدة البيانات", ["Backup"] = "النسخ الاحتياطي"
        };

        public static readonly Dictionary<string, string> Screens = new()
        {
            ["Purchases.AddSupplier"] = "إضافة مورد", ["Purchases.SuppliersManagement"] = "إدارة الموردين",
            ["Purchases.PurchaseInvoice"] = "فاتورة مشتريات", ["Purchases.PurchaseReturn"] = "مرتجع مشتريات",
            ["Purchases.Management"] = "إدارة المشتريات", ["Purchases.Reports"] = "تقارير المشتريات",
            ["Warehouse.Warehouses"] = "المستودعات", ["Warehouse.ItemCard"] = "بطاقة صنف",
            ["Warehouse.StockBalance"] = "أرصدة المخزون", ["Warehouse.InventoryCount"] = "الجرد",
            ["Warehouse.StockTransfer"] = "تحويل مخزني", ["Warehouse.ItemsManagement"] = "إدارة الأصناف",
            ["Warehouse.Reports"] = "تقارير المستودعات",
            ["Sales.AddCustomer"] = "إضافة عميل", ["Sales.CustomersManagement"] = "إدارة العملاء",
            ["Sales.SalesInvoice"] = "فاتورة مبيعات", ["Sales.QuickSale"] = "بيع سريع",
            ["Sales.SalesReturn"] = "مرتجع مبيعات", ["Sales.Management"] = "إدارة المبيعات", ["Sales.Reports"] = "تقارير المبيعات",
            ["Accounting.ChartOfAccounts"] = "دليل الحسابات", ["Accounting.JournalEntry"] = "قيد يومية",
            ["Accounting.PaymentVoucher"] = "سندات القبض والصرف", ["Accounting.JournalPosting"] = "ترحيل القيود",
            ["Accounting.DocumentsPosting"] = "ترحيل المستندات", ["Accounting.StockPosting"] = "ترحيل المخزون",
            ["Accounting.FinancialReports"] = "التقارير المالية",
            ["Settings.General"] = "الإعدادات العامة", ["Settings.Initialization"] = "إدارة التهيئة",
            ["Settings.Accounting"] = "إعدادات الحسابات", ["Settings.Warehouse"] = "إعدادات المستودعات",
            ["Settings.SalesPurchases"] = "إعدادات المبيعات والمشتريات", ["Settings.UsersPermissions"] = "المستخدمون والصلاحيات",
            ["Settings.AuditLog"] = "سجل العمليات",
            ["Database.Connection"] = "الاتصال بقاعدة البيانات", ["Database.Maintenance"] = "صيانة قاعدة البيانات",
            ["Backup.BackupRestore"] = "نسخ واستعادة", ["Backup.Settings"] = "إعدادات النسخ الاحتياطي"
        };

        public static string ModuleOf(string key) => Modules.TryGetValue(key.Split('.')[0], out var m) ? m : key.Split('.')[0];
        public static string ScreenOf(string key) => Screens.TryGetValue(key, out var s) ? s : key;
    }
}
