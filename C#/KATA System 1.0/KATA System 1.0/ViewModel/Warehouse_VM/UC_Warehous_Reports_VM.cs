using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Helpers;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Warehouse_VM
{
    public partial class UC_Warehous_Reports_VM : ObservableObject, ICardHost
    {
        private const string Title = "تقارير المخزون والمستودعات";
        private const int PageSize = 50;
        private readonly IOperationalReportService _reports;
        private readonly IWarehouseService _warehouses;
        private readonly IItemCategoryService _categories;
        private readonly IItemService _items;
        private readonly ISettingsService _settings;
        private readonly IMessageService _msg;

        private readonly Warehouse _allWh = new() { Id = 0, Name = "كل المستودعات" };
        private readonly ItemCategory _allCat = new() { Id = 0, Name = "كل التصنيفات" };
        private readonly Item _allItem = new() { Id = 0, Name = "كل الأصناف" };

        private List<StockValuationReportRow> _allValuation = new();
        private List<ItemMovementReportRow> _allMovements = new();
        private List<StockExpiryReportRow> _allExpiry = new();
        private int _page = 1;

        public UC_Warehous_Reports_VM(
            IOperationalReportService reports,
            IWarehouseService warehouses,
            IItemCategoryService categories,
            IItemService items,
            ISettingsService settings,
            IMessageService msg)
        {
            _reports = reports;
            _warehouses = warehouses;
            _categories = categories;
            _items = items;
            _settings = settings;
            _msg = msg;

            LoadStockValuationReportCommand = new AsyncRelayCommand(LoadValuationAsync);
            LoadItemMovementReportCommand = new AsyncRelayCommand(LoadMovementAsync);
            LoadExpiryReportCommand = new AsyncRelayCommand(LoadExpiryAsync);
            PreviousPageCommand = new RelayCommand(() => { if (_page > 1) { _page--; ApplyActivePage(); } });
            NextPageCommand = new RelayCommand(() => { _page++; ApplyActivePage(); });
            CloseCommand = new RelayCommand(() => CloseRequested?.Invoke());
            ExportExcelCommand = new AsyncRelayCommand(ExportExcelAsync);
            ExportPdfCommand = new AsyncRelayCommand(ExportPdfAsync);
            PrintCommand = new AsyncRelayCommand(PrintAsync);

            ExpiryFilterOptions.Add("الكل");
            ExpiryFilterOptions.Add("منتهي الصلاحية");
            ExpiryFilterOptions.Add("قريب الانتهاء");
            ExpiryFilterOptions.Add("سليم");
            SelectedExpiryFilter = "الكل";

            FromDate = new DateTime(DateTime.Today.Year, 1, 1);
            ToDate = DateTime.Today;
            _ = InitAsync();
        }

        public Action? CloseRequested { get; set; }
        public IAsyncRelayCommand LoadStockValuationReportCommand { get; }
        public IAsyncRelayCommand LoadItemMovementReportCommand { get; }
        public IAsyncRelayCommand LoadExpiryReportCommand { get; }
        public IRelayCommand PreviousPageCommand { get; }
        public IRelayCommand NextPageCommand { get; }
        public IRelayCommand CloseCommand { get; }
        public IAsyncRelayCommand ExportExcelCommand { get; }
        public IAsyncRelayCommand ExportPdfCommand { get; }
        public IAsyncRelayCommand PrintCommand { get; }

        public ObservableCollection<Warehouse> Warehouses { get; } = new();
        public ObservableCollection<ItemCategory> Categories { get; } = new();
        public ObservableCollection<Item> Items { get; } = new();
        public ObservableCollection<string> ExpiryFilterOptions { get; } = new();

        public ObservableCollection<StockValuationReportRow> StockValuationReport { get; } = new();
        public ObservableCollection<ItemMovementReportRow> ItemMovementReport { get; } = new();
        public ObservableCollection<StockExpiryReportRow> ExpiryReport { get; } = new();

        [ObservableProperty] private int _selectedReportTabIndex;
        [ObservableProperty] private Warehouse? _selectedWarehouse;
        [ObservableProperty] private ItemCategory? _selectedCategory;
        [ObservableProperty] private Item? _selectedItem;
        [ObservableProperty] private Item? _selectedMovementItem;
        [ObservableProperty] private DateTime? _fromDate;
        [ObservableProperty] private DateTime? _toDate;
        [ObservableProperty] private string _selectedExpiryFilter = "الكل";

        [ObservableProperty] private decimal _totalInventoryValue;
        [ObservableProperty] private decimal _totalStockQuantity;
        [ObservableProperty] private int _totalItemsCount;
        [ObservableProperty] private int _lowStockCount;

        [ObservableProperty] private decimal _totalInQuantity;
        [ObservableProperty] private decimal _totalOutQuantity;
        [ObservableProperty] private decimal _finalBalanceQuantity;
        [ObservableProperty] private int _totalMovementsCount;

        [ObservableProperty] private int _expiredItemsCount;
        [ObservableProperty] private int _expiringSoonCount;
        [ObservableProperty] private int _validItemsCount;
        [ObservableProperty] private int _totalExpiryRecordsCount;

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
                Warehouses.Clear(); Warehouses.Add(_allWh);
                foreach (var w in (await _warehouses.GetAllAsync()).Where(x => x.IsActive)) Warehouses.Add(w);
                SelectedWarehouse = _allWh;

                Categories.Clear(); Categories.Add(_allCat);
                foreach (var c in await _categories.GetAllAsync()) Categories.Add(c);
                SelectedCategory = _allCat;

                Items.Clear(); Items.Add(_allItem);
                List<Item> its;
                try { its = await _items.GetAllAsync(); } catch { its = new(); }
                foreach (var it in its.Where(x => x.IsActive)) Items.Add(it);
                SelectedItem = _allItem;
                SelectedMovementItem = its.FirstOrDefault(x => x.IsActive);

                await LoadValuationAsync();
                if (SelectedMovementItem != null) await LoadMovementAsync();
                await LoadExpiryAsync();
            }
            catch (Exception ex) { Fail(ex); }
        }

        private void ApplyActivePage()
        {
            if (SelectedReportTabIndex == 0)
            {
                int max = Math.Max(1, (int)Math.Ceiling(_allValuation.Count / (double)PageSize));
                _page = Math.Clamp(_page, 1, max);
                StockValuationReport.Clear();
                foreach (var r in _allValuation.Skip((_page - 1) * PageSize).Take(PageSize)) StockValuationReport.Add(r);
            }
            else if (SelectedReportTabIndex == 1)
            {
                int max = Math.Max(1, (int)Math.Ceiling(_allMovements.Count / (double)PageSize));
                _page = Math.Clamp(_page, 1, max);
                ItemMovementReport.Clear();
                foreach (var r in _allMovements.Skip((_page - 1) * PageSize).Take(PageSize)) ItemMovementReport.Add(r);
            }
            else if (SelectedReportTabIndex == 2)
            {
                int max = Math.Max(1, (int)Math.Ceiling(_allExpiry.Count / (double)PageSize));
                _page = Math.Clamp(_page, 1, max);
                ExpiryReport.Clear();
                foreach (var r in _allExpiry.Skip((_page - 1) * PageSize).Take(PageSize)) ExpiryReport.Add(r);
            }
        }

        private async Task LoadValuationAsync()
        {
            try
            {
                var res = await _reports.GetStockValuationReportAsync(SelectedWarehouse?.Id, SelectedCategory?.Id, SelectedItem?.Id);
                _allValuation = res.Rows;
                TotalInventoryValue = res.TotalInventoryValue;
                TotalStockQuantity = res.TotalStockQuantity;
                TotalItemsCount = res.TotalItemsCount;
                LowStockCount = res.LowStockCount;
                StockValuationReport.Clear();
                foreach (var r in _allValuation.Take(PageSize)) StockValuationReport.Add(r);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task LoadMovementAsync()
        {
            try
            {
                if (SelectedMovementItem == null || SelectedMovementItem.Id == 0)
                {
                    _msg.Show("اختر صنفاً محدداً لعرض كارت حركة الصنف.", Title, MessageType.Information);
                    return;
                }
                var res = await _reports.GetItemMovementReportAsync(SelectedMovementItem.Id, SelectedWarehouse?.Id, FromDate, ToDate);
                _allMovements = res.Rows;
                TotalInQuantity = res.TotalInQuantity;
                TotalOutQuantity = res.TotalOutQuantity;
                FinalBalanceQuantity = res.FinalBalanceQuantity;
                TotalMovementsCount = _allMovements.Count;
                ItemMovementReport.Clear();
                foreach (var r in _allMovements.Take(PageSize)) ItemMovementReport.Add(r);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task LoadExpiryAsync()
        {
            try
            {
                int alertDays = 30;
                try
                {
                    var g = await _settings.GetGroupAsync(WarehouseSettingKeys.Group);
                    if (g.TryGetValue(WarehouseSettingKeys.ExpiryAlertDays, out var d) && int.TryParse(d, out var parsed) && parsed > 0)
                        alertDays = parsed;
                }
                catch { }

                var res = await _reports.GetExpiryReportAsync(SelectedWarehouse?.Id, SelectedCategory?.Id, SelectedExpiryFilter, alertDays);
                _allExpiry = res.Rows;
                ExpiredItemsCount = res.ExpiredItemsCount;
                ExpiringSoonCount = res.ExpiringSoonCount;
                ValidItemsCount = res.ValidItemsCount;
                TotalExpiryRecordsCount = _allExpiry.Count;
                ExpiryReport.Clear();
                foreach (var r in _allExpiry.Take(PageSize)) ExpiryReport.Add(r);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private (string title, string file, List<ExportColumn> cols, List<IReadOnlyList<string>> rows, List<string>? summary) BuildExportData()
        {
            return SelectedReportTabIndex switch
            {
                1 => ($"حركة الصنف: {SelectedMovementItem?.Name ?? "-"}", "ItemMovementCard",
                    new List<ExportColumn> { new() { Header = "#", Weight = 0.5 }, new() { Header = "التاريخ" }, new() { Header = "نوع الحركة", Weight = 1.2 }, new() { Header = "رقم السند" }, new() { Header = "المستودع" }, new() { Header = "وارد", IsNumeric = true }, new() { Header = "منصرف", IsNumeric = true }, new() { Header = "الرصيد", IsNumeric = true } },
                    _allMovements.Select(r => (IReadOnlyList<string>)new[] { r.RowNumber.ToString(), r.MovementDate.ToString("yyyy/MM/dd"), r.MovementType, r.ReferenceNumber, r.WarehouseName, r.QuantityIn.ToString("N2"), r.QuantityOut.ToString("N2"), r.RunningBalance.ToAmountString() }).ToList(),
                    new List<string> { "", "الإجمالي", "", "", "", TotalInQuantity.ToString("N2"), TotalOutQuantity.ToString("N2"), FinalBalanceQuantity.ToString("N2") }),
                2 => ("تقرير الصلاحية وتاريخ الانتهاء", "StockExpiry",
                    new List<ExportColumn> { new() { Header = "#", Weight = 0.5 }, new() { Header = "الصنف", Weight = 1.8 }, new() { Header = "المستودع" }, new() { Header = "الكمية", IsNumeric = true }, new() { Header = "تاريخ الإنتاج" }, new() { Header = "تاريخ الانتهاء" }, new() { Header = "الأيام المتبقية", IsNumeric = true }, new() { Header = "الحالة" } },
                    _allExpiry.Select(r => (IReadOnlyList<string>)new[] { r.RowNumber.ToString(), r.ItemName, r.WarehouseName, r.Quantity.ToString("N2"), r.ValidityDate?.ToString("yyyy/MM/dd") ?? "-", r.ExpiryDate?.ToString("yyyy/MM/dd") ?? "-", r.RemainingDays.ToString(), r.ExpiryStatus }).ToList(),
                    null),
                _ => ("أرصدة وتقييم المخزون", "StockValuation",
                    new List<ExportColumn> { new() { Header = "#", Weight = 0.5 }, new() { Header = "الصنف", Weight = 1.8 }, new() { Header = "التصنيف" }, new() { Header = "الوحدة" }, new() { Header = "الكمية", IsNumeric = true }, new() { Header = "متوسط التكلفة", IsNumeric = true }, new() { Header = "إجمالي القيمة", IsNumeric = true }, new() { Header = "الحالة" } },
                    _allValuation.Select(r => (IReadOnlyList<string>)new[] { r.RowNumber.ToString(), r.ItemName, r.CategoryName, r.UnitName, r.Quantity.ToString("N2"), r.UnitCost.ToAmountString(), r.TotalValue.ToAmountString(), r.Status }).ToList(),
                    new List<string> { "", "الإجمالي", $"{TotalItemsCount} صنف", "", TotalStockQuantity.ToString("N2"), "", TotalInventoryValue.ToAmountString(), $"تحت الحد: {LowStockCount}" })
            };
        }

        private string WarehouseSubtitle() =>
            SelectedReportTabIndex == 1
                ? ReportExporter.FormatPeriod(FromDate, ToDate, $"المستودع: {SelectedWarehouse?.Name ?? "الكل"}")
                : $"المستودع: {SelectedWarehouse?.Name ?? "كل المستودعات"}";

        private async Task ExportExcelAsync()
        {
            try
            {
                var d = BuildExportData();
                if (d.rows.Count == 0) { _msg.Show("لا توجد بيانات للتصدير.", Title, MessageType.Information); return; }
                CompanySetting? comp = null;
                try { comp = await _settings.GetCompanyAsync(); } catch { }
                var path = ReportExporter.ExportToExcel(d.title, d.file, d.cols, d.rows, d.summary, WarehouseSubtitle(), comp);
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
                var path = ReportExporter.ExportToPdfFile(comp, d.title, d.file, WarehouseSubtitle(), d.cols, d.rows, d.summary);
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
                ReportExporter.PrintReport(comp, d.title, WarehouseSubtitle(), d.cols, d.rows, d.summary);
            }
            catch (Exception ex) { Fail(ex); }
        }
    }
}
