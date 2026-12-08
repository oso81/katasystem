using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Settings_VM
{
    public class BarcodePrintItemRow
    {
        public int BarcodeId { get; set; }
        public string ItemCode { get; set; } = string.Empty;
        public string ItemName { get; set; } = string.Empty;
        public string UnitName { get; set; } = string.Empty;
        public string BarcodeValue { get; set; } = string.Empty;
        public decimal SalePrice { get; set; }
        public string Status { get; set; } = string.Empty;
        public string Notes { get; set; } = string.Empty;
    }

    /// <summary>إعدادات المستودعات والباركود وطباعة ملصقات الباركود</summary>
    public partial class UC_Warehouse_Settings_VM : ObservableObject
    {
        private const string Screen = "Settings.Warehouse";
        private const string Title = "إعدادات المستودعات والباركود";
        private readonly ISettingsService _settings;
        private readonly IWarehouseService _warehouses;
        private readonly IItemCategoryService _categories;
        private readonly IItemService _items;
        private readonly IPermissionService _perm;
        private readonly IAuditService _audit;
        private readonly IMessageService _msg;
        private readonly ItemCategory _allCategory = new() { Id = 0, Name = "كل التصنيفات" };
        private List<Item> _allItems = new();

        public UC_Warehouse_Settings_VM(
            ISettingsService settings,
            IWarehouseService warehouses,
            IItemCategoryService categories,
            IItemService items,
            IPermissionService perm,
            IAuditService audit,
            IMessageService msg)
        {
            _settings = settings;
            _warehouses = warehouses;
            _categories = categories;
            _items = items;
            _perm = perm;
            _audit = audit;
            _msg = msg;

            SaveWarehouseSettingsCommand = new AsyncRelayCommand(SaveAsync);
            PrintBarcodeLabelsCommand = new RelayCommand(PrintLabels);

            ValuationMethods.Add("المتوسط المرجح");
            InternalBarcodeTypes.Add("Code128");
            InternalBarcodeTypes.Add("EAN-13");
            InternalBarcodeTypes.Add("Code39");
            CommercialBarcodeTypes.Add("EAN-13");
            CommercialBarcodeTypes.Add("UPC-A");
            CommercialBarcodeTypes.Add("Code128");
            LabelSizes.Add("38x25 مم");
            LabelSizes.Add("50x25 مم");
            LabelSizes.Add("50x30 مم");
            LabelSizes.Add("60x40 مم");

            _ = LoadAsync();
        }

        public IAsyncRelayCommand SaveWarehouseSettingsCommand { get; }
        public IRelayCommand PrintBarcodeLabelsCommand { get; }

        public ObservableCollection<Warehouse> Warehouses { get; } = new();
        public ObservableCollection<string> ValuationMethods { get; } = new();
        public ObservableCollection<string> InternalBarcodeTypes { get; } = new();
        public ObservableCollection<string> CommercialBarcodeTypes { get; } = new();
        public ObservableCollection<string> LabelSizes { get; } = new();
        public ObservableCollection<ItemCategory> Categories { get; } = new();
        public ObservableCollection<BarcodePrintItemRow> BarcodePrintItems { get; } = new();

        [ObservableProperty] private bool _allowMultipleWarehouses = true;
        [ObservableProperty] private bool _requireWarehouseOnDocs = true;
        [ObservableProperty] private Warehouse? _defaultWarehouse;
        [ObservableProperty] private string _selectedValuationMethod = "المتوسط المرجح";
        [ObservableProperty] private bool _allowNegativeStock = true;
        [ObservableProperty] private bool _allowFractionalQuantities = true;
        [ObservableProperty] private bool _allowMultiUnits = true;
        [ObservableProperty] private bool _enableStockLimits = true;
        [ObservableProperty] private bool _enableExpiryAlerts;
        [ObservableProperty] private string _expiryAlertDays = "30";

        [ObservableProperty] private bool _enableBarcodeSystem = true;
        [ObservableProperty] private bool _autoGenerateBarcode = true;
        [ObservableProperty] private bool _allowManualBarcode = true;
        [ObservableProperty] private bool _allowMultipleBarcodes = true;
        [ObservableProperty] private bool _preventDuplicateBarcode = true;
        [ObservableProperty] private string _selectedInternalBarcodeType = "Code128";
        [ObservableProperty] private string _selectedCommercialBarcodeType = "EAN-13";
        [ObservableProperty] private string _barcodePrefix = "20";
        [ObservableProperty] private string _barcodeStartNumber = "100001";
        [ObservableProperty] private string _barcodeDigits = "13";

        [ObservableProperty] private string _selectedLabelSize = "50x25 مم";
        [ObservableProperty] private ItemCategory? _selectedCategory;
        [ObservableProperty] private string _copiesCount = "1";
        [ObservableProperty] private bool _showItemNameOnLabel = true;
        [ObservableProperty] private bool _showItemCodeOnLabel = true;
        [ObservableProperty] private bool _showPriceOnLabel = true;

        partial void OnSelectedCategoryChanged(ItemCategory? value) => RebuildBarcodeRows();

        private void Fail(Exception ex)
        {
            if (ex is ValidationException) _msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning);
            else _msg.Show("حدث خطأ غير متوقع.", Title, MessageType.Error, details: ex.GetBaseException().Message);
        }

        private static bool Bool(Dictionary<string, string> g, string k, bool def)
            => g.TryGetValue(k, out var v) && bool.TryParse(v, out var b) ? b : def;

        private static string Str(Dictionary<string, string> g, string k, string def)
            => g.TryGetValue(k, out var v) && !string.IsNullOrWhiteSpace(v) ? v : def;

        private async Task LoadAsync()
        {
            try
            {
                if (!_perm.Can(Screen, PermissionAction.View))
                    throw new ValidationException("ليست لديك صلاحية عرض إعدادات المستودعات.");

                var g = await _settings.GetGroupAsync(WarehouseSettingKeys.Group);
                var whs = await _warehouses.GetAllAsync();
                Warehouses.Clear();
                foreach (var w in whs.Where(w => w.IsActive)) Warehouses.Add(w);

                var cats = await _categories.GetAllAsync();
                Categories.Clear();
                Categories.Add(_allCategory);
                foreach (var c in cats) Categories.Add(c);

                try { _allItems = await _items.GetAllAsync(); } catch { _allItems = new(); }

                AllowMultipleWarehouses = Bool(g, WarehouseSettingKeys.AllowMultipleWarehouses, true);
                RequireWarehouseOnDocs = Bool(g, WarehouseSettingKeys.RequireWarehouseOnDocs, true);
                var defWhId = g.TryGetValue(WarehouseSettingKeys.DefaultWarehouseId, out var wid) && int.TryParse(wid, out var i) ? i : 0;
                DefaultWarehouse = Warehouses.FirstOrDefault(w => w.Id == defWhId)
                                   ?? Warehouses.FirstOrDefault(w => w.IsDefault)
                                   ?? Warehouses.FirstOrDefault();
                SelectedValuationMethod = Str(g, WarehouseSettingKeys.ValuationMethod, "المتوسط المرجح");
                AllowNegativeStock = Bool(g, WarehouseSettingKeys.AllowNegativeStock, true);
                AllowFractionalQuantities = Bool(g, WarehouseSettingKeys.AllowFractionalQuantities, true);
                AllowMultiUnits = Bool(g, WarehouseSettingKeys.AllowMultiUnits, true);
                EnableStockLimits = Bool(g, WarehouseSettingKeys.EnableStockLimits, true);
                EnableExpiryAlerts = Bool(g, WarehouseSettingKeys.EnableExpiryAlerts, false);
                ExpiryAlertDays = Str(g, WarehouseSettingKeys.ExpiryAlertDays, "30");

                EnableBarcodeSystem = Bool(g, WarehouseSettingKeys.EnableBarcodeSystem, true);
                AutoGenerateBarcode = Bool(g, WarehouseSettingKeys.AutoGenerateBarcode, true);
                AllowManualBarcode = Bool(g, WarehouseSettingKeys.AllowManualBarcode, true);
                AllowMultipleBarcodes = Bool(g, WarehouseSettingKeys.AllowMultipleBarcodes, true);
                PreventDuplicateBarcode = Bool(g, WarehouseSettingKeys.PreventDuplicateBarcode, true);
                SelectedInternalBarcodeType = Str(g, WarehouseSettingKeys.InternalBarcodeType, "Code128");
                SelectedCommercialBarcodeType = Str(g, WarehouseSettingKeys.CommercialBarcodeType, "EAN-13");
                BarcodePrefix = Str(g, WarehouseSettingKeys.BarcodePrefix, "20");
                BarcodeStartNumber = Str(g, WarehouseSettingKeys.BarcodeStartNumber, "100001");
                BarcodeDigits = Str(g, WarehouseSettingKeys.BarcodeDigits, "13");

                SelectedLabelSize = Str(g, WarehouseSettingKeys.LabelSize, "50x25 مم");
                ShowItemNameOnLabel = Bool(g, WarehouseSettingKeys.ShowItemNameOnLabel, true);
                ShowItemCodeOnLabel = Bool(g, WarehouseSettingKeys.ShowItemCodeOnLabel, true);
                ShowPriceOnLabel = Bool(g, WarehouseSettingKeys.ShowPriceOnLabel, true);
                SelectedCategory = _allCategory;
                RebuildBarcodeRows();
            }
            catch (Exception ex) { Fail(ex); }
        }

        private void RebuildBarcodeRows()
        {
            BarcodePrintItems.Clear();
            var catId = SelectedCategory?.Id ?? 0;
            var filtered = _allItems.Where(i => i.IsActive && (catId == 0 || i.CategoryId == catId));
            foreach (var item in filtered)
            {
                foreach (var u in item.Units)
                {
                    if (u.Barcodes.Count == 0)
                    {
                        BarcodePrintItems.Add(new BarcodePrintItemRow
                        {
                            BarcodeId = 0,
                            ItemCode = item.Code,
                            ItemName = item.Name,
                            UnitName = u.Unit?.Name ?? string.Empty,
                            BarcodeValue = item.Code,
                            SalePrice = u.RetailPrice,
                            Status = "رمز الصنف",
                            Notes = "بدون باركود مخصص"
                        });
                    }
                    else
                    {
                        foreach (var b in u.Barcodes)
                        {
                            BarcodePrintItems.Add(new BarcodePrintItemRow
                            {
                                BarcodeId = b.Id,
                                ItemCode = item.Code,
                                ItemName = item.Name,
                                UnitName = u.Unit?.Name ?? string.Empty,
                                BarcodeValue = b.Barcode,
                                SalePrice = u.RetailPrice,
                                Status = b.IsPrimary ? "أساسي" : "فرعي",
                                Notes = u.IsDefault ? "الوحدة الافتراضية" : string.Empty
                            });
                        }
                    }
                }
            }
        }

        private async Task SaveAsync()
        {
            try
            {
                if (!_perm.Can(Screen, PermissionAction.Edit))
                    throw new ValidationException("ليست لديك صلاحية تعديل إعدادات المستودعات.");
                if (!int.TryParse(ExpiryAlertDays, NumberStyles.Integer, CultureInfo.InvariantCulture, out var expDays) || expDays < 0 || expDays > 3650)
                    throw new ValidationException("أيام تنبيه انتهاء الصلاحية يجب أن تكون رقماً صحيحاً بين 0 و 3650.");
                if (!long.TryParse(BarcodeStartNumber, NumberStyles.Integer, CultureInfo.InvariantCulture, out var startNum) || startNum < 0)
                    throw new ValidationException("رقم بداية الباركود يجب أن يكون رقماً صحيحاً غير سالب.");
                if (!int.TryParse(BarcodeDigits, NumberStyles.Integer, CultureInfo.InvariantCulture, out var digits) || digits < 4 || digits > 20)
                    throw new ValidationException("عدد خانات الباركود يجب أن يكون بين 4 و 20.");

                var values = new Dictionary<string, string>
                {
                    [WarehouseSettingKeys.AllowMultipleWarehouses] = AllowMultipleWarehouses.ToString(),
                    [WarehouseSettingKeys.RequireWarehouseOnDocs] = RequireWarehouseOnDocs.ToString(),
                    [WarehouseSettingKeys.DefaultWarehouseId] = (DefaultWarehouse?.Id ?? 0).ToString(CultureInfo.InvariantCulture),
                    [WarehouseSettingKeys.ValuationMethod] = SelectedValuationMethod,
                    [WarehouseSettingKeys.AllowNegativeStock] = AllowNegativeStock.ToString(),
                    [WarehouseSettingKeys.AllowFractionalQuantities] = AllowFractionalQuantities.ToString(),
                    [WarehouseSettingKeys.AllowMultiUnits] = AllowMultiUnits.ToString(),
                    [WarehouseSettingKeys.EnableStockLimits] = EnableStockLimits.ToString(),
                    [WarehouseSettingKeys.EnableExpiryAlerts] = EnableExpiryAlerts.ToString(),
                    [WarehouseSettingKeys.ExpiryAlertDays] = expDays.ToString(CultureInfo.InvariantCulture),
                    [WarehouseSettingKeys.EnableBarcodeSystem] = EnableBarcodeSystem.ToString(),
                    [WarehouseSettingKeys.AutoGenerateBarcode] = AutoGenerateBarcode.ToString(),
                    [WarehouseSettingKeys.AllowManualBarcode] = AllowManualBarcode.ToString(),
                    [WarehouseSettingKeys.AllowMultipleBarcodes] = AllowMultipleBarcodes.ToString(),
                    [WarehouseSettingKeys.PreventDuplicateBarcode] = PreventDuplicateBarcode.ToString(),
                    [WarehouseSettingKeys.InternalBarcodeType] = SelectedInternalBarcodeType,
                    [WarehouseSettingKeys.CommercialBarcodeType] = SelectedCommercialBarcodeType,
                    [WarehouseSettingKeys.BarcodePrefix] = (BarcodePrefix ?? string.Empty).Trim(),
                    [WarehouseSettingKeys.BarcodeStartNumber] = startNum.ToString(CultureInfo.InvariantCulture),
                    [WarehouseSettingKeys.BarcodeDigits] = digits.ToString(CultureInfo.InvariantCulture),
                    [WarehouseSettingKeys.LabelSize] = SelectedLabelSize,
                    [WarehouseSettingKeys.ShowItemNameOnLabel] = ShowItemNameOnLabel.ToString(),
                    [WarehouseSettingKeys.ShowItemCodeOnLabel] = ShowItemCodeOnLabel.ToString(),
                    [WarehouseSettingKeys.ShowPriceOnLabel] = ShowPriceOnLabel.ToString()
                };

                await _settings.SaveGroupAsync(WarehouseSettingKeys.Group, values);
                await _audit.LogAsync(AuditAction.Update, Screen, "WarehouseSettings", "1", null, JsonSerializer.Serialize(values));
                _msg.Show("تم حفظ إعدادات المستودعات والباركود بنجاح.", Title, MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private void PrintLabels()
        {
            try
            {
                if (!_perm.Can(Screen, PermissionAction.Print))
                    throw new ValidationException("ليست لديك صلاحية طباعة ملصقات الباركود.");
                if (BarcodePrintItems.Count == 0)
                {
                    _msg.Show("لا توجد أصناف مطابقة للطباعة.", Title, MessageType.Information);
                    return;
                }
                if (!int.TryParse(CopiesCount, NumberStyles.Integer, CultureInfo.InvariantCulture, out var copies) || copies < 1 || copies > 200)
                    throw new ValidationException("عدد النسخ يجب أن يكون بين 1 و 200.");

                var dlg = new PrintDialog();
                if (dlg.ShowDialog() != true) return;

                var doc = new FlowDocument
                {
                    FlowDirection = FlowDirection.RightToLeft,
                    FontFamily = new FontFamily("Segoe UI"),
                    PagePadding = new Thickness(16),
                    ColumnWidth = dlg.PrintableAreaWidth
                };

                foreach (var row in BarcodePrintItems)
                {
                    for (var c = 0; c < copies; c++)
                    {
                        var p = new Paragraph { Margin = new Thickness(0, 0, 0, 10), BorderBrush = Brushes.Gray, BorderThickness = new Thickness(0.5), Padding = new Thickness(6) };
                        if (ShowItemNameOnLabel)
                            p.Inlines.Add(new Run(row.ItemName + " (" + row.UnitName + ")\n") { FontWeight = FontWeights.Bold, FontSize = 11 });
                        p.Inlines.Add(new Run($"*{row.BarcodeValue}*\n") { FontFamily = new FontFamily("Consolas"), FontWeight = FontWeights.Bold, FontSize = 13 });
                        if (ShowItemCodeOnLabel)
                            p.Inlines.Add(new Run($"الكود: {row.ItemCode}   ") { FontSize = 9.5 });
                        if (ShowPriceOnLabel)
                            p.Inlines.Add(new Run($"السعر: {row.SalePrice:N2}") { FontWeight = FontWeights.SemiBold, FontSize = 10 });
                        doc.Blocks.Add(p);
                    }
                }

                dlg.PrintDocument(((IDocumentPaginatorSource)doc).DocumentPaginator, "ملصقات الباركود - KATA ERP");
            }
            catch (Exception ex) { Fail(ex); }
        }
    }
}
