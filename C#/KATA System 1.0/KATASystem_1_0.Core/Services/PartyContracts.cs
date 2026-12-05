using KATASystem_1_0.Core.Models;

namespace KATASystem_1_0.Core.Services
{
    /// <summary>نتيجة حفظ طرف (مورد/عميل): المعرف + الحساب المرتبط + تنبيه اختياري (مثلاً تعذر إنشاء الحساب تلقائياً)</summary>
    public class PartySaveResult
    {
        public int Id { get; set; }
        public int? AccountId { get; set; }
        public string? AccountNumber { get; set; }
        public string? Warning { get; set; }
    }

    /// <summary>الموردون: قائمة وحفظ (إضافة/تعديل مع ربط أو إنشاء حساب تلقائي) وحذف محمي بالمراجع</summary>
    public interface ISupplierService
    {
        Task<List<Supplier>> GetAllAsync(CancellationToken ct = default);
        Task<Supplier?> GetAsync(int id, CancellationToken ct = default);
        /// <summary>الحسابات الفرعية النشطة المتاحة للربط (لكومبو بطاقة المورد)</summary>
        Task<List<Account>> GetLinkableAccountsAsync(CancellationToken ct = default);
        Task<PartySaveResult> SaveAsync(Supplier input, CancellationToken ct = default);
        Task DeleteAsync(int id, CancellationToken ct = default);
    }

    /// <summary>العملاء: قائمة وحفظ (إضافة/تعديل مع ربط أو إنشاء حساب تلقائي) وحذف محمي بالمراجع</summary>
    public interface ICustomerService
    {
        Task<List<Customer>> GetAllAsync(CancellationToken ct = default);
        Task<Customer?> GetAsync(int id, CancellationToken ct = default);
        /// <summary>الحسابات الفرعية النشطة المتاحة للربط (لكومبو بطاقة العميل)</summary>
        Task<List<Account>> GetLinkableAccountsAsync(CancellationToken ct = default);
        Task<PartySaveResult> SaveAsync(Customer input, CancellationToken ct = default);
        Task DeleteAsync(int id, CancellationToken ct = default);
    }
}
