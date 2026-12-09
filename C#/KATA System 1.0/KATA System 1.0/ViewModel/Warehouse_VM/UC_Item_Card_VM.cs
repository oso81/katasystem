using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Helpers;
using KATASystem_1_0.Views.Dialogs;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Warehouse_VM
{
    /// <summary>سطر وحدة صنف: يظهر في تبويبي "وحدات الصنف" و"تسعير الصنف" معاً</summary>
    public partial class ItemUnitRow : ObservableObject
    {
        public int Id { get; set; }              // ItemUnit.Id (0 = جديد)
        [ObservableProperty] private Unit? _unit;
        partial void OnUnitChanged(Unit? value) { UnitId = value?.Id ?? 0; OnPropertyChanged(nameof(UnitName)); }
        public int UnitId { get; private set; }
        public string UnitName => Unit?.Name ?? string.Empty;
        [ObservableProperty] private decimal _conversionFactor = 1m;
        [ObservableProperty] private bool _isDefaultUnit;
        [ObservableProperty] private bool _isSaleUnit = true;
        [ObservableProperty] private bool _isPurchaseUnit = true;
        [ObservableProperty] private bool _isStorageUnit = true;
        [ObservableProperty] private decimal _purchasePrice;
        [ObservableProperty] private decimal _wholesalePrice;
        [ObservableProperty] private decimal _retailPrice;
        [ObservableProperty] private decimal _lastPurchasePrice;
        [ObservableProperty] private bool _isSelected;
    }

    public partial class ItemBarcodeRow : ObservableObject
    {
        public int Id { get; set; }              // ItemBarcode.Id (0 = جديد)
        [ObservableProperty] private string _barcode = string.Empty;
        [ObservableProperty] private ItemUnitRow? _unitRow;
        partial void OnUnitRowChanged(ItemUnitRow? value) => OnPropertyChanged(nameof(UnitName));
        public string UnitName => UnitRow?.UnitName ?? string.Empty;
        [ObservableProperty] private bool _isPrimaryBarcode;
        [ObservableProperty] private bool _isSelected;
    }

    public partial class UC_Item_Card_VM : ObservableObject
    {
        private readonly IItemService _items;
        private readonly IWarehouseService _warehouses;
        private readonly IItemCategoryService _categories;
        private readonly IUnitService _units;
        private readonly IMessageService _msg;
        private List<Item> _all = new();
        private int _currentIndex = -1;   // -1 = صنف جديد
        private string? _imagePath;

        private static string ImagesFolder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KATASystem", "ItemImages");

        public UC_Item_Card_VM(IItemService items, IWarehouseService warehouses, IItemCategoryService categories, IUnitService units, IMessageService msg)
        {
            _items = items; _warehouses = warehouses; _categories = categories; _units = units; _msg = msg;
            NewCommand = new AsyncRelayCommand(NewAsync);
            SaveCommand = new AsyncRelayCommand(SaveAsync);
            DeleteCommand = new AsyncRelayCommand(DeleteAsync);
            FirstCommand = new RelayCommand(() => Go(0, absolute: true));
            LastCommand = new RelayCommand(() => Go(int.MaxValue, absolute: true));
            NextCommand = new RelayCommand(() => Go(1));
            PreviousCommand = new RelayCommand(() => Go(-1));
            SearchCommand = new RelayCommand(JumpToSearch);
            PrintCommand = new AsyncRelayCommand(PrintCardAsync);
            ExportCommand = new AsyncRelayCommand(ExportPdfAsync);
            ListCommand = new AsyncRelayCommand(ExportExcelAsync);
            SelectImageCommand = new RelayCommand(SelectImage);
            AddCategoryCommand = new AsyncRelayCommand(AddCategoryAsync);
            AddUnitCommand = new AsyncRelayCommand(AddUnitAsync);
            AddUnitRowCommand = new RelayCommand(AddUnitRow);
            RemoveUnitRowCommand = new RelayCommand(RemoveUnitRow);
            AddBarcodeRowCommand = new RelayCommand(AddBarcodeRow);
            RemoveBarcodeRowCommand = new RelayCommand(RemoveBarcodeRow);
            TaxRates = new() { 0m, 5m, 10m, 15m, 20m };
            _ = LoadAsync(null);
            LiveData.Register(this, static vm => _ = vm.SafeReloadCombosAsync());
        }

        // ===== أوامر شريط الأدوات الموحد =====
        public IAsyncRelayCommand NewCommand { get; }
        public IAsyncRelayCommand SaveCommand { get; }
        public IAsyncRelayCommand DeleteCommand { get; }
        public IRelayCommand FirstCommand { get; }
        public IRelayCommand LastCommand { get; }
        public IRelayCommand NextCommand { get; }
        public IRelayCommand PreviousCommand { get; }
        public IRelayCommand SearchCommand { get; }
        public System.Windows.Input.ICommand? EditCommand => null;
        public IAsyncRelayCommand PrintCommand { get; }
        public IAsyncRelayCommand ExportCommand { get; }
        public IAsyncRelayCommand ListCommand { get; }
        [ObservableProperty] private string _searchText = string.Empty;

        public IRelayCommand SelectImageCommand { get; }
        public IAsyncRelayCommand AddCategoryCommand { get; }
        public IAsyncRelayCommand AddUnitCommand { get; }
        public IRelayCommand AddUnitRowCommand { get; }
        public IRelayCommand RemoveUnitRowCommand { get; }
        public IRelayCommand AddBarcodeRowCommand { get; }
        public IRelayCommand RemoveBarcodeRowCommand { get; }

        // ===== نموذج الصنف =====
        [ObservableProperty] private string _itemCode = string.Empty;
        [ObservableProperty] private string _itemName = string.Empty;
        [ObservableProperty] private bool _isActive = true;
        [ObservableProperty] private decimal _minLimit;
        [ObservableProperty] private decimal _maxLimit;
        [ObservableProperty] private string? _description;
        [ObservableProperty] private string? _notes;
        [ObservableProperty] private decimal _selectedTaxRate;
        [ObservableProperty] private DateTime? _validityDate;    // تاريخ الإنتاج
        [ObservableProperty] private DateTime? _expiryDate;      // تاريخ الانتهاء
        [ObservableProperty] private ImageSource? _itemImage;
        [ObservableProperty] private int _selectedTabIndex;
        [ObservableProperty] private ItemCategory? _selectedCategory;
        [ObservableProperty] private Warehouse? _selectedWarehouse;

        public ObservableCollection<decimal> TaxRates { get; }
        public ObservableCollection<ItemCategory> Categories { get; } = new();
        public ObservableCollection<Warehouse> Warehouses { get; } = new();
        public ObservableCollection<Unit> AvailableUnits { get; } = new();

        // ===== تبويبات الوحدات والأسعار والباركود =====
        public ObservableCollection<ItemUnitRow> ItemUnits { get; } = new();
        public ObservableCollection<ItemUnitRow> ItemPrices => ItemUnits;   // نفس السطور، أعمدة مختلفة
        public ObservableCollection<ItemBarcodeRow> ItemBarcodes { get; } = new();
        [ObservableProperty] private ItemUnitRow? _selectedItemUnit;
        [ObservableProperty] private ItemUnitRow? _selectedItemPrice;
        [ObservableProperty] private ItemBarcodeRow? _selectedItemBarcode;

        private void Fail(Exception ex)
        {
            if (ex is ValidationException) _msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning);
            else if (ex is OverflowException || ex.GetBaseException() is OverflowException)
                _msg.Show("القيم المدخلة تتجاوز الحد الأقصى المسموح به للأسعار أو الكميات. يرجى إدخال قيم صحيحة.", "تحقق من البيانات", MessageType.Warning);
            else _msg.Show("حدث خطأ غير متوقع.", "بطاقة الصنف", MessageType.Error, details: ex.GetBaseException().Message);
        }

        private async Task LoadAsync(int? selectId)
        {
            try
            {
                _all = await _items.GetAllAsync();
                await ReloadCombosAsync();
                if (selectId != null)
                {
                    var idx = _all.FindIndex(i => i.Id == selectId);
                    if (idx >= 0) LoadIntoForm(idx);
                }
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task SafeReloadCombosAsync() { try { await ReloadCombosAsync(); } catch { } }

        private async Task ReloadCombosAsync()
        {
            var cats = await _categories.GetAllAsync();
            var whs = await _warehouses.GetAllAsync();
            var units = await _units.GetAllAsync();
            var catId = SelectedCategory?.Id;
            var whId = SelectedWarehouse?.Id;
            // دمج في المكان: لا Clear، فلا يصبح العنصر المحدد null ولا تُطلق معالجات التغيير أثناء تعديل المستخدم
            LiveData.Merge(Categories, cats, c => c.Id, catId);
            LiveData.Merge(Warehouses, whs, w => w.Id, whId);
            LiveData.Merge(AvailableUnits, units.Where(u => u.IsActive).ToList(), u => u.Id, null);
            SelectedCategory ??= Categories.FirstOrDefault(c => c.Id == catId);
            SelectedWarehouse ??= Warehouses.FirstOrDefault(w => w.Id == whId);
        }

        private void LoadIntoForm(int index)
        {
            var item = _all[index];
            _currentIndex = index;
            ItemCode = item.Code;
            ItemName = item.Name;
            IsActive = item.IsActive;
            MinLimit = item.MinQuantity;
            MaxLimit = item.MaxQuantity;
            Description = item.Description;
            Notes = item.Notes;
            SelectedTaxRate = item.DefaultTaxRate;
            ValidityDate = item.ProductionDate;
            ExpiryDate = item.ExpiryDate;
            _imagePath = item.ImagePath;
            ItemImage = LoadImage(item.ImagePath);
            SelectedCategory = Categories.FirstOrDefault(c => c.Id == item.CategoryId);
            SelectedWarehouse = Warehouses.FirstOrDefault(w => w.Id == item.DefaultWarehouseId);

            ItemUnits.Clear();
            ItemBarcodes.Clear();
            foreach (var u in item.Units.OrderByDescending(u => u.IsDefault))
            {
                var row = new ItemUnitRow
                {
                    Id = u.Id,
                    Unit = AvailableUnits.FirstOrDefault(x => x.Id == u.UnitId) ?? new Unit { Id = u.UnitId, Name = u.Unit?.Name ?? string.Empty },
                    ConversionFactor = u.ConversionFactor,
                    IsDefaultUnit = u.IsDefault,
                    IsSaleUnit = u.IsSaleUnit,
                    IsPurchaseUnit = u.IsPurchaseUnit,
                    IsStorageUnit = u.IsStorageUnit,
                    PurchasePrice = u.PurchasePrice,
                    WholesalePrice = u.WholesalePrice,
                    RetailPrice = u.RetailPrice,
                    LastPurchasePrice = u.LastPurchasePrice
                };
                ItemUnits.Add(row);
                foreach (var b in u.Barcodes)
                    ItemBarcodes.Add(new ItemBarcodeRow { Id = b.Id, Barcode = b.Barcode, UnitRow = row, IsPrimaryBarcode = b.IsPrimary });
            }
        }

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
                bmp.UriSource = new Uri(full);
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch { return null; }
        }

        private void SelectImage()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = "اختيار صورة الصنف",
                Filter = "الصور|*.png;*.jpg;*.jpeg;*.bmp;*.gif|كل الملفات|*.*"
            };
            if (dlg.ShowDialog() != true) return;
            try
            {
                Directory.CreateDirectory(ImagesFolder);
                var fileName = $"{Guid.NewGuid():N}{Path.GetExtension(dlg.FileName)}";
                File.Copy(dlg.FileName, Path.Combine(ImagesFolder, fileName));
                _imagePath = fileName;
                ItemImage = LoadImage(fileName);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task NewAsync()
        {
            try
            {
                _currentIndex = -1;
                ItemName = string.Empty;
                IsActive = true;
                MinLimit = 0; MaxLimit = 0;
                Description = null; Notes = null;
                SelectedTaxRate = 0;
                ValidityDate = null; ExpiryDate = null;
                _imagePath = null; ItemImage = null;
                SelectedCategory = Categories.FirstOrDefault();
                SelectedWarehouse = Warehouses.FirstOrDefault(w => w.IsDefault) ?? Warehouses.FirstOrDefault();
                ItemUnits.Clear(); ItemBarcodes.Clear();
                AddUnitRow();
                ItemCode = await _items.GenerateNextCodeAsync();
            }
            catch (Exception ex) { Fail(ex); }
        }

        private void AddUnitRow()
        {
            var row = new ItemUnitRow { ConversionFactor = 1m, IsDefaultUnit = ItemUnits.Count == 0, Unit = AvailableUnits.FirstOrDefault() };
            ItemUnits.Add(row);
            SelectedItemUnit = row;
        }

        private void RemoveUnitRow()
        {
            var row = SelectedItemUnit;
            if (row == null) { _msg.Show("اختر سطر الوحدة أولاً.", "بطاقة الصنف", MessageType.Warning); return; }
            foreach (var b in ItemBarcodes.Where(b => b.UnitRow == row).ToList()) ItemBarcodes.Remove(b);
            ItemUnits.Remove(row);
        }

        private void AddBarcodeRow()
        {
            var row = new ItemBarcodeRow { UnitRow = SelectedItemUnit ?? ItemUnits.FirstOrDefault() };
            ItemBarcodes.Add(row);
            SelectedItemBarcode = row;
        }

        private void RemoveBarcodeRow()
        {
            var row = SelectedItemBarcode;
            if (row == null) { _msg.Show("اختر سطر الباركود أولاً.", "بطاقة الصنف", MessageType.Warning); return; }
            ItemBarcodes.Remove(row);
        }

        private async Task AddCategoryAsync()
        {
            try
            {
                var name = InputDialog.Ask("تصنيف جديد", "اسم التصنيف الجديد:");
                if (string.IsNullOrWhiteSpace(name)) return;
                var id = await _categories.AddAsync(name, null);
                await ReloadCombosAsync();
                SelectedCategory = Categories.FirstOrDefault(c => c.Id == id);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task AddUnitAsync()
        {
            try
            {
                var name = InputDialog.Ask("وحدة قياس جديدة", "اسم الوحدة الجديدة (مثال: كرتون):");
                if (string.IsNullOrWhiteSpace(name)) return;
                var id = await _units.AddAsync(name);
                await ReloadCombosAsync();
            }
            catch (Exception ex) { Fail(ex); }
        }

        private Item BuildInput()
        {
            var item = new Item
            {
                Id = _currentIndex >= 0 ? _all[_currentIndex].Id : 0,
                RowVersion = _currentIndex >= 0 ? _all[_currentIndex].RowVersion : null,
                Code = ItemCode,
                Name = ItemName,
                IsActive = IsActive,
                CategoryId = SelectedCategory?.Id,
                DefaultWarehouseId = SelectedWarehouse?.Id,
                MinQuantity = MinLimit,
                MaxQuantity = MaxLimit,
                Description = Description,
                Notes = Notes,
                DefaultTaxRate = SelectedTaxRate,
                ProductionDate = ValidityDate,
                ExpiryDate = ExpiryDate,
                ImagePath = _imagePath
            };
            foreach (var u in ItemUnits)
            {
                var unit = new ItemUnit
                {
                    Id = u.Id,
                    UnitId = u.UnitId,
                    ConversionFactor = u.ConversionFactor,
                    IsDefault = u.IsDefaultUnit,
                    IsSaleUnit = u.IsSaleUnit,
                    IsPurchaseUnit = u.IsPurchaseUnit,
                    IsStorageUnit = u.IsStorageUnit,
                    PurchasePrice = u.PurchasePrice,
                    WholesalePrice = u.WholesalePrice,
                    RetailPrice = u.RetailPrice
                };
                foreach (var b in ItemBarcodes.Where(b => b.UnitRow == u))
                    unit.Barcodes.Add(new ItemBarcode { Id = b.Id, Barcode = b.Barcode, IsPrimary = b.IsPrimaryBarcode });
                item.Units.Add(unit);
            }
            return item;
        }

        private async Task SaveAsync()
        {
            try
            {
                var id = await _items.SaveAsync(BuildInput());
                await LoadAsync(id);
                _msg.Show("تم حفظ الصنف.", "بطاقة الصنف", MessageType.Information);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task DeleteAsync()
        {
            try
            {
                if (_currentIndex < 0) { _msg.Show("لا يوجد صنف محفوظ لحذفه.", "بطاقة الصنف", MessageType.Warning); return; }
                var item = _all[_currentIndex];
                var r = _msg.Show($"هل تريد حذف الصنف \"{item.Name}\"؟ لا يمكن التراجع.", "حذف صنف", MessageType.Question, MessageBoxButtons.YesNo);
                if (r != DialogResult.Yes) return;
                await _items.DeleteAsync(item.Id);
                await LoadAsync(null);
                await NewAsync();
            }
            catch (Exception ex) { Fail(ex); }
        }

        private void Go(int delta, bool absolute = false)
        {
            if (_all.Count == 0) return;
            var next = absolute ? delta : _currentIndex + delta;
            if (next < 0) next = 0;
            if (next >= _all.Count) next = _all.Count - 1;
            LoadIntoForm(next);
        }

        private void JumpToSearch()
        {
            var q = (SearchText ?? string.Empty).Trim();
            if (q.Length == 0) return;
            var idx = _all.FindIndex(i =>
                i.Code.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                i.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                i.Units.SelectMany(u => u.Barcodes).Any(b => b.Barcode.Contains(q, StringComparison.OrdinalIgnoreCase)));
            if (idx >= 0) LoadIntoForm(idx);
            else _msg.Show("لا يوجد صنف مطابق للبحث.", "بطاقة الصنف", MessageType.Information);
        }

        private static async Task<CompanySetting?> GetCompanySafeAsync()
        {
            if (App.Services?.GetService(typeof(ISettingsService)) is ISettingsService st)
                try { return await st.GetCompanyAsync(); } catch { }
            return null;
        }

        private (string Subtitle, List<ExportColumn> Cols, List<IReadOnlyList<string>> Rows) BuildCardExport()
        {
            var sub = $"الصنف: {ItemCode} - {ItemName}  |  التصنيف: {SelectedCategory?.Name ?? "-"}  |  الضريبة: {SelectedTaxRate:0.##}%  |  الحد الأدنى/الأعلى: {MinLimit:0.##} / {MaxLimit:0.##}";
            var cols = new List<ExportColumn>
            {
                new() { Header = "الوحدة", Weight = 1.2 },
                new() { Header = "معامل التحويل", IsNumeric = true, Weight = 1.0 },
                new() { Header = "سعر الشراء", IsNumeric = true, Weight = 1.1 },
                new() { Header = "سعر الجملة", IsNumeric = true, Weight = 1.1 },
                new() { Header = "سعر التجزئة", IsNumeric = true, Weight = 1.1 },
                new() { Header = "الباركود", Weight = 1.5 }
            };
            var rows = ItemUnits.Select(u =>
            {
                var bc = string.Join(" / ", ItemBarcodes.Where(b => ReferenceEquals(b.UnitRow, u)).Select(b => b.Barcode));
                return (IReadOnlyList<string>)new[]
                {
                    u.UnitName, u.ConversionFactor.ToString("0.###"), u.PurchasePrice.ToAmountString(),
                    u.WholesalePrice.ToAmountString(), u.RetailPrice.ToAmountString(), string.IsNullOrWhiteSpace(bc) ? "-" : bc
                };
            }).ToList();
            return (sub, cols, rows);
        }

        private async Task PrintCardAsync()
        {
            try
            {
                if (string.IsNullOrWhiteSpace(ItemName)) { _msg.Show("افتح أو أدخل صنفاً أولاً للطباعة.", "بطاقة الصنف", MessageType.Information); return; }
                var (sub, cols, rows) = BuildCardExport();
                ReportExporter.PrintReport(await GetCompanySafeAsync(), $"بطاقة الصنف — {ItemName}", sub, cols, rows);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ExportPdfAsync()
        {
            try
            {
                if (string.IsNullOrWhiteSpace(ItemName)) { _msg.Show("افتح أو أدخل صنفاً أولاً للتصدير.", "بطاقة الصنف", MessageType.Information); return; }
                var (sub, cols, rows) = BuildCardExport();
                var safeCode = string.IsNullOrWhiteSpace(ItemCode) ? "Item" : ItemCode.Replace("/", "-");
                var path = ReportExporter.ExportToPdfFile(await GetCompanySafeAsync(), $"بطاقة الصنف — {ItemName}", $"ItemCard_{safeCode}", sub, cols, rows);
                if (path != null) _msg.Show($"تم تصدير بطاقة الصنف إلى PDF:\n{path}", "بطاقة الصنف", MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ExportExcelAsync()
        {
            try
            {
                if (string.IsNullOrWhiteSpace(ItemName)) { _msg.Show("افتح أو أدخل صنفاً أولاً للتصدير.", "بطاقة الصنف", MessageType.Information); return; }
                var (sub, cols, rows) = BuildCardExport();
                var safeCode = string.IsNullOrWhiteSpace(ItemCode) ? "Item" : ItemCode.Replace("/", "-");
                var path = ReportExporter.ExportToExcel($"بطاقة الصنف - {ItemCode}", $"ItemCard_{safeCode}", cols, rows, null, sub, await GetCompanySafeAsync());
                if (path != null) _msg.Show($"تم تصدير بطاقة الصنف إلى Excel:\n{path}", "بطاقة الصنف", MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }
    }
}
