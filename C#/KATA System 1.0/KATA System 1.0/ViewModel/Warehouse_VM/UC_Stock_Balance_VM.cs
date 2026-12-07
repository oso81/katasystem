using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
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
        private bool _syncAll;

        public UC_Stock_Balance_VM(IStockService svc, IMessageService msg)
        {
            _svc = svc; _msg = msg;
            LoadStockCommand = new AsyncRelayCommand(LoadAsync);
            _ = InitAsync();
            LiveData.Register(this, static vm => _ = vm.LoadAsync());
        }

        public IAsyncRelayCommand LoadStockCommand { get; }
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
            _syncAll = true;
            foreach (var r in StockItems) r.IsSelected = value;
            _syncAll = false;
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
    }
}
