using KATASystem_1_0.Core.Models;

namespace KATASystem_1_0.Core.Services
{
    public record DocumentPostingKey(DocumentType DocumentType, int Id);

    public class DocumentPostingFilter
    {
        /// <summary>الكل / المشتريات / المبيعات</summary>
        public string? OperationGroup { get; set; }
        public DocumentType? DocumentType { get; set; }
        public DocumentStatus? Status { get; set; }
        public bool? PostedOnly { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
    }

    public class DocumentPostingRow
    {
        public int Id { get; set; }
        public DocumentType DocumentType { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public DateTime DocumentDate { get; set; }
        public string PartyName { get; set; } = string.Empty;
        public string WarehouseName { get; set; } = string.Empty;
        public decimal TotalAmount { get; set; }
        public DocumentStatus RawStatus { get; set; }
        public string Status { get; set; } = string.Empty;
        public int? JournalEntryId { get; set; }
        public bool CanPost => RawStatus == DocumentStatus.Draft;
    }

    public class StockPostingFilter
    {
        /// <summary>الكل / تحويل مخزني / جرد مخزني / حركات الفواتير</summary>
        public string? MovementCategory { get; set; }
        public int? WarehouseId { get; set; }
        public DocumentType? DocumentType { get; set; }
        public bool? PostedOnly { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
    }

    public class StockMovementPostingRow
    {
        public int DocumentId { get; set; }
        public DocumentType DocumentType { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public DateTime MovementDate { get; set; }
        public string WarehouseName { get; set; } = string.Empty;
        public string ItemName { get; set; } = string.Empty;
        public decimal Quantity { get; set; }
        public string UnitName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public bool IsPosted { get; set; }
        public int? JournalEntryId { get; set; }
        public bool CanPost => !IsPosted && (DocumentType == DocumentType.StockTransfer || DocumentType == DocumentType.InventoryCount);
    }

    /// <summary>خدمة الترحيل الجماعي للفواتير والمستندات والحركات المخزنية عبر الخدمات المعتمدة</summary>
    public interface IPostingService
    {
        Task<List<DocumentPostingRow>> GetDocumentsAsync(DocumentPostingFilter filter, CancellationToken ct = default);
        Task<(int Done, List<string> Failed)> PostDocumentsAsync(IEnumerable<DocumentPostingKey> items, CancellationToken ct = default);
        Task<JournalEntry?> GetJournalAsync(int journalEntryId, CancellationToken ct = default);

        Task<List<StockMovementPostingRow>> GetStockMovementsAsync(StockPostingFilter filter, CancellationToken ct = default);
        Task<(int Done, List<string> Failed)> PostStockDocumentsAsync(IEnumerable<DocumentPostingKey> items, CancellationToken ct = default);
    }
}
