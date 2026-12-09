using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Helpers;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Sales_VM
{
    public class SalesDetailRow
    {
        public string Barcode { get; set; } = string.Empty;
        public string ItemName { get; set; } = string.Empty;
        public string UnitName { get; set; } = string.Empty;
        public decimal Quantity { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal Discount { get; set; }
        public decimal Tax { get; set; }
        public decimal LineTotal { get; set; }
    }

    public partial class SalesInvoiceRow : ObservableObject
    {
        public int Id { get; set; }
        public string InvoiceNumber { get; set; } = string.Empty;
        public DateTime InvoiceDate { get; set; }
        public string OperationType { get; set; } = "فاتورة مبيعات";
        public string CustomerName { get; set; } = string.Empty;
        public decimal TotalAmount { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal RemainingAmount { get; set; }
        public string Status { get; set; } = string.Empty;
        [ObservableProperty] private bool _isSelected;
        [ObservableProperty] private bool _isExpanded;
        public ObservableCollection<SalesDetailRow> Items { get; } = new();
    }

    /// <summary>إدارة المبيعات: قائمة الفواتير بفلاتر وفرز وبحث، مع أصناف كل فاتورة عند التوسيع</summary>
    public partial class UC_Sales_Management_VM : ObservableObject
    {
        private readonly ISalesService _svc;
        private readonly IMessageService _msg;
        private List<SalesInvoice> _loaded = new();
        private string _sortColumn = string.Empty;
        private bool _sortDesc;
        private bool _ready;

        private static readonly string All = "الكل";

        public UC_Sales_Management_VM(ISalesService svc, IMessageService msg)
        {
            _svc = svc; _msg = msg;
            LoadInvoicesCommand = new AsyncRelayCommand(LoadAsync);
            ResetFiltersCommand = new AsyncRelayCommand(ResetAsync);
            ClearSearchCommand = new RelayCommand(() => SearchText = string.Empty);
            SortByColumnCommand = new RelayCommand<string>(SortByColumn);
            SearchCommand = new RelayCommand(Rebuild);
            PrintCommand = new AsyncRelayCommand(PrintListAsync);
            ExportCommand = new AsyncRelayCommand(ExportPdfAsync);
            ListCommand = new AsyncRelayCommand(ExportExcelAsync);
            PaymentMethods.Add(All); foreach (var p in PurchaseLabels.PaymentNames) PaymentMethods.Add(p);
            StatusOptions.Add(All); foreach (var s in PurchaseLabels.StatusNames) StatusOptions.Add(s);
            SelectedPaymentMethod = All; SelectedStatus = All;
            _ = InitAsync();
            LiveData.Register(this, static vm => _ = vm.RefreshAllAsync());
        }

        public IAsyncRelayCommand LoadInvoicesCommand { get; }
        public IAsyncRelayCommand ResetFiltersCommand { get; }
        public IRelayCommand ClearSearchCommand { get; }
        public IRelayCommand<string> SortByColumnCommand { get; }
        public IRelayCommand SearchCommand { get; }
        public IAsyncRelayCommand PrintCommand { get; }
        public IAsyncRelayCommand ExportCommand { get; }
        public IAsyncRelayCommand ListCommand { get; }

        public ObservableCollection<Customer> Customers { get; } = new();
        public ObservableCollection<Warehouse> Warehouses { get; } = new();
        public ObservableCollection<string> PaymentMethods { get; } = new();
        public ObservableCollection<string> StatusOptions { get; } = new();
        public ObservableCollection<SalesInvoiceRow> Invoices { get; } = new();

        [ObservableProperty] private Customer? _selectedCustomer;
        [ObservableProperty] private Warehouse? _selectedWarehouse;
        [ObservableProperty] private string _selectedPaymentMethod = All;
        [ObservableProperty] private string _selectedStatus = All;
        [ObservableProperty] private DateTime? _filterDate;
        [ObservableProperty] private string _searchText = string.Empty;
        [ObservableProperty] private string _selectedSortOption = "Default";
        [ObservableProperty] private SalesInvoiceRow? _selectedInvoice;
        [ObservableProperty] private bool _isAllInvoicesSelected;

        partial void OnSearchTextChanged(string value) => Rebuild();
        partial void OnSelectedSortOptionChanged(string value) { _sortColumn = string.Empty; Rebuild(); }
        partial void OnIsAllInvoicesSelectedChanged(bool value) { foreach (var r in Invoices) r.IsSelected = value; }

        private void Fail(Exception ex)
        {
            if (ex is ValidationException) _msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning);
            else _msg.Show("حدث خطأ غير متوقع.", "إدارة المبيعات", MessageType.Error, details: ex.GetBaseException().Message);
        }

        // إعادة قراءة القوائم والجدول بعد أي حفظ أو اعتماد، مع بقاء الفلاتر كما هي
        private async Task RefreshAllAsync()
        {
            try
            {
                if (!_ready) return;
                var lk = await _svc.GetLookupsAsync(SalesInvoiceType.Normal);
                var sup = new List<Customer> { Customers[0] }; sup.AddRange(lk.Customers);
                var wh = new List<Warehouse> { Warehouses[0] }; wh.AddRange(lk.Warehouses);
                LiveData.Merge(Customers, sup, s => s.Id, SelectedCustomer?.Id);
                LiveData.Merge(Warehouses, wh, w => w.Id, SelectedWarehouse?.Id);
                await LoadAsync();
            }
            catch { /* تحديث خلفي */ }
        }

        private async Task InitAsync()
        {
            try
            {
                var lk = await _svc.GetLookupsAsync(SalesInvoiceType.Normal);
                Customers.Add(new Customer { Id = 0, Name = All }); foreach (var s in lk.Customers) Customers.Add(s);
                Warehouses.Add(new Warehouse { Id = 0, Name = All }); foreach (var w in lk.Warehouses) Warehouses.Add(w);
                SelectedCustomer = Customers[0]; SelectedWarehouse = Warehouses[0];
                _ready = true;
                await LoadAsync();
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ResetAsync()
        {
            SelectedCustomer = Customers.FirstOrDefault(); SelectedWarehouse = Warehouses.FirstOrDefault();
            SelectedPaymentMethod = All; SelectedStatus = All; FilterDate = null; SearchText = string.Empty; SelectedSortOption = "Default";
            await LoadAsync();
        }

        private async Task LoadAsync()
        {
            if (!_ready) return;
            try
            {
                var f = new SalesFilter
                {
                    CustomerId = SelectedCustomer is { Id: > 0 } s ? s.Id : null,
                    WarehouseId = SelectedWarehouse is { Id: > 0 } w ? w.Id : null,
                    PaymentMethod = SelectedPaymentMethod == All ? null : PurchaseLabels.ParsePayment(SelectedPaymentMethod),
                    Status = SelectedStatus == All ? null : PurchaseLabels.ParseStatus(SelectedStatus),
                    Date = FilterDate
                };
                _loaded = await _svc.GetInvoicesAsync(f);
                Rebuild();
            }
            catch (Exception ex) { Fail(ex); }
        }

        private static string OpName(SalesInvoice p) => p.InvoiceType == SalesInvoiceType.Quick ? "بيع سريع" : "فاتورة مبيعات";
        private static string StatusText(SalesInvoice p) => p.IsOnHold && p.Status == DocumentStatus.Draft ? "معلّقة" : PurchaseLabels.Status(p.Status);

        private void SortByColumn(string? col)
        {
            if (string.IsNullOrEmpty(col)) return;
            _sortDesc = _sortColumn == col && !_sortDesc;
            _sortColumn = col;
            Rebuild();
        }

        private void Rebuild()
        {
            IEnumerable<SalesInvoice> q = _loaded;
            var key = (SearchText ?? string.Empty).Trim();
            if (key.Length > 0)
                q = q.Where(p => p.DocumentNumber.Contains(key, StringComparison.OrdinalIgnoreCase)
                              || StatusText(p).Contains(key, StringComparison.OrdinalIgnoreCase)
                              || OpName(p).Contains(key, StringComparison.OrdinalIgnoreCase)
                              || (p.Customer?.Name ?? "نقدي").Contains(key, StringComparison.OrdinalIgnoreCase));

            if (_sortColumn.Length > 0)
            {
                Func<SalesInvoice, object> k = _sortColumn switch
                {
                    "InvoiceNumber" => p => p.DocumentNumber,
                    "InvoiceDate" => p => p.DocumentDate,
                    "TotalAmount" => p => p.NetTotal,
                    "PaidAmount" => p => p.PaidAmount,
                    "RemainingAmount" => p => p.RemainingAmount,
                    "Status" => p => (int)p.Status,
                    _ => p => p.Id
                };
                q = _sortDesc ? q.OrderByDescending(k) : q.OrderBy(k);
            }
            else
            {
                q = SelectedSortOption switch
                {
                    "DateAsc" => q.OrderBy(p => p.DocumentDate).ThenBy(p => p.Id),
                    "AmountDesc" => q.OrderByDescending(p => p.NetTotal),
                    "AmountAsc" => q.OrderBy(p => p.NetTotal),
                    "InvoiceAsc" => q.OrderBy(p => p.DocumentNumber),
                    _ => q.OrderByDescending(p => p.DocumentDate).ThenByDescending(p => p.Id)
                };
            }

            Invoices.Clear();
            foreach (var p in q)
            {
                var row = new SalesInvoiceRow
                {
                    Id = p.Id, OperationType = OpName(p), InvoiceNumber = p.DocumentNumber, InvoiceDate = p.DocumentDate, CustomerName = p.Customer?.Name ?? "عميل نقدي",
                    TotalAmount = p.NetTotal, PaidAmount = p.PaidAmount, RemainingAmount = p.RemainingAmount, Status = StatusText(p)
                };
                foreach (var l in p.Lines.OrderBy(l => l.Id))
                    row.Items.Add(new SalesDetailRow
                    {
                        Barcode = l.ItemUnit.Barcodes.OrderByDescending(b => b.IsPrimary).Select(b => b.Barcode).FirstOrDefault() ?? string.Empty,
                        ItemName = l.Item.Name, UnitName = l.ItemUnit.Unit?.Name ?? string.Empty,
                        Quantity = l.Quantity, UnitPrice = l.UnitPrice, Discount = l.DiscountAmount, Tax = l.TaxAmount, LineTotal = l.LineTotal
                    });
                Invoices.Add(row);
            }
        }

        private static async Task<CompanySetting?> GetCompanySafeAsync()
        {
            if (App.Services?.GetService(typeof(ISettingsService)) is ISettingsService st)
                try { return await st.GetCompanyAsync(); } catch { }
            return null;
        }

        private (List<ExportColumn> Cols, List<IReadOnlyList<string>> Rows, IReadOnlyList<string> Summary) BuildExportData()
        {
            var cols = new List<ExportColumn>
            {
                new() { Header = "م", Weight = 0.5 },
                new() { Header = "رقم الفاتورة", Weight = 1.2 },
                new() { Header = "التاريخ", Weight = 1.0 },
                new() { Header = "النوع", Weight = 1.1 },
                new() { Header = "العميل", Weight = 1.8 },
                new() { Header = "الإجمالي", IsNumeric = true, Weight = 1.1 },
                new() { Header = "المدفوع", IsNumeric = true, Weight = 1.1 },
                new() { Header = "المتبقي", IsNumeric = true, Weight = 1.1 },
                new() { Header = "الحالة", Weight = 0.9 }
            };
            var rows = Invoices.Select((r, i) => (IReadOnlyList<string>)new[]
            {
                (i + 1).ToString(), r.InvoiceNumber, r.InvoiceDate.ToString("yyyy/MM/dd"), r.OperationType,
                r.CustomerName, r.TotalAmount.ToAmountString(), r.PaidAmount.ToAmountString(), r.RemainingAmount.ToAmountString(), r.Status
            }).ToList();
            var sum = new[]
            {
                "", "", "", "", $"الإجمالي ({Invoices.Count} فاتورة)",
                Invoices.Sum(r => r.TotalAmount).ToAmountString(),
                Invoices.Sum(r => r.PaidAmount).ToAmountString(),
                Invoices.Sum(r => r.RemainingAmount).ToAmountString(), ""
            };
            return (cols, rows, sum);
        }

        private async Task PrintListAsync()
        {
            try
            {
                if (Invoices.Count == 0) { _msg.Show("لا توجد فواتير مبيعات للطباعة.", "إدارة المبيعات", MessageType.Information); return; }
                var (cols, rows, sum) = BuildExportData();
                ReportExporter.PrintReport(await GetCompanySafeAsync(), "قائمة فواتير المبيعات", $"عدد الفواتير: {Invoices.Count}", cols, rows, sum);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ExportPdfAsync()
        {
            try
            {
                if (Invoices.Count == 0) { _msg.Show("لا توجد فواتير مبيعات للتصدير.", "إدارة المبيعات", MessageType.Information); return; }
                var (cols, rows, sum) = BuildExportData();
                var path = ReportExporter.ExportToPdfFile(await GetCompanySafeAsync(), "قائمة فواتير المبيعات", "SalesList", $"عدد الفواتير: {Invoices.Count}", cols, rows, sum);
                if (path != null) _msg.Show($"تم تصدير قائمة فواتير المبيعات إلى PDF:\n{path}", "إدارة المبيعات", MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ExportExcelAsync()
        {
            try
            {
                if (Invoices.Count == 0) { _msg.Show("لا توجد فواتير مبيعات للتصدير.", "إدارة المبيعات", MessageType.Information); return; }
                var (cols, rows, sum) = BuildExportData();
                var path = ReportExporter.ExportToExcel("قائمة فواتير المبيعات", "SalesList", cols, rows, sum, $"عدد الفواتير: {Invoices.Count}", await GetCompanySafeAsync());
                if (path != null) _msg.Show($"تم تصدير قائمة فواتير المبيعات إلى Excel:\n{path}", "إدارة المبيعات", MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }
    }
}
