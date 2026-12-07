using System.ComponentModel.DataAnnotations;

namespace KATASystem_1_0.Core.Models
{
    // ===== الدفعة 6: المستندات (فواتير، مرتجعات، سندات، تحويل، جرد) والقيود =====

    /// <summary>أساس رأس الفاتورة/المرتجع (غير مربوط بجدول بحد ذاته، كل نوع له جدوله)</summary>
    public abstract class TradeDocument
    {
        /// <summary>رمز التزامن (يمنع ضياع تعديل مستخدم عند تعديل نفس السجل من مستخدم آخر)</summary>
        public byte[]? RowVersion { get; set; }
        public int Id { get; set; }
        [MaxLength(30)] public string DocumentNumber { get; set; } = string.Empty;
        public DateTime DocumentDate { get; set; } = DateTime.Today;
        public int WarehouseId { get; set; }
        public Warehouse Warehouse { get; set; } = null!;
        public int CurrencyId { get; set; }
        public Currency Currency { get; set; } = null!;
        public decimal ExchangeRate { get; set; } = 1m;
        public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.Cash;
        public int? CashAccountId { get; set; }                  // الصندوق / البنك
        public Account? CashAccount { get; set; }
        public DocumentStatus Status { get; set; } = DocumentStatus.Draft;
        [MaxLength(500)] public string? Description { get; set; } // البيان
        public string? Notes { get; set; }
        public decimal SubTotal { get; set; }                    // قبل الخصم
        public decimal TotalDiscount { get; set; }
        public decimal TotalTax { get; set; }
        public decimal NetTotal { get; set; }                    // الإجمالي النهائي
        public decimal PaidAmount { get; set; }
        public decimal RemainingAmount { get; set; }
        public int? JournalEntryId { get; set; }
        public JournalEntry? JournalEntry { get; set; }
        public int? CreatedByUserId { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime? UpdatedAt { get; set; }
    }

    public abstract class TradeLine
    {
        public int Id { get; set; }
        public int ItemId { get; set; }
        public Item Item { get; set; } = null!;
        public int ItemUnitId { get; set; }
        public ItemUnit ItemUnit { get; set; } = null!;
        public decimal Quantity { get; set; }
        /// <summary>معامل تحويل الوحدة وقت المستند (يُنسخ من ItemUnit ويبقى ثابتاً حتى لو تغيّر لاحقاً)</summary>
        public decimal ConversionFactor { get; set; } = 1m;
        /// <summary>الكمية بالوحدة الأساسية = Quantity × ConversionFactor (ثابتة وقت المستند)</summary>
        public decimal BaseQuantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal LineTotal { get; set; }
    }

    // ---------- المشتريات ----------
    public class PurchaseInvoice : TradeDocument
    {
        public int SupplierId { get; set; }
        public Supplier Supplier { get; set; } = null!;
        [MaxLength(50)] public string? Reference { get; set; }
        public List<PurchaseInvoiceLine> Lines { get; set; } = new();
    }
    public class PurchaseInvoiceLine : TradeLine
    {
        /// <summary>تكلفة الوحدة الأساسية وقت المستند (ثابتة، لحساب التكلفة والربح لاحقاً)</summary>
        public decimal UnitCost { get; set; }
        public int PurchaseInvoiceId { get; set; }
        public PurchaseInvoice PurchaseInvoice { get; set; } = null!;
        public decimal ReceivedQuantity { get; set; }
    }

    public class PurchaseReturn : TradeDocument
    {
        public int SupplierId { get; set; }
        public Supplier Supplier { get; set; } = null!;
        public int? OriginalInvoiceId { get; set; }
        public PurchaseInvoice? OriginalInvoice { get; set; }
        public List<PurchaseReturnLine> Lines { get; set; } = new();
    }
    public class PurchaseReturnLine : TradeLine
    {
        /// <summary>تكلفة الوحدة الأساسية وقت المستند (ثابتة، لحساب التكلفة والربح لاحقاً)</summary>
        public decimal UnitCost { get; set; }
        public int PurchaseReturnId { get; set; }
        public PurchaseReturn PurchaseReturn { get; set; } = null!;
    }

    // ---------- المبيعات ----------
    public class SalesInvoice : TradeDocument
    {
        public int? CustomerId { get; set; }                     // بيع سريع ممكن بدون عميل
        public Customer? Customer { get; set; }
        public SalesInvoiceType InvoiceType { get; set; } = SalesInvoiceType.Normal;
        public bool IsOnHold { get; set; }                       // تعليق (بيع سريع)
        public decimal ReceivedAmount { get; set; }              // المبلغ المستلم
        public decimal ChangeAmount { get; set; }                // الباقي للعميل
        public List<SalesInvoiceLine> Lines { get; set; } = new();
    }
    public class SalesInvoiceLine : TradeLine
    {
        public int SalesInvoiceId { get; set; }
        public SalesInvoice SalesInvoice { get; set; } = null!;
        public decimal UnitCost { get; set; }                    // تكلفة الوحدة وقت البيع (للربح)
    }

    public class SalesReturn : TradeDocument
    {
        public int? CustomerId { get; set; }
        public Customer? Customer { get; set; }
        public int? OriginalInvoiceId { get; set; }
        public SalesInvoice? OriginalInvoice { get; set; }
        public decimal RefundedAmount { get; set; }              // المبلغ المعاد
        public List<SalesReturnLine> Lines { get; set; } = new();
    }
    public class SalesReturnLine : TradeLine
    {
        /// <summary>تكلفة الوحدة الأساسية وقت المستند (ثابتة، لحساب التكلفة والربح لاحقاً)</summary>
        public decimal UnitCost { get; set; }
        public int SalesReturnId { get; set; }
        public SalesReturn SalesReturn { get; set; } = null!;
    }

    // ---------- السندات ----------
    public class Voucher
    {
        /// <summary>رمز التزامن (يمنع ضياع تعديل مستخدم عند تعديل نفس السجل من مستخدم آخر)</summary>
        public byte[]? RowVersion { get; set; }
        public int Id { get; set; }
        public VoucherType VoucherType { get; set; }
        [MaxLength(30)] public string DocumentNumber { get; set; } = string.Empty;
        public DateTime VoucherDate { get; set; } = DateTime.Today;
        public int CashAccountId { get; set; }                   // الصندوق / البنك
        public Account CashAccount { get; set; } = null!;
        public int CurrencyId { get; set; }
        public Currency Currency { get; set; } = null!;
        public decimal ExchangeRate { get; set; } = 1m;
        public BeneficiaryType BeneficiaryType { get; set; }
        public int? CustomerId { get; set; }
        public Customer? Customer { get; set; }
        public int? SupplierId { get; set; }
        public Supplier? Supplier { get; set; }
        public int? AccountId { get; set; }
        public Account? Account { get; set; }
        [MaxLength(150)] public string? BeneficiaryName { get; set; }
        [MaxLength(150)] public string? ReceiverName { get; set; }
        public decimal Amount { get; set; }
        public VoucherPaymentMethod PaymentMethod { get; set; }
        [MaxLength(500)] public string? Description { get; set; }
        public string? Notes { get; set; }
        public DocumentStatus Status { get; set; } = DocumentStatus.Draft;
        public int? JournalEntryId { get; set; }
        public JournalEntry? JournalEntry { get; set; }
        public int? CreatedByUserId { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        /// <summary>عند عكس السند المعتمد: قيد العكس وتاريخه وسببه (السند نفسه لا يُعدّل ولا يُحذف)</summary>
        public int? ReversalJournalEntryId { get; set; }
        public JournalEntry? ReversalJournalEntry { get; set; }
        public DateTime? CancelledAt { get; set; }
        [MaxLength(300)] public string? CancelReason { get; set; }
        public List<VoucherAllocation> Allocations { get; set; } = new();
    }

    /// <summary>تخصيص جزء من سند قبض/صرف على فاتورة مفتوحة (بيع لسند القبض، شراء لسند الصرف). المتبقي بلا تخصيص يبقى دفعة على الحساب.</summary>
    public class VoucherAllocation
    {
        public int Id { get; set; }
        public int VoucherId { get; set; }
        public Voucher Voucher { get; set; } = null!;
        public int? SalesInvoiceId { get; set; }
        public SalesInvoice? SalesInvoice { get; set; }
        public int? PurchaseInvoiceId { get; set; }
        public PurchaseInvoice? PurchaseInvoice { get; set; }
        public decimal Amount { get; set; }
    }

    // ---------- التحويل والجرد ----------
    public class StockTransfer
    {
        /// <summary>رمز التزامن (يمنع ضياع تعديل مستخدم عند تعديل نفس السجل من مستخدم آخر)</summary>
        public byte[]? RowVersion { get; set; }
        public int Id { get; set; }
        [MaxLength(30)] public string DocumentNumber { get; set; } = string.Empty;
        public DateTime TransferDate { get; set; } = DateTime.Today;
        public int FromWarehouseId { get; set; }
        public Warehouse FromWarehouse { get; set; } = null!;
        public int ToWarehouseId { get; set; }
        public Warehouse ToWarehouse { get; set; } = null!;
        public string? Notes { get; set; }
        public DocumentStatus Status { get; set; } = DocumentStatus.Draft;
        public int? JournalEntryId { get; set; }
        public JournalEntry? JournalEntry { get; set; }
        public int? CreatedByUserId { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public List<StockTransferLine> Lines { get; set; } = new();
    }
    public class StockTransferLine
    {
        public int Id { get; set; }
        public int StockTransferId { get; set; }
        public StockTransfer StockTransfer { get; set; } = null!;
        public int ItemId { get; set; }
        public Item Item { get; set; } = null!;
        public int ItemUnitId { get; set; }
        public ItemUnit ItemUnit { get; set; } = null!;
        public decimal Quantity { get; set; }
        public decimal ConversionFactor { get; set; } = 1m;
        public decimal NetQuantity { get; set; }                 // الصافي بالوحدة الأساسية
        [MaxLength(200)] public string? Notes { get; set; }
    }

    public class InventoryCount
    {
        /// <summary>رمز التزامن (يمنع ضياع تعديل مستخدم عند تعديل نفس السجل من مستخدم آخر)</summary>
        public byte[]? RowVersion { get; set; }
        public int Id { get; set; }
        [MaxLength(30)] public string DocumentNumber { get; set; } = string.Empty;
        public DateTime CountDate { get; set; } = DateTime.Today;
        public int WarehouseId { get; set; }
        public Warehouse Warehouse { get; set; } = null!;
        public string? Notes { get; set; }
        public DocumentStatus Status { get; set; } = DocumentStatus.Draft;
        public int? JournalEntryId { get; set; }
        public JournalEntry? JournalEntry { get; set; }
        public int? CreatedByUserId { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public List<InventoryCountLine> Lines { get; set; } = new();
    }
    public class InventoryCountLine
    {
        public int Id { get; set; }
        public int InventoryCountId { get; set; }
        public InventoryCount InventoryCount { get; set; } = null!;
        public int ItemId { get; set; }
        public Item Item { get; set; } = null!;
        public int ItemUnitId { get; set; }
        public ItemUnit ItemUnit { get; set; } = null!;
        public decimal SystemQuantity { get; set; }              // الكمية الحالية
        public decimal ActualQuantity { get; set; }              // الكمية الفعلية
        public decimal Difference { get; set; }
        [MaxLength(200)] public string? Notes { get; set; }
    }

    // ---------- القيود المحاسبية ----------
    public class JournalEntry
    {
        /// <summary>رمز التزامن (يمنع ضياع تعديل مستخدم عند تعديل نفس السجل من مستخدم آخر)</summary>
        public byte[]? RowVersion { get; set; }
        public int Id { get; set; }
        [MaxLength(30)] public string DocumentNumber { get; set; } = string.Empty;
        public DateTime EntryDate { get; set; } = DateTime.Today;
        public DocumentType DocumentType { get; set; } = DocumentType.Manual;
        public int? SourceDocumentId { get; set; }               // رقم المستند المصدر (فاتورة/سند...)
        [MaxLength(50)] public string? ReferenceNumber { get; set; }
        [MaxLength(500)] public string? Description { get; set; }
        public string? Notes { get; set; }
        public bool IsPosted { get; set; }                       // مرحّل
        public bool IsRecurring { get; set; }                    // قيد دوري
        public decimal TotalDebit { get; set; }
        public decimal TotalCredit { get; set; }
        public int? CreatedByUserId { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public List<JournalEntryLine> Lines { get; set; } = new();
    }

    public class JournalEntryLine
    {
        public int Id { get; set; }
        public int JournalEntryId { get; set; }
        public JournalEntry JournalEntry { get; set; } = null!;
        public int AccountId { get; set; }
        public Account Account { get; set; } = null!;
        public int CurrencyId { get; set; }
        public Currency Currency { get; set; } = null!;
        public decimal ExchangeRate { get; set; } = 1m;
        public decimal DebitLocal { get; set; }
        public decimal DebitForeign { get; set; }
        public decimal CreditLocal { get; set; }
        public decimal CreditForeign { get; set; }
        public int? CustomerId { get; set; }
        public Customer? Customer { get; set; }
        public int? SupplierId { get; set; }
        public Supplier? Supplier { get; set; }
        [MaxLength(500)] public string? Description { get; set; }
    }
}
