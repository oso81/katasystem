using KATASystem_1_0.Core.Models;

namespace KATASystem_1_0.Core.Services
{
    /// <summary>سطر مرتجع كما تدخله الشاشة: الصنف والوحدة والكمية فقط. الأسعار والخصم والضريبة والتكلفة تؤخذ من الفاتورة الأصلية.</summary>
    public class PurchaseReturnLineDto
    {
        public int ItemUnitId { get; set; }
        public decimal Quantity { get; set; }
    }

    public class PurchaseReturnDto
    {
        public int Id { get; set; }
        public byte[]? RowVersion { get; set; }
        public DateTime Date { get; set; } = DateTime.Today;
        public int OriginalInvoiceId { get; set; }
        public int WarehouseId { get; set; }
        public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Credit;
        public int? CashAccountId { get; set; }
        public string? Notes { get; set; }
        /// <summary>المبلغ المسترد نقداً (يُستخدم مع آجل فقط؛ النقدي والتحويل يسترد الإجمالي كاملاً)</summary>
        public decimal RefundedAmount { get; set; }
        public List<PurchaseReturnLineDto> Lines { get; set; } = new();
    }

    /// <summary>فاتورة شراء معتمدة تصلح للإرجاع منها (للقائمة)</summary>
    public class ReturnInvoiceOption
    {
        public int Id { get; set; }
        public string InvoiceNumber { get; set; } = string.Empty;
        public DateTime Date { get; set; }
        public decimal NetTotal { get; set; }
        public string DisplayText => $"{InvoiceNumber}  |  {Date:yyyy-MM-dd}  |  {NetTotal.ToAmountString()}";
    }

    public class ReturnableLineInfo
    {
        public int ItemId { get; set; }
        public int ItemUnitId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public string UnitName { get; set; } = string.Empty;
        public string Barcode { get; set; } = string.Empty;
        public decimal BoughtQuantity { get; set; }
        public decimal ReturnedQuantity { get; set; }
        public decimal UnitPrice { get; set; }
        /// <summary>الخصم والضريبة لكل وحدة (للعرض والحساب المبدئي في الشاشة؛ الخدمة تعيد الحساب)</summary>
        public decimal DiscountPerUnit { get; set; }
        public decimal TaxPerUnit { get; set; }
        public decimal Available => BoughtQuantity - ReturnedQuantity;
    }

    public class ReturnableInvoice
    {
        public int InvoiceId { get; set; }
        public string InvoiceNumber { get; set; } = string.Empty;
        public int SupplierId { get; set; }
        public int WarehouseId { get; set; }
        public int CurrencyId { get; set; }
        public decimal ExchangeRate { get; set; } = 1m;
        public List<ReturnableLineInfo> Lines { get; set; } = new();
    }

    /// <summary>مرتجع المشتريات: يحمّل الفاتورة الأصلية، يحفظ مسودة، يعتمد (يُخرج من المخزون ويعكس القيد)</summary>
    public interface IPurchaseReturnService
    {
        Task<List<ReturnInvoiceOption>> GetInvoiceOptionsAsync(int supplierId, CancellationToken ct = default);
        /// <summary>سطور الفاتورة مع ما سبق إرجاعه (المرتجعات المعتمدة فقط)</summary>
        Task<ReturnableInvoice?> GetReturnableAsync(int invoiceId, CancellationToken ct = default);
        Task<string> PeekNextNumberAsync(CancellationToken ct = default);
        Task<PurchaseReturn?> GetAsync(int id, CancellationToken ct = default);
        Task<List<PurchaseReturn>> FindByNumberAsync(string key, CancellationToken ct = default);
        Task<List<int>> GetIdsAsync(CancellationToken ct = default);
        Task<PurchaseSaveResult> SaveDraftAsync(PurchaseReturnDto dto, CancellationToken ct = default);
        Task<PurchaseSaveResult> PostAsync(PurchaseReturnDto dto, CancellationToken ct = default);
        Task DeleteDraftAsync(int id, CancellationToken ct = default);
        Task<JournalEntry?> GetJournalAsync(int returnId, CancellationToken ct = default);
    }
}
