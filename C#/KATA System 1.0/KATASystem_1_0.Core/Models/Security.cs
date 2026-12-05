using System.ComponentModel.DataAnnotations;

namespace KATASystem_1_0.Core.Models
{
    // ===== الدفعة 2: المستخدمون والصلاحيات =====

    public class User
    {
        public int Id { get; set; }
        [MaxLength(50)] public string UserName { get; set; } = string.Empty;
        [MaxLength(150)] public string FullName { get; set; } = string.Empty;
        /// <summary>الصيغة: PBKDF2$التكرارات$salt(base64)$hash(base64) - لا تخزن كلمة المرور نصاً أبداً</summary>
        [MaxLength(300)] public string PasswordHash { get; set; } = string.Empty;
        [MaxLength(30)] public string? Phone { get; set; }
        public bool IsActive { get; set; } = true;
        public bool MustChangePassword { get; set; }
        public DateTime? LastLoginAt { get; set; }
        public int FailedLoginCount { get; set; }
        public DateTime? LockedUntil { get; set; }
        /// <summary>آخر تغيير لكلمة المرور (للإلزام بالتغيير الدوري). null = لم تتغير منذ الإنشاء</summary>
        public DateTime? PasswordChangedAt { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public List<UserRole> UserRoles { get; set; } = new();
    }

    public class Role
    {
        public int Id { get; set; }
        [MaxLength(100)] public string Name { get; set; } = string.Empty;
        [MaxLength(300)] public string? Description { get; set; }
        public bool IsSystem { get; set; }   // دور النظام لا يُحذف

        public List<RolePermission> Permissions { get; set; } = new();
        public List<UserRole> UserRoles { get; set; } = new();
    }

    public class UserRole
    {
        public int UserId { get; set; }
        public User User { get; set; } = null!;
        public int RoleId { get; set; }
        public Role Role { get; set; } = null!;
    }

    /// <summary>مصفوفة الصلاحيات: دور + شاشة + (عرض، إضافة، تعديل، حذف، طباعة، ترحيل)</summary>
    public class RolePermission
    {
        public int Id { get; set; }
        public int RoleId { get; set; }
        public Role Role { get; set; } = null!;
        [MaxLength(100)] public string ScreenKey { get; set; } = string.Empty;
        public bool CanView { get; set; }
        public bool CanAdd { get; set; }
        public bool CanEdit { get; set; }
        public bool CanDelete { get; set; }
        public bool CanPrint { get; set; }
        public bool CanPost { get; set; }
        /// <summary>رؤية تكلفة الصنف والربح (مثلاً الكاشير لا يراها)</summary>
        public bool CanViewCost { get; set; }
    }

    /// <summary>مفاتيح الشاشات الثابتة المستخدمة في الصلاحيات (قسم.شاشة)</summary>
    public static class ScreenKeys
    {
        public static readonly string[] All =
        {
            "Purchases.AddSupplier", "Purchases.SuppliersManagement", "Purchases.PurchaseInvoice", "Purchases.PurchaseReturn", "Purchases.Management", "Purchases.Reports",
            "Warehouse.Warehouses", "Warehouse.ItemCard", "Warehouse.StockBalance", "Warehouse.InventoryCount", "Warehouse.StockTransfer", "Warehouse.ItemsManagement", "Warehouse.Reports",
            "Sales.AddCustomer", "Sales.CustomersManagement", "Sales.SalesInvoice", "Sales.QuickSale", "Sales.SalesReturn", "Sales.Management", "Sales.Reports",
            "Accounting.ChartOfAccounts", "Accounting.JournalEntry", "Accounting.PaymentVoucher", "Accounting.JournalPosting", "Accounting.DocumentsPosting", "Accounting.StockPosting", "Accounting.FinancialReports",
            "Settings.General", "Settings.Initialization", "Settings.Accounting", "Settings.Warehouse", "Settings.SalesPurchases", "Settings.UsersPermissions", "Settings.AuditLog",
            "Database.Connection", "Database.Maintenance",
            "Backup.BackupRestore", "Backup.Settings"
        };
    }
}
