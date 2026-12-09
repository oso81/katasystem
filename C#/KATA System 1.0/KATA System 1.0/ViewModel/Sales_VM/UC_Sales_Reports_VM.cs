using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Helpers;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Sales_VM
{
    public partial class UC_Sales_Reports_VM : ObservableObject, ICardHost
    {
        private const string Title = "تقارير المبيعات";
        private const int PageSize = 50;
        private readonly IOperationalReportService _reports;
        private readonly ICustomerService _customers;
        private readonly ISettingsService _settings;
        private readonly IMessageService _msg;
        private readonly Customer _allCustomer = new() { Id = 0, Name = "كل العملاء" };
        private List<SalesInvoiceReportRow> _allInvoices = new();
        private int _page = 1;
        private string _periodMode = "Month";

        public UC_Sales_Reports_VM(IOperationalReportService reports, ICustomerService customers, ISettingsService settings, IMessageService msg)
        {
            _reports = reports;
            _customers = customers;
            _settings = settings;
            _msg = msg;

            LoadSalesInvoicesReportCommand = new AsyncRelayCommand(LoadInvoicesAsync);
            LoadByCustomerReportCommand = new AsyncRelayCommand(LoadByCustomerAsync);
            LoadByPeriodReportCommand = new AsyncRelayCommand(LoadByPeriodAsync);
            LoadCustomerStatementReportCommand = new AsyncRelayCommand(LoadStatementsAsync);
            SelectPeriodCommand = new AsyncRelayCommand<string>(SelectPeriodAsync);
            PreviousPageCommand = new RelayCommand(() => { if (_page > 1) { _page--; ApplyPage(); } });
            NextPageCommand = new RelayCommand(() => { if (_page * PageSize < _allInvoices.Count) { _page++; ApplyPage(); } });
            CloseCommand = new RelayCommand(() => CloseRequested?.Invoke());
            ExportExcelCommand = new AsyncRelayCommand(ExportExcelAsync);
            ExportPdfCommand = new AsyncRelayCommand(ExportPdfAsync);
            PrintCommand = new AsyncRelayCommand(PrintAsync);

            FromDate = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            ToDate = DateTime.Today;
            _ = InitAsync();
        }

        public Action? CloseRequested { get; set; }
        public IAsyncRelayCommand LoadSalesInvoicesReportCommand { get; }
        public IAsyncRelayCommand LoadByCustomerReportCommand { get; }
        public IAsyncRelayCommand LoadByPeriodReportCommand { get; }
        public IAsyncRelayCommand LoadCustomerStatementReportCommand { get; }
        public IAsyncRelayCommand<string> SelectPeriodCommand { get; }
        public IRelayCommand PreviousPageCommand { get; }
        public IRelayCommand NextPageCommand { get; }
        public IRelayCommand CloseCommand { get; }
        public IAsyncRelayCommand ExportExcelCommand { get; }
        public IAsyncRelayCommand ExportPdfCommand { get; }
        public IAsyncRelayCommand PrintCommand { get; }

        public ObservableCollection<Customer> Customers { get; } = new();
        public ObservableCollection<SalesInvoiceReportRow> SalesInvoicesReport { get; } = new();
        public ObservableCollection<SalesByCustomerRow> SalesByCustomerReport { get; } = new();
        public ObservableCollection<PeriodTrendPoint> PeriodTrendPoints { get; } = new();
        public ObservableCollection<CustomerStatementSummaryRow> CustomerStatementsReport { get; } = new();

        [ObservableProperty] private int _selectedReportTabIndex;
        [ObservableProperty] private Customer? _selectedCustomer;
        [ObservableProperty] private DateTime? _fromDate;
        [ObservableProperty] private DateTime? _toDate;

        [ObservableProperty] private decimal _totalSalesAmount;
        [ObservableProperty] private int _totalInvoicesCount;
        [ObservableProperty] private decimal _totalCollectedAmount;
        [ObservableProperty] private decimal _totalRemainingAmount;

        [ObservableProperty] private int _totalCustomerInvoicesCount;
        [ObservableProperty] private decimal _totalCustomerSalesAmount;

        [ObservableProperty] private decimal _periodTotalSales;
        [ObservableProperty] private int _periodInvoicesCount;
        [ObservableProperty] private decimal _periodNetProfit;

        [ObservableProperty] private decimal _totalOpeningBalance;
        [ObservableProperty] private decimal _totalStatementSales;
        [ObservableProperty] private decimal _totalStatementReturns;
        [ObservableProperty] private decimal _totalReceiptVouchers;
        [ObservableProperty] private decimal _totalClosingBalance;

        private void Fail(Exception ex)
        {
            if (ex is ValidationException) _msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning);
            else _msg.Show("حدث خطأ غير متوقع.", Title, MessageType.Error, details: ex.GetBaseException().Message);
        }

        private async Task InitAsync()
        {
            try
            {
                List<Customer> list;
                try { list = await _customers.GetAllAsync(); } catch { list = new(); }
                Customers.Clear();
                Customers.Add(_allCustomer);
                foreach (var c in list.Where(x => x.IsActive)) Customers.Add(c);
                SelectedCustomer = _allCustomer;

                await LoadInvoicesAsync();
                await LoadByCustomerAsync();
                await LoadByPeriodAsync();
                await LoadStatementsAsync();
            }
            catch (Exception ex) { Fail(ex); }
        }

        private void ApplyPage()
        {
            SalesInvoicesReport.Clear();
            foreach (var r in _allInvoices.Skip((_page - 1) * PageSize).Take(PageSize))
                SalesInvoicesReport.Add(r);
        }

        private async Task LoadInvoicesAsync()
        {
            try
            {
                var res = await _reports.GetSalesInvoicesReportAsync(SelectedCustomer?.Id, FromDate, ToDate);
                _allInvoices = res.Rows;
                _page = 1;
                TotalSalesAmount = res.TotalSalesAmount;
                TotalInvoicesCount = res.TotalInvoicesCount;
                TotalCollectedAmount = res.TotalCollectedAmount;
                TotalRemainingAmount = res.TotalRemainingAmount;
                ApplyPage();
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task LoadByCustomerAsync()
        {
            try
            {
                var rows = await _reports.GetSalesByCustomerAsync(SelectedCustomer?.Id, FromDate, ToDate);
                SalesByCustomerReport.Clear();
                foreach (var r in rows) SalesByCustomerReport.Add(r);
                TotalCustomerInvoicesCount = rows.Sum(r => r.InvoicesCount);
                TotalCustomerSalesAmount = rows.Sum(r => r.TotalSales);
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
                var res = await _reports.GetSalesPeriodReportAsync(from, to, byMonth);
                PeriodTotalSales = res.TotalSales;
                PeriodInvoicesCount = res.InvoicesCount;
                PeriodNetProfit = res.EstimatedNetProfit;
                PeriodTrendPoints.Clear();
                foreach (var p in res.Points) PeriodTrendPoints.Add(p);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task LoadStatementsAsync()
        {
            try
            {
                var rows = await _reports.GetCustomerStatementsSummaryAsync(SelectedCustomer?.Id, FromDate, ToDate);
                CustomerStatementsReport.Clear();
                foreach (var r in rows) CustomerStatementsReport.Add(r);
                TotalOpeningBalance = rows.Sum(r => r.OpeningBalance);
                TotalStatementSales = rows.Sum(r => r.TotalSales);
                TotalStatementReturns = rows.Sum(r => r.SalesReturns);
                TotalReceiptVouchers = rows.Sum(r => r.ReceiptVouchers);
                TotalClosingBalance = rows.Sum(r => r.ClosingBalance);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private (string title, string file, List<ExportColumn> cols, List<IReadOnlyList<string>> rows, List<string>? summary) BuildExportData()
        {
            return SelectedReportTabIndex switch
            {
                1 => ("المبيعات حسب العميل", "SalesByCustomer",
                    new List<ExportColumn> { new() { Header = "العميل", Weight = 2 }, new() { Header = "عدد الفواتير", IsNumeric = true }, new() { Header = "إجمالي المبيعات", IsNumeric = true, Weight = 1.3 } },
                    SalesByCustomerReport.Select(r => (IReadOnlyList<string>)new[] { r.CustomerName, r.InvoicesCount.ToString(), r.TotalSales.ToAmountString() }).ToList(),
                    new List<string> { "الإجمالي الكلي", TotalCustomerInvoicesCount.ToString(), TotalCustomerSalesAmount.ToAmountString() }),
                2 => ("المبيعات حسب الفترة", "SalesByPeriod",
                    new List<ExportColumn> { new() { Header = "الفترة", Weight = 1.5 }, new() { Header = "إجمالي المبيعات", IsNumeric = true, Weight = 1.5 } },
                    PeriodTrendPoints.Select(p => (IReadOnlyList<string>)new[] { p.PeriodLabel, p.Value.ToAmountString() }).ToList(),
                    new List<string> { $"الإجمالي ({PeriodInvoicesCount} فاتورة)", PeriodTotalSales.ToAmountString() }),
                3 => ("حركة حساب العملاء", "CustomerStatements",
                    new List<ExportColumn> { new() { Header = "#", Weight = 0.5 }, new() { Header = "العميل", Weight = 1.8 }, new() { Header = "أول المدة", IsNumeric = true }, new() { Header = "المبيعات", IsNumeric = true }, new() { Header = "المرتجعات", IsNumeric = true }, new() { Header = "سندات القبض", IsNumeric = true }, new() { Header = "آخر المدة", IsNumeric = true } },
                    CustomerStatementsReport.Select(r => (IReadOnlyList<string>)new[] { r.RowNumber.ToString(), r.CustomerName, r.OpeningBalance.ToAmountString(), r.TotalSales.ToAmountString(), r.SalesReturns.ToAmountString(), r.ReceiptVouchers.ToAmountString(), r.ClosingBalance.ToAmountString() }).ToList(),
                    new List<string> { "", "الإجمالي", TotalOpeningBalance.ToAmountString(), TotalStatementSales.ToAmountString(), TotalStatementReturns.ToAmountString(), TotalReceiptVouchers.ToAmountString(), TotalClosingBalance.ToAmountString() }),
                _ => ("تقرير فواتير المبيعات", "SalesInvoices",
                    new List<ExportColumn> { new() { Header = "#", Weight = 0.5 }, new() { Header = "رقم الفاتورة", Weight = 1.2 }, new() { Header = "التاريخ" }, new() { Header = "العميل", Weight = 1.8 }, new() { Header = "الإجمالي", IsNumeric = true }, new() { Header = "المدفوع", IsNumeric = true }, new() { Header = "المتبقي", IsNumeric = true }, new() { Header = "الحالة" } },
                    _allInvoices.Select(r => (IReadOnlyList<string>)new[] { r.RowNumber.ToString(), r.InvoiceNumber, r.InvoiceDate.ToString("yyyy/MM/dd"), r.CustomerName, r.TotalAmount.ToAmountString(), r.PaidAmount.ToAmountString(), r.RemainingAmount.ToAmountString(), r.Status }).ToList(),
                    new List<string> { "", "الإجمالي", "", $"{TotalInvoicesCount} فاتورة", TotalSalesAmount.ToAmountString(), TotalCollectedAmount.ToAmountString(), TotalRemainingAmount.ToAmountString(), "" })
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
