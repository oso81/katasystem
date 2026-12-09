using KATASystem_1_0.Core.Models;

namespace KATASystem_1_0.Core.Services
{
    /// <summary>سطر فاتورة بيع كما تدخله الشاشة. الخدمة تعيد حساب كل المبالغ والتكلفة ولا تثق بأرقام الشاشة.</summary>
    public class SalesLineDto
    {
        public int ItemId { get; set; }
        public int ItemUnitId { get; set; }
        public decimal Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal Discount { get; set; }
        public decimal Tax { get; set; }
    }

    public class SalesInvoiceDto
    {
        public int Id { get; set; }
        public byte[]? RowVersion { get; set; }
        public SalesInvoiceType InvoiceType { get; set; } = SalesInvoiceType.Normal;
        public DateTime Date { get; set; } = DateTime.Today;
        /// <summary>العميل: إلزامي للآجل وللفاتورة العادية، اختياري للبيع السريع نقداً</summary>
        public int? CustomerId { get; set; }
        public int WarehouseId { get; set; }
        public int CurrencyId { get; set; }
        public decimal ExchangeRate { get; set; } = 1m;
        public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Cash;
        public int? CashAccountId { get; set; }
        public string? Notes { get; set; }
        /// <summary>المبلغ المستلم. نقدي وتحويل: الإجمالي كاملاً. آجل: المبلغ المكتوب (المقدم).</summary>
        public decimal PaidAmount { get; set; }
        /// <summary>تعليق الفاتورة (بيع سريع): تُحفظ مسودة دون أي أثر على المخزون أو الحسابات</summary>
        public bool IsOnHold { get; set; }
        public List<SalesLineDto> Lines { get; set; } = new();
    }

    public class SalesSaveResult
    {
        public int Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public DocumentStatus Status { get; set; }
        public decimal NetTotal { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal RemainingAmount { get; set; }
        public string? JournalNumber { get; set; }
        public byte[]? RowVersion { get; set; }
        /// <summary>تحذيرات لا تمنع الحفظ (رصيد سالب، بيع تحت التكلفة، تجاوز الحد الائتماني)</summary>
        public List<string> Warnings { get; set; } = new();
    }

    public class SalesLookups
    {
        public List<Customer> Customers { get; set; } = new();
        public List<Warehouse> Warehouses { get; set; } = new();
        public List<Currency> Currencies { get; set; } = new();
        public List<Account> CashBoxes { get; set; } = new();
        public int? DefaultWarehouseId { get; set; }
        public int? BaseCurrencyId { get; set; }
    }

    public class SalesFilter
    {
        public int? CustomerId { get; set; }
        public int? WarehouseId { get; set; }
        public PaymentMethod? PaymentMethod { get; set; }
        public DocumentStatus? Status { get; set; }
        public SalesInvoiceType? InvoiceType { get; set; }
        public bool? OnHold { get; set; }
        public DateTime? Date { get; set; }
    }

    /// <summary>فواتير المبيعات والبيع السريع: مسودة، اعتماد (إخراج من المخزون وقيد الإيراد والتكلفة)، عرض، حذف مسودة.
    /// البيع لا يُمنع عند نقص الرصيد أو تحت التكلفة، بل تُرجع الخدمة تحذيرات فقط (قرار المستخدم).</summary>
    public interface ISalesService
    {
        Task<SalesLookups> GetLookupsAsync(SalesInvoiceType type, CancellationToken ct = default);
        Task<List<Item>> GetItemChoicesAsync(SalesInvoiceType type, CancellationToken ct = default);
        Task<string> PeekNextNumberAsync(CancellationToken ct = default);
        Task<List<SalesInvoice>> GetInvoicesAsync(SalesFilter filter, CancellationToken ct = default);
        Task<SalesInvoice?> GetAsync(int id, CancellationToken ct = default);
        Task<List<int>> GetIdsAsync(SalesInvoiceType type, CancellationToken ct = default);
        /// <summary>تحذيرات مسبقة دون حفظ (رصيد المخزون والتكلفة والحد الائتماني)</summary>
        Task<List<string>> CheckWarningsAsync(SalesInvoiceDto dto, CancellationToken ct = default);
        Task<SalesSaveResult> SaveDraftAsync(SalesInvoiceDto dto, CancellationToken ct = default);
        Task<SalesSaveResult> PostAsync(SalesInvoiceDto dto, CancellationToken ct = default);
        Task DeleteDraftAsync(int id, CancellationToken ct = default);
        Task<JournalEntry?> GetJournalAsync(int invoiceId, CancellationToken ct = default);
    }

    // ---------- مرتجع المبيعات ----------
    public class SalesReturnLineDto
    {
        public int ItemUnitId { get; set; }
        public decimal Quantity { get; set; }
    }

    public class SalesReturnDto
    {
        public int Id { get; set; }
        public byte[]? RowVersion { get; set; }
        public DateTime Date { get; set; } = DateTime.Today;
        public int OriginalInvoiceId { get; set; }
        public int WarehouseId { get; set; }
        public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Credit;
        public int? CashAccountId { get; set; }
        public string? Notes { get; set; }
        /// <summary>المبلغ المعاد نقداً للعميل (مع آجل فقط؛ نقدي وتحويل يعيدان الإجمالي كاملاً)</summary>
        public decimal RefundedAmount { get; set; }
        public List<SalesReturnLineDto> Lines { get; set; } = new();
    }

    public class SalesReturnInvoiceOption
    {
        public int Id { get; set; }
        public string InvoiceNumber { get; set; } = string.Empty;
        public DateTime Date { get; set; }
        public decimal NetTotal { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string DisplayText => $"{InvoiceNumber}  |  {Date:yyyy-MM-dd}  |  {NetTotal.ToAmountString()}";
    }

    public class SalesReturnableLineInfo
    {
        public int ItemId { get; set; }
        public int ItemUnitId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public string UnitName { get; set; } = string.Empty;
        public string Barcode { get; set; } = string.Empty;
        public decimal SoldQuantity { get; set; }
        public decimal ReturnedQuantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal DiscountPerUnit { get; set; }
        public decimal TaxPerUnit { get; set; }
        public decimal Available => SoldQuantity - ReturnedQuantity;
    }

    public class SalesReturnableInvoice
    {
        public int InvoiceId { get; set; }
        public string InvoiceNumber { get; set; } = string.Empty;
        public int? CustomerId { get; set; }
        public int WarehouseId { get; set; }
        public int CurrencyId { get; set; }
        public decimal ExchangeRate { get; set; } = 1m;
        public List<SalesReturnableLineInfo> Lines { get; set; } = new();
    }

    public interface ISalesReturnService
    {
        /// <summary>فواتير بيع معتمدة (لعميل محدد، أو كلها إن لم يُحدد)</summary>
        Task<List<SalesReturnInvoiceOption>> GetInvoiceOptionsAsync(int? customerId, CancellationToken ct = default);
        Task<SalesReturnableInvoice?> GetReturnableAsync(int invoiceId, CancellationToken ct = default);
        Task<string> PeekNextNumberAsync(CancellationToken ct = default);
        Task<SalesReturn?> GetAsync(int id, CancellationToken ct = default);
        Task<List<SalesReturn>> FindByNumberAsync(string key, CancellationToken ct = default);
        Task<List<int>> GetIdsAsync(CancellationToken ct = default);
        Task<SalesSaveResult> SaveDraftAsync(SalesReturnDto dto, CancellationToken ct = default);
        Task<SalesSaveResult> PostAsync(SalesReturnDto dto, CancellationToken ct = default);
        Task DeleteDraftAsync(int id, CancellationToken ct = default);
        Task<JournalEntry?> GetJournalAsync(int returnId, CancellationToken ct = default);
    }
}
