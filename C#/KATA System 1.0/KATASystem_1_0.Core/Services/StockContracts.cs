using KATASystem_1_0.Core.Models;

namespace KATASystem_1_0.Core.Services
{
    public class StockUnitOption
    {
        public int ItemUnitId { get; set; }
        public string UnitName { get; set; } = string.Empty;
        public decimal ConversionFactor { get; set; } = 1m;
        public bool IsDefault { get; set; }
        public override string ToString() => UnitName;
    }

    public class StockItemOption
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string DisplayName => $"{Code} - {Name}";
        public List<StockUnitOption> Units { get; set; } = new();
    }

    public class StockLookups
    {
        public List<Warehouse> Warehouses { get; set; } = new();
        public List<ItemCategory> Categories { get; set; } = new();
        public List<StockItemOption> Items { get; set; } = new();
        public int? DefaultWarehouseId { get; set; }
    }

    public class StockBalanceRow
    {
        public int ItemId { get; set; }
        public string ItemCode { get; set; } = string.Empty;
        public string ItemName { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string UnitName { get; set; } = string.Empty;
        public decimal Quantity { get; set; }
        public decimal MinLimit { get; set; }
        public decimal MaxLimit { get; set; }
        public decimal AverageCost { get; set; }
        public decimal Value { get; set; }
        public string Status { get; set; } = string.Empty;
    }

    public class StockLineDto
    {
        public int ItemId { get; set; }
        public int ItemUnitId { get; set; }
        /// <summary>تحويل: الكمية المحولة. جرد: الكمية الفعلية. بوحدة السطر.</summary>
        public decimal Quantity { get; set; }
        public string? Notes { get; set; }
    }

    public class StockDocDto
    {
        public int Id { get; set; }
        public byte[]? RowVersion { get; set; }
        public DateTime Date { get; set; } = DateTime.Today;
        public int WarehouseId { get; set; }          // المصدر في التحويل، والمخزن في الجرد
        public int ToWarehouseId { get; set; }        // التحويل فقط
        public string? Notes { get; set; }
        public List<StockLineDto> Lines { get; set; } = new();
    }

    public class StockDocLine
    {
        public int ItemId { get; set; }
        public int ItemUnitId { get; set; }
        public decimal Quantity { get; set; }
        public decimal SystemQuantity { get; set; }   // الجرد: الرصيد وقت الحفظ/الاعتماد بوحدة السطر
        public string? Notes { get; set; }
    }

    public class StockDocView
    {
        public int Id { get; set; }
        public byte[]? RowVersion { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public DateTime Date { get; set; }
        public int WarehouseId { get; set; }
        public int ToWarehouseId { get; set; }
        public string? Notes { get; set; }
        public DocumentStatus Status { get; set; }
        public int? JournalEntryId { get; set; }
        public List<StockDocLine> Lines { get; set; } = new();
    }

    public class StockSaveResult
    {
        public int Id { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public DocumentStatus Status { get; set; }
        public List<string> Warnings { get; set; } = new();
    }

    /// <summary>أرصدة المخزون، التحويل بين المخازن، الجرد وتسوية فروقه. كل الاعتمادات داخل معاملة بقفل KATA_Stock.</summary>
    public interface IStockService
    {
        Task<StockLookups> GetLookupsAsync(CancellationToken ct = default);
        Task<List<StockBalanceRow>> GetBalancesAsync(int? warehouseId, int? categoryId, int? itemId, CancellationToken ct = default);

        Task<string> PeekTransferNumberAsync(CancellationToken ct = default);
        Task<List<int>> GetTransferIdsAsync(CancellationToken ct = default);
        Task<StockDocView?> GetTransferAsync(int id, CancellationToken ct = default);
        Task<StockDocView?> FindTransferAsync(string number, CancellationToken ct = default);
        Task<StockSaveResult> SaveTransferAsync(StockDocDto dto, bool post, CancellationToken ct = default);
        Task DeleteTransferDraftAsync(int id, CancellationToken ct = default);

        Task<string> PeekCountNumberAsync(CancellationToken ct = default);
        Task<List<int>> GetCountIdsAsync(CancellationToken ct = default);
        Task<StockDocView?> GetCountAsync(int id, CancellationToken ct = default);
        Task<StockDocView?> FindCountAsync(string number, CancellationToken ct = default);
        /// <summary>رصيد كل صنف في المخزن بالوحدة الأساسية (للجرد)</summary>
        Task<Dictionary<int, decimal>> GetWarehouseQuantitiesAsync(int warehouseId, CancellationToken ct = default);
        Task<StockSaveResult> SaveCountAsync(StockDocDto dto, bool post, CancellationToken ct = default);
        Task DeleteCountDraftAsync(int id, CancellationToken ct = default);
        Task<JournalEntry?> GetCountJournalAsync(int id, CancellationToken ct = default);
    }
}
