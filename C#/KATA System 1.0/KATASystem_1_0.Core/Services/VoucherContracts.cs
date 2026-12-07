using KATASystem_1_0.Core.Models;

namespace KATASystem_1_0.Core.Services
{
    public enum PartyKind { Customer = 1, Supplier = 2 }

    public class VoucherAllocationDto
    {
        public int InvoiceId { get; set; }
        public decimal Amount { get; set; }
    }

    /// <summary>سند قبض (من عميل) أو صرف (إلى مورد). الخدمة تعيد التحقق من كل شيء ولا تثق بأرقام الشاشة.</summary>
    public class VoucherDto
    {
        public int Id { get; set; }
        public byte[]? RowVersion { get; set; }
        public VoucherType Type { get; set; } = VoucherType.Receipt;
        public DateTime Date { get; set; } = DateTime.Today;
        public int PartyId { get; set; }
        public int CashAccountId { get; set; }
        public int CurrencyId { get; set; }
        public decimal ExchangeRate { get; set; } = 1m;
        public decimal Amount { get; set; }
        public VoucherPaymentMethod PaymentMethod { get; set; } = VoucherPaymentMethod.Cash;
        public string? ReceiverName { get; set; }
        public string? Notes { get; set; }
        /// <summary>ملاحظة السند (حقل منفصل عن البيان)</summary>
        public string? Remarks { get; set; }
        /// <summary>تخصيص على فواتير مفتوحة. المتبقي من المبلغ بلا تخصيص يبقى دفعة على حساب الطرف.</summary>
        public List<VoucherAllocationDto> Allocations { get; set; } = new();
    }

    public class PartyOption
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public override string ToString() => Name;
    }

    public class VoucherLookups
    {
        public List<PartyOption> Parties { get; set; } = new();
        public List<Account> CashBoxes { get; set; } = new();
        public List<Currency> Currencies { get; set; } = new();
        public int? BaseCurrencyId { get; set; }
    }

    /// <summary>فاتورة مفتوحة (معتمدة وعليها متبقٍ) يمكن تخصيص سند عليها</summary>
    public class OpenInvoiceInfo
    {
        public int Id { get; set; }
        public string Number { get; set; } = string.Empty;
        public DateTime Date { get; set; }
        public decimal NetTotal { get; set; }
        public decimal Remaining { get; set; }
        public int CurrencyId { get; set; }
        public decimal ExchangeRate { get; set; } = 1m;
    }

    public class VoucherSaveResult
    {
        public int Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public DocumentStatus Status { get; set; }
        public string? JournalNumber { get; set; }
        public byte[]? RowVersion { get; set; }
        /// <summary>تحذيرات غير مانعة (مثل: رصيد الصندوق صار سالباً)</summary>
        public List<string> Warnings { get; set; } = new();
    }

    /// <summary>سندات القبض والصرف: مسودة، اعتماد (قيد + تخصيص على الفواتير)، عكس سند معتمد بقيد عكسي. المعتمد لا يعدل ولا يحذف.</summary>
    public interface IVoucherService
    {
        Task<VoucherLookups> GetLookupsAsync(VoucherType type, CancellationToken ct = default);
        Task<List<OpenInvoiceInfo>> GetOpenInvoicesAsync(VoucherType type, int partyId, CancellationToken ct = default);
        Task<string> PeekNextNumberAsync(VoucherType type, CancellationToken ct = default);
        Task<Voucher?> GetAsync(int id, CancellationToken ct = default);
        Task<List<Voucher>> FindByNumberAsync(string key, CancellationToken ct = default);
        Task<List<int>> GetIdsAsync(VoucherType type, CancellationToken ct = default);
        Task<VoucherSaveResult> SaveDraftAsync(VoucherDto dto, CancellationToken ct = default);
        Task<VoucherSaveResult> PostAsync(VoucherDto dto, CancellationToken ct = default);
        Task DeleteDraftAsync(int id, CancellationToken ct = default);
        Task<VoucherSaveResult> ReverseAsync(int id, string reason, CancellationToken ct = default);
        Task<JournalEntry?> GetJournalAsync(int voucherId, bool reversal = false, CancellationToken ct = default);
    }

    public class StatementLine
    {
        public DateTime Date { get; set; }
        public string DocumentType { get; set; } = string.Empty;
        public string DocumentNumber { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        /// <summary>مدين / دائن كما في الدفاتر (بالعملة المحلية)</summary>
        public decimal Debit { get; set; }
        public decimal Credit { get; set; }
        /// <summary>الرصيد الجاري بإشارة الطرف: للعميل موجب = عليه لنا، وللمورد موجب = له علينا</summary>
        public decimal Balance { get; set; }
    }

    public class PartyStatement
    {
        public PartyKind Kind { get; set; }
        public string PartyName { get; set; } = string.Empty;
        public decimal OpeningBalance { get; set; }
        public decimal TotalDebit { get; set; }
        public decimal TotalCredit { get; set; }
        public decimal ClosingBalance { get; set; }
        public List<StatementLine> Lines { get; set; } = new();
    }

    /// <summary>أرصدة العملاء والموردين وكشف الحساب. المصدر الوحيد للرصيد: القيود المرحّلة على حساب الطرف + رصيده الافتتاحي.</summary>
    public interface IPartyLedgerService
    {
        /// <summary>كل الأرصدة باستعلام واحد (لا استعلام لكل صف)</summary>
        Task<Dictionary<int, decimal>> GetBalancesAsync(PartyKind kind, CancellationToken ct = default);
        Task<decimal> GetBalanceAsync(PartyKind kind, int partyId, CancellationToken ct = default);
        Task<PartyStatement> GetStatementAsync(PartyKind kind, int partyId, DateTime? from, DateTime? to, CancellationToken ct = default);
        Task<List<PartyOption>> GetPartiesAsync(PartyKind kind, CancellationToken ct = default);
    }
}
