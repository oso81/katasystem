using System.ComponentModel.DataAnnotations;

namespace KATASystem_1_0.Core.Models
{
    // ===== الدفعة 3: دليل الحسابات =====

    public class Account
    {
        /// <summary>رمز التزامن (يمنع ضياع تعديل مستخدم عند تعديل نفس السجل من مستخدم آخر)</summary>
        public byte[]? RowVersion { get; set; }
        public int Id { get; set; }
        [MaxLength(30)] public string AccountNumber { get; set; } = string.Empty;
        [MaxLength(200)] public string Name { get; set; } = string.Empty;
        public int? ParentId { get; set; }
        public Account? Parent { get; set; }
        public int Level { get; set; } = 1;                       // الرتبة
        public AccountType AccountType { get; set; }              // رئيسي / فرعي
        public AccountCategory Category { get; set; }             // التصنيف
        public FinalReportType FinalReport { get; set; }          // التقرير الختامي
        public AccountNature Nature { get; set; }                 // مدين / دائن
        public int? CurrencyId { get; set; }
        /// <summary>حساب موقوف لا يظهر في اختيار الحسابات الجديدة (لا يُحذف لأن له حركات)</summary>
        public bool IsActive { get; set; } = true;
        public Currency? Currency { get; set; }
        public decimal MinBalance { get; set; }
        public decimal MaxBalance { get; set; }
        public decimal OpeningBalance { get; set; }
        public bool IsSuspended { get; set; }                     // توقيف الحساب
        public bool IsLinked { get; set; }                        // مرتبط بعميل/مورد/صندوق (يمنع الحذف)
        public DateTime CreatedAt { get; set; } = DateTime.Now;
    }

    /// <summary>صف واحد (Id = 1): الحسابات الافتراضية المستخدمة في الترحيل التلقائي</summary>
    public class AccountingSetting
    {
        public int Id { get; set; }
        public int? CashAccountId { get; set; }
        public int? BankAccountId { get; set; }
        public int? CustomersAccountId { get; set; }
        public int? SuppliersAccountId { get; set; }
        public int? InventoryAccountId { get; set; }
        public int? SalesAccountId { get; set; }
        public int? SalesReturnAccountId { get; set; }
        public int? SalesDiscountAccountId { get; set; }
        public int? PurchaseDiscountAccountId { get; set; }
        public int? CostOfGoodsSoldAccountId { get; set; }
        public int? InputTaxAccountId { get; set; }
        public int? OutputTaxAccountId { get; set; }
        public int? InventoryAdjustmentAccountId { get; set; }
    }
}
