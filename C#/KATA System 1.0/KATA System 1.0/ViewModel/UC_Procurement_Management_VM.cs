using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel
{
    public class PurchaseDetailRow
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

    public partial class PurchaseInvoiceRow : ObservableObject
    {
        public int Id { get; set; }
        public string InvoiceNumber { get; set; } = string.Empty;
        public DateTime InvoiceDate { get; set; }
        public string OperationType { get; set; } = "فاتورة شراء";
        public string SupplierName { get; set; } = string.Empty;
        public decimal TotalAmount { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal RemainingAmount { get; set; }
        public string Status { get; set; } = string.Empty;
        [ObservableProperty] private bool _isSelected;
        [ObservableProperty] private bool _isExpanded;
        public ObservableCollection<PurchaseDetailRow> Items { get; } = new();
    }

    /// <summary>إدارة المشتريات: قائمة الفواتير بفلاتر وفرز وبحث، مع أصناف كل فاتورة عند التوسيع</summary>
    public partial class UC_Procurement_Management_VM : ObservableObject
    {
        private readonly IPurchaseService _svc;
        private readonly IMessageService _msg;
        private List<PurchaseInvoice> _loaded = new();
        private string _sortColumn = string.Empty;
        private bool _sortDesc;
        private bool _ready;

        private static readonly string All = "الكل";

        public UC_Procurement_Management_VM(IPurchaseService svc, IMessageService msg)
        {
            _svc = svc; _msg = msg;
            LoadInvoicesCommand = new AsyncRelayCommand(LoadAsync);
            ResetFiltersCommand = new AsyncRelayCommand(ResetAsync);
            ClearSearchCommand = new RelayCommand(() => SearchText = string.Empty);
            SortByColumnCommand = new RelayCommand<string>(SortByColumn);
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

        public ObservableCollection<Supplier> Suppliers { get; } = new();
        public ObservableCollection<Warehouse> Warehouses { get; } = new();
        public ObservableCollection<string> PaymentMethods { get; } = new();
        public ObservableCollection<string> StatusOptions { get; } = new();
        public ObservableCollection<PurchaseInvoiceRow> Invoices { get; } = new();

        [ObservableProperty] private Supplier? _selectedSupplier;
        [ObservableProperty] private Warehouse? _selectedWarehouse;
        [ObservableProperty] private string _selectedPaymentMethod = All;
        [ObservableProperty] private string _selectedStatus = All;
        [ObservableProperty] private DateTime? _filterDate;
        [ObservableProperty] private string _searchText = string.Empty;
        [ObservableProperty] private string _selectedSortOption = "Default";
        [ObservableProperty] private PurchaseInvoiceRow? _selectedInvoice;
        [ObservableProperty] private bool _isAllInvoicesSelected;

        partial void OnSearchTextChanged(string value) => Rebuild();
        partial void OnSelectedSortOptionChanged(string value) { _sortColumn = string.Empty; Rebuild(); }
        partial void OnIsAllInvoicesSelectedChanged(bool value) { foreach (var r in Invoices) r.IsSelected = value; }

        private void Fail(Exception ex)
        {
            if (ex is ValidationException) _msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning);
            else _msg.Show("حدث خطأ غير متوقع.", "إدارة المشتريات", MessageType.Error, details: ex.GetBaseException().Message);
        }

        // إعادة قراءة القوائم والجدول بعد أي حفظ أو اعتماد، مع بقاء الفلاتر كما هي
        private async Task RefreshAllAsync()
        {
            try
            {
                if (!_ready) return;
                var lk = await _svc.GetLookupsAsync();
                var sup = new List<Supplier> { Suppliers[0] }; sup.AddRange(lk.Suppliers);
                var wh = new List<Warehouse> { Warehouses[0] }; wh.AddRange(lk.Warehouses);
                LiveData.Merge(Suppliers, sup, s => s.Id, SelectedSupplier?.Id);
                LiveData.Merge(Warehouses, wh, w => w.Id, SelectedWarehouse?.Id);
                await LoadAsync();
            }
            catch { /* تحديث خلفي */ }
        }

        private async Task InitAsync()
        {
            try
            {
                var lk = await _svc.GetLookupsAsync();
                Suppliers.Add(new Supplier { Id = 0, Name = All }); foreach (var s in lk.Suppliers) Suppliers.Add(s);
                Warehouses.Add(new Warehouse { Id = 0, Name = All }); foreach (var w in lk.Warehouses) Warehouses.Add(w);
                SelectedSupplier = Suppliers[0]; SelectedWarehouse = Warehouses[0];
                _ready = true;
                await LoadAsync();
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ResetAsync()
        {
            SelectedSupplier = Suppliers.FirstOrDefault(); SelectedWarehouse = Warehouses.FirstOrDefault();
            SelectedPaymentMethod = All; SelectedStatus = All; FilterDate = null; SearchText = string.Empty; SelectedSortOption = "Default";
            await LoadAsync();
        }

        private async Task LoadAsync()
        {
            if (!_ready) return;
            try
            {
                var f = new PurchaseFilter
                {
                    SupplierId = SelectedSupplier is { Id: > 0 } s ? s.Id : null,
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

        private void SortByColumn(string? col)
        {
            if (string.IsNullOrEmpty(col)) return;
            _sortDesc = _sortColumn == col && !_sortDesc;
            _sortColumn = col;
            Rebuild();
        }

        private void Rebuild()
        {
            IEnumerable<PurchaseInvoice> q = _loaded;
            var key = (SearchText ?? string.Empty).Trim();
            if (key.Length > 0)
                q = q.Where(p => p.DocumentNumber.Contains(key, StringComparison.OrdinalIgnoreCase)
                              || PurchaseLabels.Status(p.Status).Contains(key, StringComparison.OrdinalIgnoreCase)
                              || "فاتورة شراء".Contains(key, StringComparison.OrdinalIgnoreCase)
                              || p.Supplier.Name.Contains(key, StringComparison.OrdinalIgnoreCase));

            if (_sortColumn.Length > 0)
            {
                Func<PurchaseInvoice, object> k = _sortColumn switch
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
                var row = new PurchaseInvoiceRow
                {
                    Id = p.Id, InvoiceNumber = p.DocumentNumber, InvoiceDate = p.DocumentDate, SupplierName = p.Supplier.Name,
                    TotalAmount = p.NetTotal, PaidAmount = p.PaidAmount, RemainingAmount = p.RemainingAmount, Status = PurchaseLabels.Status(p.Status)
                };
                foreach (var l in p.Lines.OrderBy(l => l.Id))
                    row.Items.Add(new PurchaseDetailRow
                    {
                        Barcode = l.ItemUnit.Barcodes.OrderByDescending(b => b.IsPrimary).Select(b => b.Barcode).FirstOrDefault() ?? string.Empty,
                        ItemName = l.Item.Name, UnitName = l.ItemUnit.Unit?.Name ?? string.Empty,
                        Quantity = l.Quantity, UnitPrice = l.UnitPrice, Discount = l.DiscountAmount, Tax = l.TaxAmount, LineTotal = l.LineTotal
                    });
                Invoices.Add(row);
            }
        }
    }
}
