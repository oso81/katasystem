using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Settings_VM
{
    /// <summary>إعدادات المبيعات والمشتريات والأسعار والخصومات والمرتجعات</summary>
    public partial class UC_Sales_Purchases_Settings_VM : ObservableObject
    {
        private const string Screen = "Settings.SalesPurchases";
        private const string Title = "إعدادات المبيعات والمشتريات";
        private readonly ISettingsService _settings;
        private readonly IWarehouseService _warehouses;
        private readonly ICustomerService _customers;
        private readonly IPermissionService _perm;
        private readonly IAuditService _audit;
        private readonly IMessageService _msg;
        private readonly Customer _noCustomer = new() { Id = 0, Name = "بدون عميل افتراضي" };

        public UC_Sales_Purchases_Settings_VM(
            ISettingsService settings,
            IWarehouseService warehouses,
            ICustomerService customers,
            IPermissionService perm,
            IAuditService audit,
            IMessageService msg)
        {
            _settings = settings;
            _warehouses = warehouses;
            _customers = customers;
            _perm = perm;
            _audit = audit;
            _msg = msg;

            SaveTradeSettingsCommand = new AsyncRelayCommand(SaveAsync);
            _ = LoadAsync();
        }

        public IAsyncRelayCommand SaveTradeSettingsCommand { get; }

        public ObservableCollection<Warehouse> Warehouses { get; } = new();
        public ObservableCollection<Customer> Customers { get; } = new();

        [ObservableProperty] private Warehouse? _defaultPurchaseWarehouse;
        [ObservableProperty] private bool _requireSupplierOnPurchase = true;
        [ObservableProperty] private bool _autoUpdateLastPurchasePrice = true;

        [ObservableProperty] private Warehouse? _defaultSalesWarehouse;
        [ObservableProperty] private Customer? _defaultCustomer;
        [ObservableProperty] private bool _requireCustomerOnCreditSale = true;
        [ObservableProperty] private bool _warnOnCreditLimitExceeded = true;

        [ObservableProperty] private bool _allowItemDiscount = true;
        [ObservableProperty] private bool _allowInvoiceDiscount = true;
        [ObservableProperty] private bool _allowEditSalePrice = true;
        [ObservableProperty] private bool _allowSellBelowCost = true;
        [ObservableProperty] private string _maxDiscountPercent = "25";
        [ObservableProperty] private string _defaultTaxPercent = "15";

        [ObservableProperty] private bool _requireOriginalInvoiceForReturn = true;
        [ObservableProperty] private bool _preventReturnExceedingOriginalQty = true;

        private void Fail(Exception ex)
        {
            if (ex is ValidationException) _msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning);
            else _msg.Show("حدث خطأ غير متوقع.", Title, MessageType.Error, details: ex.GetBaseException().Message);
        }

        private static bool Bool(Dictionary<string, string> g, string k, bool def)
            => g.TryGetValue(k, out var v) && bool.TryParse(v, out var b) ? b : def;

        private static string Str(Dictionary<string, string> g, string k, string def)
            => g.TryGetValue(k, out var v) && !string.IsNullOrWhiteSpace(v) ? v : def;

        private static int Int(Dictionary<string, string> g, string k)
            => g.TryGetValue(k, out var v) && int.TryParse(v, out var i) ? i : 0;

        private async Task LoadAsync()
        {
            try
            {
                if (!_perm.Can(Screen, PermissionAction.View))
                    throw new ValidationException("ليست لديك صلاحية عرض إعدادات المبيعات والمشتريات.");

                var g = await _settings.GetGroupAsync(TradeSettingKeys.Group);

                var whs = await _warehouses.GetAllAsync();
                Warehouses.Clear();
                foreach (var w in whs.Where(w => w.IsActive)) Warehouses.Add(w);

                List<Customer> custs;
                try { custs = await _customers.GetAllAsync(); } catch { custs = new(); }
                Customers.Clear();
                Customers.Add(_noCustomer);
                foreach (var c in custs.Where(c => c.IsActive)) Customers.Add(c);

                var defWh = Warehouses.FirstOrDefault(w => w.IsDefault) ?? Warehouses.FirstOrDefault();
                var pWhId = Int(g, TradeSettingKeys.DefaultPurchaseWarehouseId);
                var sWhId = Int(g, TradeSettingKeys.DefaultSalesWarehouseId);
                var custId = Int(g, TradeSettingKeys.DefaultCustomerId);

                DefaultPurchaseWarehouse = Warehouses.FirstOrDefault(w => w.Id == pWhId) ?? defWh;
                DefaultSalesWarehouse = Warehouses.FirstOrDefault(w => w.Id == sWhId) ?? defWh;
                DefaultCustomer = Customers.FirstOrDefault(c => c.Id == custId) ?? _noCustomer;

                RequireSupplierOnPurchase = Bool(g, TradeSettingKeys.RequireSupplierOnPurchase, true);
                AutoUpdateLastPurchasePrice = Bool(g, TradeSettingKeys.AutoUpdateLastPurchasePrice, true);
                RequireCustomerOnCreditSale = Bool(g, TradeSettingKeys.RequireCustomerOnCreditSale, true);
                WarnOnCreditLimitExceeded = Bool(g, TradeSettingKeys.WarnOnCreditLimitExceeded, true);

                AllowItemDiscount = Bool(g, TradeSettingKeys.AllowItemDiscount, true);
                AllowInvoiceDiscount = Bool(g, TradeSettingKeys.AllowInvoiceDiscount, true);
                AllowEditSalePrice = Bool(g, TradeSettingKeys.AllowEditSalePrice, true);
                AllowSellBelowCost = Bool(g, TradeSettingKeys.AllowSellBelowCost, true);
                MaxDiscountPercent = Str(g, TradeSettingKeys.MaxDiscountPercent, "25");
                DefaultTaxPercent = Str(g, TradeSettingKeys.DefaultTaxPercent, "15");

                RequireOriginalInvoiceForReturn = Bool(g, TradeSettingKeys.RequireOriginalInvoiceForReturn, true);
                PreventReturnExceedingOriginalQty = Bool(g, TradeSettingKeys.PreventReturnExceedingOriginalQty, true);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task SaveAsync()
        {
            try
            {
                if (!_perm.Can(Screen, PermissionAction.Edit))
                    throw new ValidationException("ليست لديك صلاحية تعديل إعدادات المبيعات والمشتريات.");
                if (!decimal.TryParse(MaxDiscountPercent, NumberStyles.Number, CultureInfo.InvariantCulture, out var maxDisc) || maxDisc < 0m || maxDisc > 100m)
                    throw new ValidationException("الحد الأقصى للخصم يجب أن يكون بين 0 و 100%.");
                if (!decimal.TryParse(DefaultTaxPercent, NumberStyles.Number, CultureInfo.InvariantCulture, out var defTax) || defTax < 0m || defTax > 100m)
                    throw new ValidationException("نسبة الضريبة الافتراضية يجب أن تكون بين 0 و 100%.");

                var values = new Dictionary<string, string>
                {
                    [TradeSettingKeys.DefaultPurchaseWarehouseId] = (DefaultPurchaseWarehouse?.Id ?? 0).ToString(CultureInfo.InvariantCulture),
                    [TradeSettingKeys.RequireSupplierOnPurchase] = RequireSupplierOnPurchase.ToString(),
                    [TradeSettingKeys.AutoUpdateLastPurchasePrice] = AutoUpdateLastPurchasePrice.ToString(),
                    [TradeSettingKeys.DefaultSalesWarehouseId] = (DefaultSalesWarehouse?.Id ?? 0).ToString(CultureInfo.InvariantCulture),
                    [TradeSettingKeys.DefaultCustomerId] = (DefaultCustomer?.Id ?? 0).ToString(CultureInfo.InvariantCulture),
                    [TradeSettingKeys.RequireCustomerOnCreditSale] = RequireCustomerOnCreditSale.ToString(),
                    [TradeSettingKeys.WarnOnCreditLimitExceeded] = WarnOnCreditLimitExceeded.ToString(),
                    [TradeSettingKeys.AllowItemDiscount] = AllowItemDiscount.ToString(),
                    [TradeSettingKeys.AllowInvoiceDiscount] = AllowInvoiceDiscount.ToString(),
                    [TradeSettingKeys.AllowEditSalePrice] = AllowEditSalePrice.ToString(),
                    [TradeSettingKeys.AllowSellBelowCost] = AllowSellBelowCost.ToString(),
                    [TradeSettingKeys.MaxDiscountPercent] = maxDisc.ToString(CultureInfo.InvariantCulture),
                    [TradeSettingKeys.DefaultTaxPercent] = defTax.ToString(CultureInfo.InvariantCulture),
                    [TradeSettingKeys.RequireOriginalInvoiceForReturn] = RequireOriginalInvoiceForReturn.ToString(),
                    [TradeSettingKeys.PreventReturnExceedingOriginalQty] = PreventReturnExceedingOriginalQty.ToString()
                };

                await _settings.SaveGroupAsync(TradeSettingKeys.Group, values);
                await _audit.LogAsync(AuditAction.Update, Screen, "TradeSettings", "1", null, JsonSerializer.Serialize(values));
                _msg.Show("تم حفظ إعدادات المبيعات والمشتريات بنجاح.", Title, MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }
    }
}
