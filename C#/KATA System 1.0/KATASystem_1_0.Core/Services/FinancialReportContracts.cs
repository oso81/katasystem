using KATASystem_1_0.Core.Models;

namespace KATASystem_1_0.Core.Services
{
    public class TrialBalanceRow
    {
        public int AccountId { get; set; }
        public string AccountCode { get; set; } = string.Empty;
        public string AccountName { get; set; } = string.Empty;
        public int Level { get; set; }
        public bool IsMain { get; set; }
        public decimal OpeningDebit { get; set; }
        public decimal OpeningCredit { get; set; }
        public decimal PeriodDebit { get; set; }
        public decimal PeriodCredit { get; set; }
        public decimal ClosingDebit { get; set; }
        public decimal ClosingCredit { get; set; }
    }

    public class TrialBalanceResult
    {
        public List<TrialBalanceRow> Rows { get; set; } = new();
        // المجاميع من الحسابات الفرعية فقط (حتى لا يُحسب الأب والابن معاً)
        public decimal SumOpeningDebit { get; set; }
        public decimal SumOpeningCredit { get; set; }
        public decimal SumPeriodDebit { get; set; }
        public decimal SumPeriodCredit { get; set; }
        public decimal SumClosingDebit { get; set; }
        public decimal SumClosingCredit { get; set; }
        public int MaxLevel { get; set; }
    }

    public class ReportAmountLine
    {
        public string AccountName { get; set; } = string.Empty;
        public decimal Amount { get; set; }
    }

    public class IncomeStatementResult
    {
        public List<ReportAmountLine> Revenues { get; set; } = new();
        public List<ReportAmountLine> Expenses { get; set; } = new();
        public decimal TotalRevenues { get; set; }
        public decimal TotalExpenses { get; set; }
        public decimal NetIncome => TotalRevenues - TotalExpenses;
    }

    public class BalanceSheetResult
    {
        public List<ReportAmountLine> Assets { get; set; } = new();
        public List<ReportAmountLine> LiabilitiesAndEquity { get; set; } = new();
        public decimal TotalAssets { get; set; }
        public decimal TotalLiabilities { get; set; }
        public decimal TotalEquity { get; set; }   // يشمل صافي الربح/الخسارة غير المقفل
        public decimal UnclosedNetIncome { get; set; }
        public decimal Difference => TotalAssets - TotalLiabilities - TotalEquity;
    }

    /// <summary>التقارير المالية من القيود المرحّلة فقط، بالعملة المحلية، مع أرصدة افتتاح الحسابات.</summary>
    public interface IFinancialReportService
    {
        Task<TrialBalanceResult> GetTrialBalanceAsync(DateTime? from, DateTime to, int? maxLevel, CancellationToken ct = default);
        Task<IncomeStatementResult> GetIncomeStatementAsync(DateTime? from, DateTime to, CancellationToken ct = default);
        Task<BalanceSheetResult> GetBalanceSheetAsync(DateTime asOf, CancellationToken ct = default);
    }
}
