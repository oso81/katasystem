using KATASystem_1_0.Core.Models;

namespace KATASystem_1_0.Core.Services
{
    /// <summary>سطر فاتورة شراء كما تدخله الشاشة. الخدمة تعيد حساب كل المبالغ ولا تثق بإجماليات الشاشة.</summary>
    public class PurchaseLineDto
    {
        public int ItemId { get; set; }
        public int ItemUnitId { get; set; }
        public decimal Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal Discount { get; set; }
        public decimal Tax { get; set; }
    }

    public class PurchaseInvoiceDto
    {
        public int Id { get; set; }
        public byte[]? RowVersion { get; set; }
        public DateTime Date { get; set; } = DateTime.Today;
        public int SupplierId { get; set; }
        public int WarehouseId { get; set; }
        public int CurrencyId { get; set; }
        public decimal ExchangeRate { get; set; } = 1m;
        public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Cash;
        public int? CashAccountId { get; set; }
        public string? Reference { get; set; }
        public string? Notes { get; set; }
        public decimal PaidAmount { get; set; }
        public List<PurchaseLineDto> Lines { get; set; } = new();
    }

    public class PurchaseSaveResult
    {
        public int Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public DocumentStatus Status { get; set; }
        public decimal NetTotal { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal RemainingAmount { get; set; }
        public string? JournalNumber { get; set; }
        public byte[]? RowVersion { get; set; }
    }

    /// <summary>القوائم المساعدة لشاشة الفاتورة</summary>
    public class PurchaseLookups
    {
        public List<Supplier> Suppliers { get; set; } = new();
        public List<Warehouse> Warehouses { get; set; } = new();
        public List<Currency> Currencies { get; set; } = new();
        public List<Account> CashBoxes { get; set; } = new();
        public int? DefaultWarehouseId { get; set; }
        public int? BaseCurrencyId { get; set; }
    }

    public class PurchaseFilter
    {
        public int? SupplierId { get; set; }
        public int? WarehouseId { get; set; }
        public PaymentMethod? PaymentMethod { get; set; }
        public DocumentStatus? Status { get; set; }
        public DateTime? Date { get; set; }
    }

    /// <summary>فواتير المشتريات: حفظ مسودة، اعتماد (ترحيل للمخزون والقيد)، عرض، حذف مسودة</summary>
    public interface IPurchaseService
    {
        Task<PurchaseLookups> GetLookupsAsync(CancellationToken ct = default);
        /// <summary>أصناف نشطة مع وحداتها وباركوداتها لإضافتها إلى الفاتورة</summary>
        Task<List<Item>> GetItemChoicesAsync(CancellationToken ct = default);
        Task<string> PeekNextNumberAsync(CancellationToken ct = default);
        Task<List<PurchaseInvoice>> GetInvoicesAsync(PurchaseFilter filter, CancellationToken ct = default);
        Task<PurchaseInvoice?> GetAsync(int id, CancellationToken ct = default);
        /// <summary>أرقام الفواتير مرتبة (للتنقل أول/سابق/تالي/آخر)</summary>
        Task<List<int>> GetIdsAsync(CancellationToken ct = default);
        Task<PurchaseSaveResult> SaveDraftAsync(PurchaseInvoiceDto dto, CancellationToken ct = default);
        /// <summary>يحفظ ويعتمد في معاملة واحدة: يزيد المخزون ويولّد قيداً محاسبياً مرحّلاً</summary>
        Task<PurchaseSaveResult> PostAsync(PurchaseInvoiceDto dto, CancellationToken ct = default);
        Task DeleteDraftAsync(int id, CancellationToken ct = default);
        Task<JournalEntry?> GetJournalAsync(int invoiceId, CancellationToken ct = default);
    }
}
