using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Settings_VM
{
    public class InitRow
    {
        public int Id { get; set; }
        public string Code => Id.ToString();
        public string Name { get; set; } = string.Empty;
        public string Symbol { get; set; } = string.Empty;
        public string ParentName { get; set; } = "-";
        public int? ParentId { get; set; }
        public string Description { get; set; } = string.Empty;
    }
    public class ParentOption
    {
        public int? Id { get; set; }
        public string DisplayName { get; set; } = string.Empty;
        public override string ToString() => DisplayName;
    }
    public class CurrencyRow
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Symbol { get; set; } = string.Empty;
        public decimal ExchangeRate { get; set; }
        public bool IsBase { get; set; }
        public bool IsActive { get; set; }
        public string IsBaseLabel => IsBase ? "نعم" : "لا";
        public string Status => IsActive ? "نشطة" : "موقوفة";
    }
    public class PaymentMethodRow
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Status => "ثابتة";
    }

    /// <summary>
    /// إدارة التهيئة. المفعّل: التصنيفات (إضافة وتعديل)، الوحدات (إضافة وتعديل)، العملات (إضافة وتعديل غير الأساسية).
    /// طرق الدفع ثابتة (نقدي، آجل، تحويل) للعرض. الصناديق والبنوك حسابات في دليل الحسابات وتُدار منه.
    /// </summary>
    public partial class UC_Initialization_Management_VM : ObservableObject
    {
        private const string Title = "إدارة التهيئة";
        private readonly IItemCategoryService _cats;
        private readonly IUnitService _units;
        private readonly ICurrencyService _curr;
        private readonly IMessageService _msg;

        public UC_Initialization_Management_VM(IItemCategoryService cats, IUnitService units, ICurrencyService curr, IMessageService msg)
        {
            _cats = cats; _units = units; _curr = curr; _msg = msg;
            SaveCategoryCommand = new AsyncRelayCommand(SaveCategoryAsync);
            SaveUnitCommand = new AsyncRelayCommand(SaveUnitAsync);
            SaveCurrencyCommand = new AsyncRelayCommand(SaveCurrencyAsync);
            SaveCashBoxCommand = new RelayCommand(() => Note("الصناديق والبنوك حسابات في دليل الحسابات (تحت حساب النقدية/البنك). أضفها من شاشة دليل الحسابات."));
            SaveBankCommand = new RelayCommand(() => Note("الصناديق والبنوك حسابات في دليل الحسابات (تحت حساب النقدية/البنك). أضفها من شاشة دليل الحسابات."));
            SavePaymentMethodCommand = new RelayCommand(() => Note("طرق الدفع ثابتة في النظام: نقدي، آجل، تحويل."));
            PaymentMethods.Add(new PaymentMethodRow { Id = 1, Name = "نقدي", Description = "دفع فوري في الصندوق" });
            PaymentMethods.Add(new PaymentMethodRow { Id = 2, Name = "آجل", Description = "على حساب العميل/المورد" });
            PaymentMethods.Add(new PaymentMethodRow { Id = 3, Name = "تحويل", Description = "تحويل بنكي" });
            _ = LoadAllAsync();
        }

        public IAsyncRelayCommand SaveCategoryCommand { get; }
        public IAsyncRelayCommand SaveUnitCommand { get; }
        public IAsyncRelayCommand SaveCurrencyCommand { get; }
        public IRelayCommand SaveCashBoxCommand { get; }
        public IRelayCommand SaveBankCommand { get; }
        public IRelayCommand SavePaymentMethodCommand { get; }

        public ObservableCollection<InitRow> Categories { get; } = new();
        public ObservableCollection<ParentOption> ParentCategories { get; } = new();
        public ObservableCollection<InitRow> Units { get; } = new();
        public ObservableCollection<CurrencyRow> Currencies { get; } = new();
        public ObservableCollection<PaymentMethodRow> PaymentMethods { get; } = new();
        public ObservableCollection<InitRow> CashBoxes { get; } = new();
        public ObservableCollection<InitRow> Banks { get; } = new();
        public ObservableCollection<InitRow> Employees { get; } = new();

        [ObservableProperty] private int _selectedInitTabIndex;

        // التصنيفات
        [ObservableProperty] private string _categoryCode = string.Empty;
        [ObservableProperty] private string _categoryName = string.Empty;
        [ObservableProperty] private string _categoryDescription = string.Empty;
        [ObservableProperty] private ParentOption? _selectedParentCategory;
        [ObservableProperty] private InitRow? _selectedCategory;
        // الوحدات
        [ObservableProperty] private string _unitCode = string.Empty;
        [ObservableProperty] private string _unitName = string.Empty;
        [ObservableProperty] private string _unitSymbol = string.Empty;
        [ObservableProperty] private string _unitDescription = string.Empty;
        [ObservableProperty] private InitRow? _selectedUnit;
        // العملات
        [ObservableProperty] private string _currencyCode = string.Empty;
        [ObservableProperty] private string _currencyName = string.Empty;
        [ObservableProperty] private decimal _currencyRate = 1m;
        [ObservableProperty] private bool _isBaseCurrency;
        [ObservableProperty] private CurrencyRow? _selectedCurrency;
        // غير مفعّلة (للربط فقط)
        [ObservableProperty] private object? _selectedCashBox, _selectedBank, _selectedCashier, _selectedCashBoxCurrency, _selectedBankCurrency, _selectedPaymentMethod;
        [ObservableProperty] private string _cashBoxCode = string.Empty, _cashBoxName = string.Empty, _cashBoxDescription = string.Empty, _cashierName = string.Empty;
        [ObservableProperty] private bool _isDefaultCashBox;
        [ObservableProperty] private string _bankName = string.Empty, _bankAccountNumber = string.Empty, _bankPhone = string.Empty, _bankAddress = string.Empty, _bankDescription = string.Empty;
        [ObservableProperty] private string _paymentMethodId = string.Empty, _paymentMethodName = string.Empty, _paymentMethodDescription = string.Empty;

        partial void OnSelectedCategoryChanged(InitRow? value)
        {
            if (value == null) return;
            CategoryCode = value.Code; CategoryName = value.Name;
            SelectedParentCategory = ParentCategories.FirstOrDefault(p => p.Id == value.ParentId) ?? ParentCategories.FirstOrDefault();
        }
        partial void OnSelectedUnitChanged(InitRow? value) { if (value == null) return; UnitCode = value.Code; UnitName = value.Name; }
        partial void OnSelectedCurrencyChanged(CurrencyRow? value)
        {
            if (value == null) return;
            CurrencyCode = value.Code; CurrencyName = value.Name; CurrencyRate = value.ExchangeRate; IsBaseCurrency = value.IsBase;
        }

        private void Note(string t) => _msg.Show(t, Title, MessageType.Information);

        private async Task LoadAllAsync()
        {
            try
            {
                var cats = await _cats.GetAllAsync();
                Categories.Clear(); ParentCategories.Clear();
                ParentCategories.Add(new ParentOption { Id = null, DisplayName = "بدون (تصنيف رئيسي)" });
                foreach (var c in cats)
                {
                    Categories.Add(new InitRow { Id = c.Id, Name = c.Name, ParentId = c.ParentId, ParentName = cats.FirstOrDefault(x => x.Id == c.ParentId)?.Name ?? "-" });
                    ParentCategories.Add(new ParentOption { Id = c.Id, DisplayName = c.Name });
                }
                SelectedParentCategory = ParentCategories[0];
                Units.Clear();
                foreach (var u in await _units.GetAllAsync()) Units.Add(new InitRow { Id = u.Id, Name = u.Name });
                Currencies.Clear();
                foreach (var c in await _curr.GetAllAsync()) Currencies.Add(new CurrencyRow { Id = c.Id, Code = c.Code, Name = c.Name, Symbol = c.Symbol, ExchangeRate = c.ExchangeRate, IsBase = c.IsBase, IsActive = c.IsActive });
            }
            catch (ValidationException ex) { _msg.Show(ex.Message, Title, MessageType.Warning); }
            catch (Exception ex) { _msg.Show("تعذر تحميل بيانات التهيئة.", Title, MessageType.Error, details: ex.GetBaseException().Message); }
        }

        private async Task Guard(Func<Task> work, string ok)
        {
            try { await work(); await LoadAllAsync(); _msg.Show(ok, Title, MessageType.Success); }
            catch (ValidationException ex) { _msg.Show(ex.Message, Title, MessageType.Warning); }
            catch (Exception ex) { _msg.Show("تعذر الحفظ.", Title, MessageType.Error, details: ex.GetBaseException().Message); }
        }

        private Task SaveCategoryAsync() => Guard(async () =>
        {
            var parent = SelectedParentCategory?.Id;
            if (SelectedCategory != null) await _cats.RenameAsync(SelectedCategory.Id, CategoryName, parent);
            else await _cats.AddAsync(CategoryName, parent);
            SelectedCategory = null; CategoryCode = string.Empty; CategoryName = string.Empty;
        }, "تم حفظ التصنيف.");

        private Task SaveUnitAsync() => Guard(async () =>
        {
            if (SelectedUnit != null) await _units.RenameAsync(SelectedUnit.Id, UnitName);
            else await _units.AddAsync(UnitName);
            SelectedUnit = null; UnitCode = string.Empty; UnitName = string.Empty;
        }, "تم حفظ الوحدة.");

        private Task SaveCurrencyAsync() => Guard(async () =>
        {
            var sel = SelectedCurrency;
            if (sel == null && IsBaseCurrency) throw new ValidationException("العملة الأساسية موجودة مسبقاً ولا تُضاف من هنا.");
            await _curr.SaveAsync(new CurrencyInput { Id = sel?.Id, Code = sel?.Code ?? CurrencyCode, Name = CurrencyName, Symbol = sel?.Symbol ?? string.Empty, Rate = CurrencyRate, IsActive = sel?.IsActive ?? true });
            SelectedCurrency = null; CurrencyCode = string.Empty; CurrencyName = string.Empty; CurrencyRate = 1m; IsBaseCurrency = false;
        }, "تم حفظ العملة.");
    }
}
