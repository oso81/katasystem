using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Helpers;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Warehouse_VM
{
    public partial class StockBalanceItemRow : ObservableObject
    {
        public int RowNumber { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string UnitName { get; set; } = string.Empty;
        public decimal Quantity { get; set; }
        public decimal MinLimit { get; set; }
        public decimal MaxLimit { get; set; }
        public string Status { get; set; } = string.Empty;
        [ObservableProperty] private bool _isSelected;
    }

    /// <summary>أرصدة المخزون حسب المخزن والتصنيف والصنف. للعرض فقط.</summary>
    public partial class UC_Stock_Balance_VM : ObservableObject
    {
        private readonly IStockService _svc;
        private readonly IMessageService _msg;

        public UC_Stock_Balance_VM(IStockService svc, IMessageService msg)
        {
            _svc = svc; _msg = msg;
            LoadStockCommand = new AsyncRelayCommand(LoadAsync);
            PrintCommand = new AsyncRelayCommand(PrintListAsync);
            ExportCommand = new AsyncRelayCommand(ExportPdfAsync);
            ListCommand = new AsyncRelayCommand(ExportExcelAsync);
            _ = InitAsync();
            LiveData.Register(this, static vm => _ = vm.LoadAsync());
        }

        public IAsyncRelayCommand LoadStockCommand { get; }
        public IAsyncRelayCommand PrintCommand { get; }
        public IAsyncRelayCommand ExportCommand { get; }
        public IAsyncRelayCommand ListCommand { get; }
        public ObservableCollection<Warehouse> Warehouses { get; } = new();
        public ObservableCollection<ItemCategory> Categories { get; } = new();
        public ObservableCollection<StockItemOption> Items { get; } = new();
        public ObservableCollection<StockBalanceItemRow> StockItems { get; } = new();

        [ObservableProperty] private Warehouse? _selectedWarehouse;
        [ObservableProperty] private ItemCategory? _selectedCategory;
        [ObservableProperty] private StockItemOption? _selectedItem;
        [ObservableProperty] private StockBalanceItemRow? _selectedStockItem;
        [ObservableProperty] private bool _isAllItemsSelected;
        [ObservableProperty] private decimal _totalQuantity;
        [ObservableProperty] private int _totalItemsCount;
        [ObservableProperty] private int _lowStockItemsCount;

        partial void OnIsAllItemsSelectedChanged(bool value)
        {
            foreach (var r in StockItems) r.IsSelected = value;
        }

        private void Fail(Exception ex)
        {
            if (ex is ValidationException) _msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning);
            else _msg.Show("حدث خطأ غير متوقع.", "أرصدة المخزون", MessageType.Error, details: ex.GetBaseException().Message);
        }

        private async Task InitAsync()
        {
            try
            {
                var l = await _svc.GetLookupsAsync();
                var wId = SelectedWarehouse?.Id; var cId = SelectedCategory?.Id; var iId = SelectedItem?.Id;
                Warehouses.Clear(); Categories.Clear(); Items.Clear();
                Warehouses.Add(new Warehouse { Id = 0, Name = "كل المخازن" });
                foreach (var w in l.Warehouses) Warehouses.Add(w);
                Categories.Add(new ItemCategory { Id = 0, Name = "كل التصنيفات" });
                foreach (var c in l.Categories) Categories.Add(c);
                Items.Add(new StockItemOption { Id = 0, Name = "كل الأصناف" });
                foreach (var i in l.Items) Items.Add(i);
                SelectedWarehouse = Warehouses.FirstOrDefault(x => x.Id == (wId ?? l.DefaultWarehouseId ?? 0)) ?? Warehouses[0];
                SelectedCategory = Categories.FirstOrDefault(x => x.Id == (cId ?? 0)) ?? Categories[0];
                SelectedItem = Items.FirstOrDefault(x => x.Id == (iId ?? 0)) ?? Items[0];
                await LoadAsync();
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task LoadAsync()
        {
            try
            {
                int? w = SelectedWarehouse is { Id: > 0 } ? SelectedWarehouse.Id : null;
                int? c = SelectedCategory is { Id: > 0 } ? SelectedCategory.Id : null;
                int? i = SelectedItem is { Id: > 0 } ? SelectedItem.Id : null;
                var rows = await _svc.GetBalancesAsync(w, c, i);
                StockItems.Clear();
                int n = 0;
                foreach (var r in rows)
                    StockItems.Add(new StockBalanceItemRow
                    {
                        RowNumber = ++n, ItemName = r.ItemName, CategoryName = r.CategoryName, UnitName = r.UnitName,
                        Quantity = r.Quantity, MinLimit = r.MinLimit, MaxLimit = r.MaxLimit, Status = r.Status
                    });
                TotalItemsCount = rows.Count;
                TotalQuantity = rows.Sum(r => r.Quantity);
                LowStockItemsCount = rows.Count(r => r.Status == "تحت الحد");
                IsAllItemsSelected = false;
            }
            catch (Exception ex) { Fail(ex); }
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
                new() { Header = "الصنف", Weight = 2.2 },
                new() { Header = "التصنيف", Weight = 1.2 },
                new() { Header = "الوحدة", Weight = 0.9 },
                new() { Header = "الكمية المتوفرة", IsNumeric = true, Weight = 1.1 },
                new() { Header = "الحد الأدنى", IsNumeric = true, Weight = 0.9 },
                new() { Header = "الحد الأعلى", IsNumeric = true, Weight = 0.9 },
                new() { Header = "الحالة", Weight = 0.9 }
            };
            var rows = StockItems.Select(r => (IReadOnlyList<string>)new[]
            {
                r.RowNumber.ToString(), r.ItemName, r.CategoryName, r.UnitName,
                r.Quantity.ToString("N2"), r.MinLimit.ToString("N2"), r.MaxLimit.ToString("N2"), r.Status
            }).ToList();
            var sum = new[] { "", $"الإجمالي ({TotalItemsCount} صنف)", "", "", TotalQuantity.ToString("N2"), "", "", $"تحت الحد: {LowStockItemsCount}" };
            return (cols, rows, sum);
        }

        private async Task PrintListAsync()
        {
            try
            {
                if (StockItems.Count == 0) { _msg.Show("لا توجد أرصدة مخزون للطباعة.", "أرصدة المخزون", MessageType.Information); return; }
                var (cols, rows, sum) = BuildExportData();
                ReportExporter.PrintReport(await GetCompanySafeAsync(), "أرصدة المخزون", $"المستودع: {SelectedWarehouse?.Name ?? "الكل"}", cols, rows, sum);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ExportPdfAsync()
        {
            try
            {
                if (StockItems.Count == 0) { _msg.Show("لا توجد أرصدة مخزون للتصدير.", "أرصدة المخزون", MessageType.Information); return; }
                var (cols, rows, sum) = BuildExportData();
                var path = ReportExporter.ExportToPdfFile(await GetCompanySafeAsync(), "أرصدة المخزون", "StockBalances", $"المستودع: {SelectedWarehouse?.Name ?? "الكل"}", cols, rows, sum);
                if (path != null) _msg.Show($"تم تصدير أرصدة المخزون إلى PDF:\n{path}", "أرصدة المخزون", MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ExportExcelAsync()
        {
            try
            {
                if (StockItems.Count == 0) { _msg.Show("لا توجد أرصدة مخزون للتصدير.", "أرصدة المخزون", MessageType.Information); return; }
                var (cols, rows, sum) = BuildExportData();
                var path = ReportExporter.ExportToExcel("أرصدة المخزون", "StockBalances", cols, rows, sum, $"المستودع: {SelectedWarehouse?.Name ?? "الكل"}", await GetCompanySafeAsync());
                if (path != null) _msg.Show($"تم تصدير أرصدة المخزون إلى Excel:\n{path}", "أرصدة المخزون", MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }
    }
}
