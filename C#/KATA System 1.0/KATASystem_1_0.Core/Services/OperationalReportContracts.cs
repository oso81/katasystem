namespace KATASystem_1_0.Core.Services
{
    // ---------- تقارير المبيعات ----------
    public class SalesInvoiceReportRow
    {
        public int RowNumber { get; set; }
        public string InvoiceNumber { get; set; } = string.Empty;
        public DateTime InvoiceDate { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public decimal TotalAmount { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal RemainingAmount { get; set; }
        public string Status { get; set; } = string.Empty;
    }

    public class SalesInvoicesReportResult
    {
        public List<SalesInvoiceReportRow> Rows { get; set; } = new();
        public decimal TotalSalesAmount { get; set; }
        public int TotalInvoicesCount { get; set; }
        public decimal TotalCollectedAmount { get; set; }
        public decimal TotalRemainingAmount { get; set; }
    }

    public class SalesByCustomerRow
    {
        public string CustomerName { get; set; } = string.Empty;
        public int InvoicesCount { get; set; }
        public decimal TotalSales { get; set; }
        public string TotalSalesLabel => TotalSales.ToAmountString();
        public double BarHeight { get; set; }
    }

    public class PeriodTrendPoint
    {
        public string PeriodLabel { get; set; } = string.Empty;
        public decimal Value { get; set; }
        public string ValueLabel => Value.ToAmountString();
        public double BarHeight { get; set; }
    }

    public class SalesPeriodReportResult
    {
        public decimal TotalSales { get; set; }
        public int InvoicesCount { get; set; }
        public decimal EstimatedNetProfit { get; set; }
        public List<PeriodTrendPoint> Points { get; set; } = new();
    }

    public class CustomerStatementSummaryRow
    {
        public int RowNumber { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public decimal OpeningBalance { get; set; }
        public decimal TotalSales { get; set; }
        public decimal SalesReturns { get; set; }
        public decimal ReceiptVouchers { get; set; }
        public decimal ClosingBalance { get; set; }
    }

    // ---------- تقارير المشتريات ----------
    public class PurchaseInvoiceReportRow
    {
        public int RowNumber { get; set; }
        public string InvoiceNumber { get; set; } = string.Empty;
        public DateTime InvoiceDate { get; set; }
        public string SupplierName { get; set; } = string.Empty;
        public decimal TotalAmount { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal RemainingAmount { get; set; }
        public DateTime DueDate { get; set; }
        public string Status { get; set; } = string.Empty;
    }

    public class PurchaseInvoicesReportResult
    {
        public List<PurchaseInvoiceReportRow> Rows { get; set; } = new();
        public decimal TotalPurchasesAmount { get; set; }
        public int TotalInvoicesCount { get; set; }
        public int PaidInvoicesCount { get; set; }
        public decimal PaidInvoicesAmount { get; set; }
        public int UnpaidInvoicesCount { get; set; }
        public decimal UnpaidInvoicesAmount { get; set; }
    }

    public class PurchasesBySupplierRow
    {
        public string SupplierName { get; set; } = string.Empty;
        public int InvoicesCount { get; set; }
        public decimal TotalPurchases { get; set; }
        public string TotalPurchasesLabel => TotalPurchases.ToAmountString();
        public double BarHeight { get; set; }
    }

    public class PurchasesPeriodReportResult
    {
        public decimal TotalPurchases { get; set; }
        public int InvoicesCount { get; set; }
        public List<PeriodTrendPoint> Points { get; set; } = new();
    }

    public class PurchaseReturnReportRow
    {
        public int RowNumber { get; set; }
        public string ReturnNumber { get; set; } = string.Empty;
        public string SupplierName { get; set; } = string.Empty;
        public string OriginalInvoiceNumber { get; set; } = string.Empty;
        public decimal ReturnTotal { get; set; }
        public string ReturnReason { get; set; } = string.Empty;
    }

    public class SupplierStatementSummaryRow
    {
        public int RowNumber { get; set; }
        public string SupplierName { get; set; } = string.Empty;
        public decimal OpeningBalance { get; set; }
        public decimal PurchaseReturns { get; set; }
        public decimal PaymentVouchers { get; set; }
        public decimal ClosingBalance { get; set; }
    }

    // ---------- تقارير المستودعات ----------
    public class StockValuationReportRow
    {
        public int RowNumber { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string UnitName { get; set; } = string.Empty;
        public decimal Quantity { get; set; }
        public decimal UnitCost { get; set; }
        public decimal TotalValue { get; set; }
        public string Status { get; set; } = string.Empty;
    }

    public class StockValuationReportResult
    {
        public List<StockValuationReportRow> Rows { get; set; } = new();
        public decimal TotalInventoryValue { get; set; }
        public decimal TotalStockQuantity { get; set; }
        public int TotalItemsCount { get; set; }
        public int LowStockCount { get; set; }
    }

    public class ItemMovementReportRow
    {
        public int RowNumber { get; set; }
        public DateTime MovementDate { get; set; }
        public string MovementType { get; set; } = string.Empty;
        public string ReferenceNumber { get; set; } = string.Empty;
        public string WarehouseName { get; set; } = string.Empty;
        public decimal QuantityIn { get; set; }
        public decimal QuantityOut { get; set; }
        public decimal RunningBalance { get; set; }
    }

    public class ItemMovementReportResult
    {
        public List<ItemMovementReportRow> Rows { get; set; } = new();
        public decimal TotalInQuantity { get; set; }
        public decimal TotalOutQuantity { get; set; }
        public decimal FinalBalanceQuantity { get; set; }
    }

    public class StockExpiryReportRow
    {
        public int RowNumber { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public string WarehouseName { get; set; } = string.Empty;
        public decimal Quantity { get; set; }
        public DateTime? ValidityDate { get; set; }
        public DateTime? ExpiryDate { get; set; }
        public int RemainingDays { get; set; }
        public string ExpiryStatus { get; set; } = string.Empty;
    }

    public class StockExpiryReportResult
    {
        public List<StockExpiryReportRow> Rows { get; set; } = new();
        public int ExpiredItemsCount { get; set; }
        public int ExpiringSoonCount { get; set; }
        public int ValidItemsCount { get; set; }
    }

    /// <summary>خدمة التقارير التشغيلية للمبيعات والمشتريات والمستودعات</summary>
    public interface IOperationalReportService
    {
        // المبيعات
        Task<SalesInvoicesReportResult> GetSalesInvoicesReportAsync(int? customerId, DateTime? from, DateTime? to, CancellationToken ct = default);
        Task<List<SalesByCustomerRow>> GetSalesByCustomerAsync(int? customerId, DateTime? from, DateTime? to, CancellationToken ct = default);
        Task<SalesPeriodReportResult> GetSalesPeriodReportAsync(DateTime from, DateTime to, bool byMonth, CancellationToken ct = default);
        Task<List<CustomerStatementSummaryRow>> GetCustomerStatementsSummaryAsync(int? customerId, DateTime? from, DateTime? to, CancellationToken ct = default);

        // المشتريات
        Task<PurchaseInvoicesReportResult> GetPurchaseInvoicesReportAsync(int? supplierId, DateTime? from, DateTime? to, CancellationToken ct = default);
        Task<List<PurchasesBySupplierRow>> GetPurchasesBySupplierAsync(int? supplierId, DateTime? from, DateTime? to, CancellationToken ct = default);
        Task<PurchasesPeriodReportResult> GetPurchasesPeriodReportAsync(DateTime from, DateTime to, bool byMonth, CancellationToken ct = default);
        Task<List<PurchaseInvoiceReportRow>> GetUnpaidPurchaseInvoicesAsync(DateTime? from, DateTime? to, CancellationToken ct = default);
        Task<List<PurchaseReturnReportRow>> GetPurchaseReturnsReportAsync(DateTime? from, DateTime? to, CancellationToken ct = default);
        Task<List<SupplierStatementSummaryRow>> GetSupplierStatementsSummaryAsync(int? supplierId, DateTime? from, DateTime? to, CancellationToken ct = default);

        // المستودعات
        Task<StockValuationReportResult> GetStockValuationReportAsync(int? warehouseId, int? categoryId, int? itemId, CancellationToken ct = default);
        Task<ItemMovementReportResult> GetItemMovementReportAsync(int itemId, int? warehouseId, DateTime? from, DateTime? to, CancellationToken ct = default);
        Task<StockExpiryReportResult> GetExpiryReportAsync(int? warehouseId, int? categoryId, string? filterMode, int alertDays = 30, CancellationToken ct = default);
    }
}
