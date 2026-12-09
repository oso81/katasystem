using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Helpers;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Warehouse_VM
{
    public partial class ItemListRow : ObservableObject
    {
        public int Id { get; init; }
        public int RowNumber { get; set; }
        public string ItemCode { get; init; } = string.Empty;
        public string Barcode { get; init; } = string.Empty;
        public string ItemName { get; init; } = string.Empty;
        public string UnitName { get; init; } = string.Empty;
        public decimal PurchasePrice { get; init; }
        public decimal SalePrice { get; init; }
        public decimal AvailableQuantity { get; init; }
        public string Status { get; init; } = string.Empty;
        public ImageSource? ItemImage { get; init; }
        [ObservableProperty] private bool _isSelected;
    }

    public partial class UC_Items_Management_VM : ObservableObject
    {
        private readonly IItemService _items;
        private readonly IItemCategoryService _categories;
        private readonly IMessageService _msg;

        private static string ImagesFolder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KATASystem", "ItemImages");

        public UC_Items_Management_VM(IItemService items, IItemCategoryService categories, IMessageService msg)
        {
            _items = items; _categories = categories; _msg = msg;
            LoadItemsCommand = new AsyncRelayCommand(LoadAsync);
            ResetFiltersCommand = new RelayCommand(ResetFilters);
            DeleteCommand = new AsyncRelayCommand(DeleteSelectedAsync);
            SearchCommand = new AsyncRelayCommand(LoadAsync);
            PrintCommand = new AsyncRelayCommand(PrintListAsync);
            ExportCommand = new AsyncRelayCommand(ExportPdfAsync);
            ListCommand = new AsyncRelayCommand(ExportExcelAsync);
            SortOptions = new() { "اسم الصنف", "رقم الصنف", "الأعلى سعراً", "الأقل سعراً", "الأعلى كمية", "الأقل كمية" };
            _selectedSortOption = SortOptions[0];
            _isAllItemStatus = true;
            _isAllStockStatus = true;
            _ = InitAsync();
            LiveData.Register(this, static vm => _ = vm.RefreshAllAsync());
        }

        public IAsyncRelayCommand LoadItemsCommand { get; }
        public IRelayCommand ResetFiltersCommand { get; }

        // أوامر شريط الأدوات الموحد المفعّلة لشاشة القائمة
        public System.Windows.Input.ICommand? NewCommand => null;
        public System.Windows.Input.ICommand? SaveCommand => null;
        public System.Windows.Input.ICommand? EditCommand => null;
        public IAsyncRelayCommand DeleteCommand { get; }
        public IAsyncRelayCommand PrintCommand { get; }
        public IAsyncRelayCommand ExportCommand { get; }
        public IAsyncRelayCommand ListCommand { get; }
        public System.Windows.Input.ICommand? FirstCommand => null;
        public System.Windows.Input.ICommand? LastCommand => null;
        public System.Windows.Input.ICommand? NextCommand => null;
        public System.Windows.Input.ICommand? PreviousCommand => null;
        public IAsyncRelayCommand SearchCommand { get; }
        public string SearchText { get => SearchItemName; set => SearchItemName = value; }

        // ===== الفلاتر =====
        [ObservableProperty] private string _searchItemName = string.Empty;
        [ObservableProperty] private bool _isAllItemStatus;
        [ObservableProperty] private bool _isActiveItemStatus;
        [ObservableProperty] private bool _isInactiveItemStatus;
        [ObservableProperty] private bool _isAllStockStatus;
        [ObservableProperty] private bool _isAvailableStockStatus;
        [ObservableProperty] private bool _isLowStockStatus;
        [ObservableProperty] private ItemCategory? _selectedCategory;
        [ObservableProperty] private string _selectedSortOption = "اسم الصنف";

        public ObservableCollection<string> SortOptions { get; }
        public ObservableCollection<ItemCategory> Categories { get; } = new();
        public ObservableCollection<ItemListRow> Items { get; } = new();
        [ObservableProperty] private ItemListRow? _selectedItem;

        [ObservableProperty] private bool _isAllItemsSelected;
        partial void OnIsAllItemsSelectedChanged(bool value) { foreach (var r in Items) r.IsSelected = value; }

        private void Fail(Exception ex)
        {
            if (ex is ValidationException) _msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning);
            else _msg.Show("حدث خطأ غير متوقع.", "إدارة الأصناف", MessageType.Error, details: ex.GetBaseException().Message);
        }

        private async Task RefreshAllAsync()
        {
            try
            {
                var cats = await _categories.GetAllAsync();
                LiveData.Merge(Categories, cats, c => c.Id, SelectedCategory?.Id);
                await LoadAsync();
            }
            catch { /* تحديث خلفي */ }
        }

        private async Task InitAsync()
        {
            try
            {
                var cats = await _categories.GetAllAsync();
                Categories.Clear();
                foreach (var c in cats) Categories.Add(c);
                await LoadAsync();
            }
            catch (Exception ex) { Fail(ex); }
        }

        private void ResetFilters()
        {
            SearchItemName = string.Empty;
            IsAllItemStatus = true;
            IsAllStockStatus = true;
            SelectedCategory = null;
            SelectedSortOption = SortOptions[0];
            _ = LoadAsync();
        }

        private async Task LoadAsync()
        {
            try
            {
                var all = await _items.GetAllAsync();
                var totals = await _items.GetStockTotalsAsync();
                var q = (SearchItemName ?? string.Empty).Trim();

                IEnumerable<Item> query = all;
                if (q.Length > 0)
                    query = query.Where(i =>
                        i.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                        i.Code.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                        i.Units.SelectMany(u => u.Barcodes).Any(b => b.Barcode.Contains(q, StringComparison.OrdinalIgnoreCase)));
                if (IsActiveItemStatus) query = query.Where(i => i.IsActive);
                if (IsInactiveItemStatus) query = query.Where(i => !i.IsActive);
                if (SelectedCategory != null) query = query.Where(i => i.CategoryId == SelectedCategory.Id);

                var rows = query.Select(i =>
                {
                    var def = i.Units.FirstOrDefault(u => u.IsDefault) ?? i.Units.FirstOrDefault();
                    var qty = totals.TryGetValue(i.Id, out var t) ? t : 0m;
                    return new ItemListRow
                    {
                        Id = i.Id,
                        ItemCode = i.Code,
                        Barcode = def?.Barcodes.FirstOrDefault(b => b.IsPrimary)?.Barcode ?? def?.Barcodes.FirstOrDefault()?.Barcode ?? string.Empty,
                        ItemName = i.Name,
                        UnitName = def?.Unit?.Name ?? string.Empty,
                        PurchasePrice = def?.PurchasePrice ?? 0m,
                        SalePrice = def?.RetailPrice ?? 0m,
                        AvailableQuantity = qty,
                        Status = i.IsActive ? "نشط" : "متوقف",
                        ItemImage = LoadImage(i.ImagePath)
                    };
                });

                if (IsAvailableStockStatus) rows = rows.Where(r => r.AvailableQuantity > 0);
                // "منخفض" فقط لمن له حد أدنى موجب، وإلا ظهر كل صنف جديد رصيده صفر ضمن المنخفضة
                if (IsLowStockStatus) rows = rows.Where(r => MinOf(all, r.Id) > 0 && r.AvailableQuantity <= MinOf(all, r.Id));

                rows = SelectedSortOption switch
                {
                    "رقم الصنف" => rows.OrderBy(r => r.ItemCode),
                    "الأعلى سعراً" => rows.OrderByDescending(r => r.SalePrice),
                    "الأقل سعراً" => rows.OrderBy(r => r.SalePrice),
                    "الأعلى كمية" => rows.OrderByDescending(r => r.AvailableQuantity),
                    "الأقل كمية" => rows.OrderBy(r => r.AvailableQuantity),
                    _ => rows.OrderBy(r => r.ItemName)
                };

                Items.Clear();
                var n = 1;
                foreach (var r in rows) { r.RowNumber = n++; Items.Add(r); }
            }
            catch (Exception ex) { Fail(ex); }
        }

        private static decimal MinOf(List<Item> all, int id) => all.FirstOrDefault(i => i.Id == id)?.MinQuantity ?? 0m;

        private static ImageSource? LoadImage(string? path)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path)) return null;
                var full = Path.IsPathRooted(path) ? path : Path.Combine(ImagesFolder, path);
                if (!File.Exists(full)) return null;
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;
                bmp.DecodePixelWidth = 64;      // مصغّرة للقائمة حتى لا تستهلك الصور الكبيرة الذاكرة
                bmp.UriSource = new Uri(full);
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch { return null; }
        }

        private async Task DeleteSelectedAsync()
        {
            try
            {
                var rows = Items.Where(r => r.IsSelected).ToList();
                if (rows.Count == 0 && SelectedItem != null) rows.Add(SelectedItem);
                if (rows.Count == 0) { _msg.Show("حدد صنفاً واحداً على الأقل للحذف.", "إدارة الأصناف", MessageType.Warning); return; }
                var ask = _msg.Show($"هل تريد حذف {rows.Count} صنف؟", "تأكيد الحذف", MessageType.Question, MessageBoxButtons.YesNo);
                if (ask != DialogResult.Yes) return;
                var blocked = new List<string>();
                foreach (var r in rows)
                {
                    try { await _items.DeleteAsync(r.Id); }
                    catch (ValidationException vex) { blocked.Add($"{r.ItemName}: {vex.Message}"); }
                }
                await LoadAsync();
                if (blocked.Count > 0) _msg.Show(string.Join("\n", blocked), "تعذر حذف بعض الأصناف", MessageType.Warning);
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
                new() { Header = "رقم الصنف", Weight = 1.0 },
                new() { Header = "الباركود", Weight = 1.2 },
                new() { Header = "اسم الصنف", Weight = 2.2 },
                new() { Header = "الوحدة", Weight = 0.8 },
                new() { Header = "سعر الشراء", IsNumeric = true, Weight = 1.0 },
                new() { Header = "سعر البيع", IsNumeric = true, Weight = 1.0 },
                new() { Header = "الكمية المتاحة", IsNumeric = true, Weight = 1.0 },
                new() { Header = "الحالة", Weight = 0.8 }
            };
            var rows = Items.Select(r => (IReadOnlyList<string>)new[]
            {
                r.RowNumber.ToString(), r.ItemCode, r.Barcode, r.ItemName, r.UnitName,
                r.PurchasePrice.ToAmountString(), r.SalePrice.ToAmountString(), r.AvailableQuantity.ToString("N2"), r.Status
            }).ToList();
            var sum = new[] { "", "", "", $"الإجمالي ({Items.Count} صنف)", "", "", "", Items.Sum(r => r.AvailableQuantity).ToString("N2"), "" };
            return (cols, rows, sum);
        }

        private async Task PrintListAsync()
        {
            try
            {
                if (Items.Count == 0) { _msg.Show("لا توجد أصناف للطباعة.", "إدارة الأصناف", MessageType.Information); return; }
                var (cols, rows, sum) = BuildExportData();
                ReportExporter.PrintReport(await GetCompanySafeAsync(), "قائمة الأصناف", $"عدد الأصناف: {Items.Count}", cols, rows, sum);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ExportPdfAsync()
        {
            try
            {
                if (Items.Count == 0) { _msg.Show("لا توجد أصناف للتصدير.", "إدارة الأصناف", MessageType.Information); return; }
                var (cols, rows, sum) = BuildExportData();
                var path = ReportExporter.ExportToPdfFile(await GetCompanySafeAsync(), "قائمة الأصناف", "ItemsList", $"عدد الأصناف: {Items.Count}", cols, rows, sum);
                if (path != null) _msg.Show($"تم تصدير قائمة الأصناف إلى PDF:\n{path}", "إدارة الأصناف", MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ExportExcelAsync()
        {
            try
            {
                if (Items.Count == 0) { _msg.Show("لا توجد أصناف للتصدير.", "إدارة الأصناف", MessageType.Information); return; }
                var (cols, rows, sum) = BuildExportData();
                var path = ReportExporter.ExportToExcel("قائمة الأصناف", "ItemsList", cols, rows, sum, $"عدد الأصناف: {Items.Count}", await GetCompanySafeAsync());
                if (path != null) _msg.Show($"تم تصدير قائمة الأصناف إلى Excel:\n{path}", "إدارة الأصناف", MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }
    }
}
