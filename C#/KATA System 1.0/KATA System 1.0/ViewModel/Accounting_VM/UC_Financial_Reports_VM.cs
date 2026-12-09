using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Helpers;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Accounting_VM
{
    public class StatementAccountOption
    {
        public PartyKind Kind { get; set; }
        public int Id { get; set; }
        public string DisplayName { get; set; } = string.Empty;
    }

    public class AccountStatementRow
    {
        public DateTime EntryDate { get; set; }
        public string DocumentNumber { get; set; } = string.Empty;
        public string DocumentType { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public decimal Debit { get; set; }
        public decimal Credit { get; set; }
        public decimal RunningBalance { get; set; }
    }

    public class ReportChartItem
    {
        public string Label { get; set; } = string.Empty;
        public string ValueLabel { get; set; } = string.Empty;
        public double BarHeight { get; set; }
        public string SeriesKey { get; set; } = string.Empty;
    }

    /// <summary>التقارير المالية. مفعّل حالياً: تبويب كشف الحساب (عملاء وموردون من القيود المرحّلة). بقية التبويبات في دفعة المحاسبة 2.8.</summary>
    public partial class UC_Financial_Reports_VM : ObservableObject
    {
        private readonly IPartyLedgerService _ledger;
        private readonly IMessageService _msg;
        private readonly IFinancialReportService _reports;
        private readonly ISettingsService _settings;

        public UC_Financial_Reports_VM(IPartyLedgerService ledger, IFinancialReportService reports, ISettingsService settings, IMessageService msg)
        {
            _ledger = ledger; _reports = reports; _settings = settings; _msg = msg;
            LoadTrialBalanceCommand = new AsyncRelayCommand(LoadTrialBalanceAsync);
            LoadIncomeStatementCommand = new AsyncRelayCommand(LoadIncomeStatementAsync);
            LoadBalanceSheetCommand = new AsyncRelayCommand(LoadBalanceSheetAsync);
            ExportExcelCommand = new AsyncRelayCommand(ExportExcelAsync);
            ExportPdfCommand = new AsyncRelayCommand(ExportPdfAsync);
            PrintCommand = new AsyncRelayCommand(PrintAsync);
            AccountLevels = new ObservableCollection<string> { AllLevels, "1", "2", "3", "4", "5", "6" };
            SelectedAccountLevel = AllLevels;
            LoadAccountStatementCommand = new AsyncRelayCommand(LoadStatementAsync);
            _ = LoadAccountsAsync();
            LiveData.Register(this, static vm => _ = vm.LoadAccountsAsync());
        }

        private const string AllLevels = "كل المستويات";
        public IAsyncRelayCommand LoadAccountStatementCommand { get; }
        public IAsyncRelayCommand LoadTrialBalanceCommand { get; }
        public IAsyncRelayCommand LoadIncomeStatementCommand { get; }
        public IAsyncRelayCommand LoadBalanceSheetCommand { get; }
        public IAsyncRelayCommand ExportExcelCommand { get; }
        public IAsyncRelayCommand ExportPdfCommand { get; }
        public IAsyncRelayCommand PrintCommand { get; }
        public ObservableCollection<string> AccountLevels { get; }
        public ObservableCollection<TrialBalanceRow> TrialBalanceLines { get; } = new();
        public ObservableCollection<ReportAmountLine> RevenueLines { get; } = new();
        public ObservableCollection<ReportAmountLine> ExpenseLines { get; } = new();
        public ObservableCollection<ReportChartItem> IncomeChartItems { get; } = new();
        public ObservableCollection<ReportAmountLine> AssetLines { get; } = new();
        public ObservableCollection<ReportAmountLine> LiabilityAndEquityLines { get; } = new();
        public ObservableCollection<ReportChartItem> BalanceSheetChartItems { get; } = new();
        [ObservableProperty] private string _selectedAccountLevel = AllLevels;
        [ObservableProperty] private DateTime? _asOfDate = DateTime.Today;
        [ObservableProperty] private decimal _sumOpeningDebit, _sumOpeningCredit, _sumPeriodDebit, _sumPeriodCredit, _sumClosingDebit, _sumClosingCredit;
        [ObservableProperty] private decimal _totalRevenues, _totalExpenses, _netIncome;
        [ObservableProperty] private decimal _totalAssets, _totalLiabilities, _totalEquity;
        public ObservableCollection<StatementAccountOption> Accounts { get; } = new();
        public ObservableCollection<AccountStatementRow> AccountStatementLines { get; } = new();

        [ObservableProperty] private int _selectedReportTabIndex;
        [ObservableProperty] private StatementAccountOption? _selectedAccount;
        [ObservableProperty] private DateTime? _fromDate;
        [ObservableProperty] private DateTime? _toDate = DateTime.Today;
        [ObservableProperty] private decimal _statementTotalDebit;
        [ObservableProperty] private decimal _statementTotalCredit;
        [ObservableProperty] private decimal _statementEndingBalance;

        private async Task LoadAccountsAsync()
        {
            try
            {
                var keep = SelectedAccount;
                var list = new List<StatementAccountOption>();
                foreach (var p in await _ledger.GetPartiesAsync(PartyKind.Customer)) list.Add(new StatementAccountOption { Kind = PartyKind.Customer, Id = p.Id, DisplayName = "عميل: " + p.Name });
                foreach (var p in await _ledger.GetPartiesAsync(PartyKind.Supplier)) list.Add(new StatementAccountOption { Kind = PartyKind.Supplier, Id = p.Id, DisplayName = "مورد: " + p.Name });
                Accounts.Clear(); foreach (var a in list) Accounts.Add(a);
                if (keep != null) SelectedAccount = Accounts.FirstOrDefault(a => a.Kind == keep.Kind && a.Id == keep.Id);
            }
            catch { /* تحديث خلفي */ }
        }

        private async Task LoadStatementAsync()
        {
            try
            {
                AccountStatementLines.Clear();
                StatementTotalDebit = StatementTotalCredit = StatementEndingBalance = 0;
                if (SelectedAccount == null) { _msg.Show("اختر العميل أو المورد أولاً.", "كشف الحساب", MessageType.Warning); return; }
                if (FromDate != null && ToDate != null && FromDate > ToDate) { _msg.Show("تاريخ البداية بعد تاريخ النهاية.", "كشف الحساب", MessageType.Warning); return; }
                var st = await _ledger.GetStatementAsync(SelectedAccount.Kind, SelectedAccount.Id, FromDate, ToDate);
                // سطر الرصيد الافتتاحي أولاً
                AccountStatementLines.Add(new AccountStatementRow { EntryDate = FromDate ?? DateTime.Today, DocumentType = "رصيد افتتاحي", Description = "الرصيد قبل بداية الفترة", RunningBalance = st.OpeningBalance });
                foreach (var l in st.Lines)
                    AccountStatementLines.Add(new AccountStatementRow { EntryDate = l.Date, DocumentNumber = l.DocumentNumber, DocumentType = l.DocumentType, Description = l.Description, Debit = l.Debit, Credit = l.Credit, RunningBalance = l.Balance });
                StatementTotalDebit = st.TotalDebit; StatementTotalCredit = st.TotalCredit; StatementEndingBalance = st.ClosingBalance;
            }
            catch (ValidationException ex) { _msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning); }
            catch (Exception ex) { _msg.Show("حدث خطأ غير متوقع.", "كشف الحساب", MessageType.Error, details: ex.GetBaseException().Message); }
        }

        private async Task LoadTrialBalanceAsync()
        {
            try
            {
                TrialBalanceLines.Clear();
                if (ToDate == null) { _msg.Show("حدد تاريخ النهاية.", "ميزان المراجعة", MessageType.Warning); return; }
                int? lvl = int.TryParse(SelectedAccountLevel, out var l) ? l : null;
                var r = await _reports.GetTrialBalanceAsync(FromDate, ToDate.Value, lvl);
                foreach (var row in r.Rows) TrialBalanceLines.Add(row);
                SumOpeningDebit = r.SumOpeningDebit; SumOpeningCredit = r.SumOpeningCredit; SumPeriodDebit = r.SumPeriodDebit;
                SumPeriodCredit = r.SumPeriodCredit; SumClosingDebit = r.SumClosingDebit; SumClosingCredit = r.SumClosingCredit;
                if (r.SumClosingDebit != r.SumClosingCredit || r.SumPeriodDebit != r.SumPeriodCredit)
                    _msg.Show($"تنبيه: الميزان غير متوازن (فرق الختامي {r.SumClosingDebit - r.SumClosingCredit:N2}). راجع أرصدة الافتتاح للحسابات.", "ميزان المراجعة", MessageType.Warning);
            }
            catch (ValidationException ex) { _msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning); }
            catch (Exception ex) { _msg.Show("حدث خطأ غير متوقع.", "ميزان المراجعة", MessageType.Error, details: ex.GetBaseException().Message); }
        }

        private static List<ReportChartItem> Chart(IEnumerable<(string label, string key, decimal value)> pts)
        {
            var list = pts.ToList(); var max = list.Count == 0 ? 0m : list.Max(p => Math.Abs(p.value));
            return list.Select(p => new ReportChartItem { Label = p.label, SeriesKey = p.key, ValueLabel = p.value.ToString("N0"), BarHeight = max == 0 ? 2 : Math.Max(2, (double)(Math.Abs(p.value) / max) * 150) }).ToList();
        }

        private async Task LoadIncomeStatementAsync()
        {
            try
            {
                RevenueLines.Clear(); ExpenseLines.Clear(); IncomeChartItems.Clear();
                if (ToDate == null) { _msg.Show("حدد تاريخ النهاية.", "قائمة الدخل", MessageType.Warning); return; }
                var r = await _reports.GetIncomeStatementAsync(FromDate, ToDate.Value);
                foreach (var x in r.Revenues) RevenueLines.Add(x);
                foreach (var x in r.Expenses) ExpenseLines.Add(x);
                TotalRevenues = r.TotalRevenues; TotalExpenses = r.TotalExpenses; NetIncome = r.NetIncome;
                foreach (var c in Chart(new[] { ("الإيرادات", "Revenue", r.TotalRevenues), ("المصروفات", "Expense", r.TotalExpenses), ("صافي الدخل", "Net", r.NetIncome) })) IncomeChartItems.Add(c);
            }
            catch (ValidationException ex) { _msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning); }
            catch (Exception ex) { _msg.Show("حدث خطأ غير متوقع.", "قائمة الدخل", MessageType.Error, details: ex.GetBaseException().Message); }
        }

        private async Task LoadBalanceSheetAsync()
        {
            try
            {
                AssetLines.Clear(); LiabilityAndEquityLines.Clear(); BalanceSheetChartItems.Clear();
                if (AsOfDate == null) { _msg.Show("حدد التاريخ.", "الميزانية", MessageType.Warning); return; }
                var r = await _reports.GetBalanceSheetAsync(AsOfDate.Value);
                foreach (var x in r.Assets) AssetLines.Add(x);
                foreach (var x in r.LiabilitiesAndEquity) LiabilityAndEquityLines.Add(x);
                TotalAssets = r.TotalAssets; TotalLiabilities = r.TotalLiabilities; TotalEquity = r.TotalEquity;
                foreach (var c in Chart(new[] { ("الأصول", "Asset", r.TotalAssets), ("الخصوم", "Liability", r.TotalLiabilities), ("حقوق الملكية", "Equity", r.TotalEquity) })) BalanceSheetChartItems.Add(c);
                if (r.Difference != 0)
                    _msg.Show($"تنبيه: الميزانية غير متوازنة (الفرق {r.Difference:N2}). غالباً أرصدة افتتاح غير متوازنة بين الحسابات.", "الميزانية", MessageType.Warning);
            }
            catch (ValidationException ex) { _msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning); }
            catch (Exception ex) { _msg.Show("حدث خطأ غير متوقع.", "الميزانية", MessageType.Error, details: ex.GetBaseException().Message); }
        }

        private (string title, string file, string sub, List<ExportColumn> cols, List<IReadOnlyList<string>> rows, List<string>? summary) BuildExportData()
        {
            return SelectedReportTabIndex switch
            {
                1 => ("ميزان المراجعة", "TrialBalance", ReportExporter.FormatPeriod(FromDate, ToDate),
                    new List<ExportColumn> { new() { Header = "رقم الحساب" }, new() { Header = "اسم الحساب", Weight = 2 }, new() { Header = "افتتاحي مدين", IsNumeric = true }, new() { Header = "افتتاحي دائن", IsNumeric = true }, new() { Header = "حركة مدين", IsNumeric = true }, new() { Header = "حركة دائن", IsNumeric = true }, new() { Header = "ختامي مدين", IsNumeric = true }, new() { Header = "ختامي دائن", IsNumeric = true } },
                    TrialBalanceLines.Select(r => (IReadOnlyList<string>)new[] { r.AccountCode, r.AccountName, r.OpeningDebit.ToAmountString(), r.OpeningCredit.ToAmountString(), r.PeriodDebit.ToAmountString(), r.PeriodCredit.ToAmountString(), r.ClosingDebit.ToAmountString(), r.ClosingCredit.ToAmountString() }).ToList(),
                    new List<string> { "", "الإجمالي", SumOpeningDebit.ToAmountString(), SumOpeningCredit.ToAmountString(), SumPeriodDebit.ToAmountString(), SumPeriodCredit.ToAmountString(), SumClosingDebit.ToAmountString(), SumClosingCredit.ToAmountString() }),
                2 => ("قائمة الدخل", "IncomeStatement", ReportExporter.FormatPeriod(FromDate, ToDate),
                    new List<ExportColumn> { new() { Header = "البند", Weight = 0.9 }, new() { Header = "الحساب", Weight = 2.2 }, new() { Header = "المبلغ", IsNumeric = true, Weight = 1.2 } },
                    RevenueLines.Select(x => (IReadOnlyList<string>)new[] { "إيراد", x.AccountName, x.Amount.ToAmountString() })
                        .Concat(ExpenseLines.Select(x => (IReadOnlyList<string>)new[] { "مصروف", x.AccountName, x.Amount.ToAmountString() })).ToList(),
                    new List<string> { "صافي الدخل", $"الإيرادات {TotalRevenues:N2} - المصروفات {TotalExpenses:N2}", NetIncome.ToAmountString() }),
                3 => ("الميزانية العمومية", "BalanceSheet", AsOfDate != null ? $"كما في تاريخ: {ReportExporter.Ltr(AsOfDate.Value.ToString("yyyy/MM/dd"))}" : "الميزانية العمومية",
                    new List<ExportColumn> { new() { Header = "الجانب", Weight = 1.0 }, new() { Header = "الحساب", Weight = 2.2 }, new() { Header = "المبلغ", IsNumeric = true, Weight = 1.2 } },
                    AssetLines.Select(x => (IReadOnlyList<string>)new[] { "الأصول", x.AccountName, x.Amount.ToAmountString() })
                        .Concat(LiabilityAndEquityLines.Select(x => (IReadOnlyList<string>)new[] { "الخصوم وحقوق الملكية", x.AccountName, x.Amount.ToAmountString() })).ToList(),
                    new List<string> { "الإجمالي", $"الأصول: {TotalAssets:N2}", $"الخصوم+الملكية: {(TotalLiabilities + TotalEquity):N2}" }),
                _ => ($"كشف حساب: {SelectedAccount?.DisplayName ?? "-"}", "AccountStatement", ReportExporter.FormatPeriod(FromDate, ToDate),
                    new List<ExportColumn> { new() { Header = "التاريخ" }, new() { Header = "الرقم" }, new() { Header = "النوع" }, new() { Header = "البيان", Weight = 2 }, new() { Header = "مدين", IsNumeric = true }, new() { Header = "دائن", IsNumeric = true }, new() { Header = "الرصيد", IsNumeric = true } },
                    AccountStatementLines.Select(r => (IReadOnlyList<string>)new[] { r.EntryDate.ToString("yyyy/MM/dd"), r.DocumentNumber, r.DocumentType, r.Description, r.Debit.ToAmountString(), r.Credit.ToAmountString(), r.RunningBalance.ToAmountString() }).ToList(),
                    new List<string> { "", "", "", "الإجمالي", StatementTotalDebit.ToAmountString(), StatementTotalCredit.ToAmountString(), StatementEndingBalance.ToAmountString() })
            };
        }

        private async Task ExportExcelAsync()
        {
            try
            {
                var d = BuildExportData();
                if (d.rows.Count == 0) { _msg.Show("اعرض التقرير أولاً قبل التصدير.", "التقارير المالية", MessageType.Information); return; }
                CompanySetting? comp = null;
                try { comp = await _settings.GetCompanyAsync(); } catch { }
                var path = ReportExporter.ExportToExcel(d.title, d.file, d.cols, d.rows, d.summary, d.sub, comp);
                if (path != null) _msg.Show($"تم تصدير التقرير إلى Excel بنجاح:\n{path}", "التقارير المالية", MessageType.Success);
            }
            catch (Exception ex) { _msg.Show("تعذر التصدير.", "التقارير المالية", MessageType.Error, details: ex.GetBaseException().Message); }
        }

        private async Task ExportPdfAsync()
        {
            try
            {
                var d = BuildExportData();
                if (d.rows.Count == 0) { _msg.Show("اعرض التقرير أولاً قبل التصدير.", "التقارير المالية", MessageType.Information); return; }
                CompanySetting? comp = null;
                try { comp = await _settings.GetCompanyAsync(); } catch { }
                var path = ReportExporter.ExportToPdfFile(comp, d.title, d.file, d.sub, d.cols, d.rows, d.summary);
                if (path != null) _msg.Show($"تم تصدير التقرير إلى PDF بنجاح:\n{path}", "التقارير المالية", MessageType.Success);
            }
            catch (Exception ex) { _msg.Show("تعذر تصدير PDF.", "التقارير المالية", MessageType.Error, details: ex.GetBaseException().Message); }
        }

        private async Task PrintAsync()
        {
            try
            {
                var d = BuildExportData();
                if (d.rows.Count == 0) { _msg.Show("اعرض التقرير أولاً قبل الطباعة.", "التقارير المالية", MessageType.Information); return; }
                CompanySetting? comp = null;
                try { comp = await _settings.GetCompanyAsync(); } catch { }
                ReportExporter.PrintReport(comp, d.title, d.sub, d.cols, d.rows, d.summary);
            }
            catch (Exception ex) { _msg.Show("تعذر طباعة التقرير.", "التقارير المالية", MessageType.Error, details: ex.GetBaseException().Message); }
        }
    }
}
