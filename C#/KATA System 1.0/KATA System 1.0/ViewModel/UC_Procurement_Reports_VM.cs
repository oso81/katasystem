using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Helpers;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel
{
    public partial class UC_Procurement_Reports_VM : ObservableObject, ICardHost
    {
        private const string Title = "تقارير المشتريات";
        private const int PageSize = 50;
        private readonly IOperationalReportService _reports;
        private readonly ISupplierService _suppliers;
        private readonly ISettingsService _settings;
        private readonly IMessageService _msg;
        private readonly Supplier _allSupplier = new() { Id = 0, Name = "كل الموردين" };
        private List<PurchaseInvoiceReportRow> _allInvoices = new();
        private List<PurchaseInvoiceReportRow> _allUnpaid = new();
        private List<PurchaseReturnReportRow> _allReturns = new();
        private int _page = 1;
        private string _periodMode = "Month";

        public UC_Procurement_Reports_VM(IOperationalReportService reports, ISupplierService suppliers, ISettingsService settings, IMessageService msg)
        {
            _reports = reports;
            _suppliers = suppliers;
            _settings = settings;
            _msg = msg;

            LoadPurchaseInvoicesReportCommand = new AsyncRelayCommand(LoadInvoicesAsync);
            LoadBySupplierReportCommand = new AsyncRelayCommand(LoadBySupplierAsync);
            LoadByPeriodReportCommand = new AsyncRelayCommand(LoadByPeriodAsync);
            LoadUnpaidInvoicesReportCommand = new AsyncRelayCommand(LoadUnpaidAsync);
            LoadReturnsReportCommand = new AsyncRelayCommand(LoadReturnsAsync);
            LoadSupplierStatementReportCommand = new AsyncRelayCommand(LoadStatementsAsync);
            SelectPeriodCommand = new AsyncRelayCommand<string>(SelectPeriodAsync);
            PreviousPageCommand = new RelayCommand(() => { if (_page > 1) { _page--; ApplyActivePage(); } });
            NextPageCommand = new RelayCommand(() => { _page++; ApplyActivePage(); });
            CloseCommand = new RelayCommand(() => CloseRequested?.Invoke());
            ExportExcelCommand = new AsyncRelayCommand(ExportExcelAsync);
            ExportPdfCommand = new AsyncRelayCommand(ExportPdfAsync);
            PrintCommand = new AsyncRelayCommand(PrintAsync);

            FromDate = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            ToDate = DateTime.Today;
            _ = InitAsync();
        }

        public Action? CloseRequested { get; set; }
        public IAsyncRelayCommand LoadPurchaseInvoicesReportCommand { get; }
        public IAsyncRelayCommand LoadBySupplierReportCommand { get; }
        public IAsyncRelayCommand LoadByPeriodReportCommand { get; }
        public IAsyncRelayCommand LoadUnpaidInvoicesReportCommand { get; }
        public IAsyncRelayCommand LoadReturnsReportCommand { get; }
        public IAsyncRelayCommand LoadSupplierStatementReportCommand { get; }
        public IAsyncRelayCommand<string> SelectPeriodCommand { get; }
        public IRelayCommand PreviousPageCommand { get; }
        public IRelayCommand NextPageCommand { get; }
        public IRelayCommand CloseCommand { get; }
        public IAsyncRelayCommand ExportExcelCommand { get; }
        public IAsyncRelayCommand ExportPdfCommand { get; }
        public IAsyncRelayCommand PrintCommand { get; }

        public ObservableCollection<Supplier> Suppliers { get; } = new();
        public ObservableCollection<PurchaseInvoiceReportRow> PurchaseInvoicesReport { get; } = new();
        public ObservableCollection<PurchasesBySupplierRow> PurchasesBySupplierReport { get; } = new();
        public ObservableCollection<PeriodTrendPoint> PeriodTrendPoints { get; } = new();
        public ObservableCollection<PurchaseInvoiceReportRow> UnpaidInvoicesReport { get; } = new();
        public ObservableCollection<PurchaseReturnReportRow> PurchaseReturnsReport { get; } = new();
        public ObservableCollection<SupplierStatementSummaryRow> SupplierStatementsReport { get; } = new();

        [ObservableProperty] private int _selectedReportTabIndex;
        [ObservableProperty] private Supplier? _selectedSupplier;
        [ObservableProperty] private DateTime? _fromDate;
        [ObservableProperty] private DateTime? _toDate;

        [ObservableProperty] private decimal _totalPurchasesAmount;
        [ObservableProperty] private int _totalInvoicesCount;
        [ObservableProperty] private int _paidInvoicesCount;
        [ObservableProperty] private decimal _paidInvoicesAmount;
        [ObservableProperty] private int _unpaidInvoicesCount;
        [ObservableProperty] private decimal _unpaidInvoicesAmount;

        [ObservableProperty] private int _totalSupplierInvoicesCount;
        [ObservableProperty] private decimal _totalSupplierPurchasesAmount;

        [ObservableProperty] private decimal _periodTotalPurchases;
        [ObservableProperty] private int _periodInvoicesCount;

        [ObservableProperty] private decimal _totalDueAmount;
        [ObservableProperty] private decimal _totalReturnsAmount;

        [ObservableProperty] private decimal _totalOpeningBalance;
        [ObservableProperty] private decimal _totalStatementReturns;
        [ObservableProperty] private decimal _totalPaymentVouchers;
        [ObservableProperty] private decimal _totalClosingBalance;

        partial void OnSelectedReportTabIndexChanged(int value) => _page = 1;

        private void Fail(Exception ex)
        {
            if (ex is ValidationException) _msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning);
            else _msg.Show("حدث خطأ غير متوقع.", Title, MessageType.Error, details: ex.GetBaseException().Message);
        }

        private async Task InitAsync()
        {
            try
            {
                List<Supplier> list;
                try { list = await _suppliers.GetAllAsync(); } catch { list = new(); }
                Suppliers.Clear();
                Suppliers.Add(_allSupplier);
                foreach (var s in list.Where(x => x.IsActive)) Suppliers.Add(s);
                SelectedSupplier = _allSupplier;

                await LoadInvoicesAsync();
                await LoadBySupplierAsync();
                await LoadByPeriodAsync();
                await LoadUnpaidAsync();
                await LoadReturnsAsync();
                await LoadStatementsAsync();
            }
            catch (Exception ex) { Fail(ex); }
        }

        private void ApplyActivePage()
        {
            if (SelectedReportTabIndex == 0)
            {
                int maxPage = Math.Max(1, (int)Math.Ceiling(_allInvoices.Count / (double)PageSize));
                _page = Math.Clamp(_page, 1, maxPage);
                PurchaseInvoicesReport.Clear();
                foreach (var r in _allInvoices.Skip((_page - 1) * PageSize).Take(PageSize)) PurchaseInvoicesReport.Add(r);
            }
            else if (SelectedReportTabIndex == 3)
            {
                int maxPage = Math.Max(1, (int)Math.Ceiling(_allUnpaid.Count / (double)PageSize));
                _page = Math.Clamp(_page, 1, maxPage);
                UnpaidInvoicesReport.Clear();
                foreach (var r in _allUnpaid.Skip((_page - 1) * PageSize).Take(PageSize)) UnpaidInvoicesReport.Add(r);
            }
            else if (SelectedReportTabIndex == 4)
            {
                int maxPage = Math.Max(1, (int)Math.Ceiling(_allReturns.Count / (double)PageSize));
                _page = Math.Clamp(_page, 1, maxPage);
                PurchaseReturnsReport.Clear();
                foreach (var r in _allReturns.Skip((_page - 1) * PageSize).Take(PageSize)) PurchaseReturnsReport.Add(r);
            }
        }

        private async Task LoadInvoicesAsync()
        {
            try
            {
                var res = await _reports.GetPurchaseInvoicesReportAsync(SelectedSupplier?.Id, FromDate, ToDate);
                _allInvoices = res.Rows;
                TotalPurchasesAmount = res.TotalPurchasesAmount;
                TotalInvoicesCount = res.TotalInvoicesCount;
                PaidInvoicesCount = res.PaidInvoicesCount;
                PaidInvoicesAmount = res.PaidInvoicesAmount;
                UnpaidInvoicesCount = res.UnpaidInvoicesCount;
                UnpaidInvoicesAmount = res.UnpaidInvoicesAmount;
                PurchaseInvoicesReport.Clear();
                foreach (var r in _allInvoices.Take(PageSize)) PurchaseInvoicesReport.Add(r);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task LoadBySupplierAsync()
        {
            try
            {
                var rows = await _reports.GetPurchasesBySupplierAsync(SelectedSupplier?.Id, FromDate, ToDate);
                PurchasesBySupplierReport.Clear();
                foreach (var r in rows) PurchasesBySupplierReport.Add(r);
                TotalSupplierInvoicesCount = rows.Sum(r => r.InvoicesCount);
                TotalSupplierPurchasesAmount = rows.Sum(r => r.TotalPurchases);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task SelectPeriodAsync(string? mode)
        {
            _periodMode = mode ?? "Month";
            var today = DateTime.Today;
            switch (_periodMode)
            {
                case "Day": FromDate = today; ToDate = today; break;
                case "Week": FromDate = today.AddDays(-6); ToDate = today; break;
                case "Month": FromDate = new DateTime(today.Year, today.Month, 1); ToDate = today; break;
                case "Year": FromDate = new DateTime(today.Year, 1, 1); ToDate = today; break;
            }
            await LoadByPeriodAsync();
        }

        private async Task LoadByPeriodAsync()
        {
            try
            {
                var from = FromDate ?? new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
                var to = ToDate ?? DateTime.Today;
                bool byMonth = _periodMode == "Year" || (to - from).TotalDays > 45;
                var res = await _reports.GetPurchasesPeriodReportAsync(from, to, byMonth);
                PeriodTotalPurchases = res.TotalPurchases;
                PeriodInvoicesCount = res.InvoicesCount;
                PeriodTrendPoints.Clear();
                foreach (var p in res.Points) PeriodTrendPoints.Add(p);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task LoadUnpaidAsync()
        {
            try
            {
                _allUnpaid = await _reports.GetUnpaidPurchaseInvoicesAsync(FromDate, ToDate);
                TotalDueAmount = _allUnpaid.Sum(r => r.RemainingAmount);
                UnpaidInvoicesReport.Clear();
                foreach (var r in _allUnpaid.Take(PageSize)) UnpaidInvoicesReport.Add(r);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task LoadReturnsAsync()
        {
            try
            {
                _allReturns = await _reports.GetPurchaseReturnsReportAsync(FromDate, ToDate);
                TotalReturnsAmount = _allReturns.Sum(r => r.ReturnTotal);
                PurchaseReturnsReport.Clear();
                foreach (var r in _allReturns.Take(PageSize)) PurchaseReturnsReport.Add(r);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task LoadStatementsAsync()
        {
            try
            {
                var rows = await _reports.GetSupplierStatementsSummaryAsync(SelectedSupplier?.Id, FromDate, ToDate);
                SupplierStatementsReport.Clear();
                foreach (var r in rows) SupplierStatementsReport.Add(r);
                TotalOpeningBalance = rows.Sum(r => r.OpeningBalance);
                TotalStatementReturns = rows.Sum(r => r.PurchaseReturns);
                TotalPaymentVouchers = rows.Sum(r => r.PaymentVouchers);
                TotalClosingBalance = rows.Sum(r => r.ClosingBalance);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private (string title, string file, List<ExportColumn> cols, List<IReadOnlyList<string>> rows, List<string>? summary) BuildExportData()
        {
            return SelectedReportTabIndex switch
            {
                1 => ("المشتريات حسب المورد", "PurchasesBySupplier",
                    new List<ExportColumn> { new() { Header = "المورد", Weight = 2 }, new() { Header = "عدد الفواتير", IsNumeric = true }, new() { Header = "إجمالي المشتريات", IsNumeric = true, Weight = 1.3 } },
                    PurchasesBySupplierReport.Select(r => (IReadOnlyList<string>)new[] { r.SupplierName, r.InvoicesCount.ToString(), r.TotalPurchases.ToAmountString() }).ToList(),
                    new List<string> { "الإجمالي الكلي", TotalSupplierInvoicesCount.ToString(), TotalSupplierPurchasesAmount.ToAmountString() }),
                2 => ("المشتريات حسب الفترة", "PurchasesByPeriod",
                    new List<ExportColumn> { new() { Header = "الفترة", Weight = 1.5 }, new() { Header = "إجمالي المشتريات", IsNumeric = true, Weight = 1.5 } },
                    PeriodTrendPoints.Select(p => (IReadOnlyList<string>)new[] { p.PeriodLabel, p.Value.ToAmountString() }).ToList(),
                    new List<string> { $"الإجمالي ({PeriodInvoicesCount} فاتورة)", PeriodTotalPurchases.ToAmountString() }),
                3 => ("فواتير المشتريات غير المسددة", "UnpaidPurchases",
                    new List<ExportColumn> { new() { Header = "#", Weight = 0.5 }, new() { Header = "رقم الفاتورة" }, new() { Header = "التاريخ" }, new() { Header = "المورد", Weight = 1.8 }, new() { Header = "الإجمالي", IsNumeric = true }, new() { Header = "المدفوع", IsNumeric = true }, new() { Header = "المتبقي", IsNumeric = true }, new() { Header = "الحالة" } },
                    _allUnpaid.Select(r => (IReadOnlyList<string>)new[] { r.RowNumber.ToString(), r.InvoiceNumber, r.InvoiceDate.ToString("yyyy/MM/dd"), r.SupplierName, r.TotalAmount.ToAmountString(), r.PaidAmount.ToAmountString(), r.RemainingAmount.ToAmountString(), r.Status }).ToList(),
                    new List<string> { "", "الإجمالي", "", "", "", "", TotalDueAmount.ToAmountString(), "" }),
                4 => ("مرتجعات المشتريات", "PurchaseReturns",
                    new List<ExportColumn> { new() { Header = "#", Weight = 0.5 }, new() { Header = "رقم المرتجع" }, new() { Header = "المورد", Weight = 1.8 }, new() { Header = "الفاتورة الأصلية" }, new() { Header = "الإجمالي", IsNumeric = true }, new() { Header = "السبب", Weight = 1.5 } },
                    _allReturns.Select(r => (IReadOnlyList<string>)new[] { r.RowNumber.ToString(), r.ReturnNumber, r.SupplierName, r.OriginalInvoiceNumber, r.ReturnTotal.ToAmountString(), r.ReturnReason }).ToList(),
                    new List<string> { "", "الإجمالي", "", "", TotalReturnsAmount.ToAmountString(), "" }),
                5 => ("حركة حساب الموردين", "SupplierStatements",
                    new List<ExportColumn> { new() { Header = "#", Weight = 0.5 }, new() { Header = "المورد", Weight = 1.8 }, new() { Header = "أول المدة", IsNumeric = true }, new() { Header = "المرتجعات", IsNumeric = true }, new() { Header = "سندات الدفع", IsNumeric = true }, new() { Header = "آخر المدة", IsNumeric = true } },
                    SupplierStatementsReport.Select(r => (IReadOnlyList<string>)new[] { r.RowNumber.ToString(), r.SupplierName, r.OpeningBalance.ToAmountString(), r.PurchaseReturns.ToAmountString(), r.PaymentVouchers.ToAmountString(), r.ClosingBalance.ToAmountString() }).ToList(),
                    new List<string> { "", "الإجمالي", TotalOpeningBalance.ToAmountString(), TotalStatementReturns.ToAmountString(), TotalPaymentVouchers.ToAmountString(), TotalClosingBalance.ToAmountString() }),
                _ => ("تقرير فواتير المشتريات", "PurchaseInvoices",
                    new List<ExportColumn> { new() { Header = "#", Weight = 0.5 }, new() { Header = "رقم الفاتورة", Weight = 1.2 }, new() { Header = "المورد", Weight = 1.8 }, new() { Header = "الإجمالي", IsNumeric = true }, new() { Header = "المدفوع", IsNumeric = true }, new() { Header = "المتبقي", IsNumeric = true }, new() { Header = "الحالة" } },
                    _allInvoices.Select(r => (IReadOnlyList<string>)new[] { r.RowNumber.ToString(), r.InvoiceNumber, r.SupplierName, r.TotalAmount.ToAmountString(), r.PaidAmount.ToAmountString(), r.RemainingAmount.ToAmountString(), r.Status }).ToList(),
                    new List<string> { "", "الإجمالي", $"{TotalInvoicesCount} فاتورة", TotalPurchasesAmount.ToAmountString(), PaidInvoicesAmount.ToAmountString(), UnpaidInvoicesAmount.ToAmountString(), "" })
            };
        }

        private async Task ExportExcelAsync()
        {
            try
            {
                var d = BuildExportData();
                if (d.rows.Count == 0) { _msg.Show("لا توجد بيانات للتصدير.", Title, MessageType.Information); return; }
                CompanySetting? comp = null;
                try { comp = await _settings.GetCompanyAsync(); } catch { }
                var path = ReportExporter.ExportToExcel(d.title, d.file, d.cols, d.rows, d.summary, ReportExporter.FormatPeriod(FromDate, ToDate), comp);
                if (path != null) _msg.Show($"تم تصدير التقرير إلى Excel بنجاح:\n{path}", Title, MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ExportPdfAsync()
        {
            try
            {
                var d = BuildExportData();
                if (d.rows.Count == 0) { _msg.Show("لا توجد بيانات للتصدير.", Title, MessageType.Information); return; }
                CompanySetting? comp = null;
                try { comp = await _settings.GetCompanyAsync(); } catch { }
                var path = ReportExporter.ExportToPdfFile(comp, d.title, d.file, ReportExporter.FormatPeriod(FromDate, ToDate), d.cols, d.rows, d.summary);
                if (path != null) _msg.Show($"تم تصدير التقرير إلى PDF بنجاح:\n{path}", Title, MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task PrintAsync()
        {
            try
            {
                var d = BuildExportData();
                if (d.rows.Count == 0) { _msg.Show("لا توجد بيانات للطباعة.", Title, MessageType.Information); return; }
                CompanySetting? comp = null;
                try { comp = await _settings.GetCompanyAsync(); } catch { }
                ReportExporter.PrintReport(comp, d.title, ReportExporter.FormatPeriod(FromDate, ToDate), d.cols, d.rows, d.summary);
            }
            catch (Exception ex) { Fail(ex); }
        }
    }
}
