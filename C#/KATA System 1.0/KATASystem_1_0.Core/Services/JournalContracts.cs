using KATASystem_1_0.Core.Models;

namespace KATASystem_1_0.Core.Services
{
    public class JournalLineDto
    {
        public int AccountId { get; set; }
        public int CurrencyId { get; set; }
        public decimal ExchangeRate { get; set; } = 1m;
        /// <summary>المبلغ بعملة السطر (للعملة الأساسية = المحلي)</summary>
        public decimal Debit { get; set; }
        public decimal Credit { get; set; }
        public string? Description { get; set; }
        public int? CustomerId { get; set; }
        public int? SupplierId { get; set; }
    }

    public class JournalDto
    {
        public int Id { get; set; }
        public byte[]? RowVersion { get; set; }
        public DateTime Date { get; set; } = DateTime.Today;
        public string? ReferenceNumber { get; set; }
        public string? Description { get; set; }
        public string? Notes { get; set; }
        public bool IsRecurring { get; set; }
        public List<JournalLineDto> Lines { get; set; } = new();
    }

    public class JournalAccountOption
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public int? CurrencyId { get; set; }
        public override string ToString() => $"{Code} - {Name}";
    }

    public class JournalLookups
    {
        public List<JournalAccountOption> Accounts { get; set; } = new();
        public List<Currency> Currencies { get; set; } = new();
        public List<(int Id, string Code, string Name)> Customers { get; set; } = new();
        public List<(int Id, string Code, string Name)> Suppliers { get; set; } = new();
    }

    public class JournalSaveResult
    {
        public int Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public bool IsPosted { get; set; }
    }

    public class JournalListRow
    {
        public int Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public DateTime Date { get; set; }
        public DocumentType DocumentType { get; set; }
        public string? Description { get; set; }
        public decimal TotalDebit { get; set; }
        public decimal TotalCredit { get; set; }
        public bool IsPosted { get; set; }
        public bool CanUnpost { get; set; }
    }

    /// <summary>القيود اليدوية وترحيلها، والسنوات والفترات المالية. ترحيل القيد أو فكه ممنوع في فترة مقفلة.</summary>
    public interface IJournalService
    {
        Task<JournalLookups> GetLookupsAsync(CancellationToken ct = default);
        Task<string> PeekNumberAsync(CancellationToken ct = default);
        Task<List<int>> GetIdsAsync(CancellationToken ct = default);
        Task<JournalEntry?> GetAsync(int id, CancellationToken ct = default);
        Task<JournalEntry?> FindAsync(string number, CancellationToken ct = default);
        Task<JournalSaveResult> SaveAsync(JournalDto dto, bool post, CancellationToken ct = default);
        Task DeleteDraftAsync(int id, CancellationToken ct = default);

        Task<List<JournalListRow>> ListAsync(DocumentType? type, DateTime? from, DateTime? to, bool? posted, CancellationToken ct = default);
        /// <summary>يرحّل القيود اليدوية غير المرحلة. يرجع عدد المرحّل، وأسباب ما تعذر.</summary>
        Task<(int Done, List<string> Failed)> PostAsync(IEnumerable<int> ids, CancellationToken ct = default);
        /// <summary>يفك ترحيل القيود اليدوية فقط (القيود الآلية تُعكس بمستنداتها)</summary>
        Task<(int Done, List<string> Failed)> UnpostAsync(IEnumerable<int> ids, CancellationToken ct = default);

        /// <summary>الفترات المالية؛ تُنشأ فترات السنة الحالية تلقائياً عند أول طلب</summary>
        Task<List<FiscalPeriod>> GetPeriodsAsync(CancellationToken ct = default);
        Task SetPeriodClosedAsync(int periodId, bool closed, CancellationToken ct = default);
        Task SetYearClosedAsync(int yearId, bool closed, CancellationToken ct = default);
        /// <summary>ينشئ فترات السنة الميلادية المطلوبة (12 شهراً) إن لم توجد. يرجع false إن كانت موجودة.</summary>
        Task<bool> CreateYearAsync(int year, CancellationToken ct = default);
    }
}
