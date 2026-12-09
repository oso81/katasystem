using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATA__System_1._0_Data;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Views.Services;
using Microsoft.EntityFrameworkCore;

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
        public string Name => DisplayName;
        public override string ToString() => DisplayName;
    }

    public class EmployeeOption
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public override string ToString() => Name;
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
        public string DisplayName => $"{Code} - {Name}";
        public string IsBaseLabel => IsBase ? "نعم" : "لا";
        public string Status => IsActive ? "نشطة" : "موقوفة";
    }

    public class CashBoxRow
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string CashierName { get; set; } = "-";
        public int? CurrencyId { get; set; }
        public string CurrencyCode { get; set; } = string.Empty;
        public string Status { get; set; } = "نشط";
        public bool IsDefault { get; set; }
        public string IsDefaultLabel => IsDefault ? "نعم" : "لا";
        public string Description { get; set; } = string.Empty;
    }

    public class BankRow
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string BankName { get; set; } = string.Empty;
        public string BankAccountNumber { get; set; } = string.Empty;
        public int? CurrencyId { get; set; }
        public string CurrencyCode { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public string Status { get; set; } = "نشط";
        public string Notes { get; set; } = string.Empty;
    }

    public class PaymentMethodRow
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public bool IsSystem { get; set; }
        public string Status => IsSystem ? "أساسية" : "مخصصة";
    }

    /// <summary>
    /// إدارة تهيئة النظام الكاملة: التصنيفات، وحدات القياس، الصناديق (حسابات فرعية حقيقية)،
    /// البنوك (حسابات فرعية حقيقية)، طرق الدفع، والعملات.
    /// </summary>
    public partial class UC_Initialization_Management_VM : ObservableObject
    {
        private const string Title = "إدارة التهيئة";
        private const string MetaGroup = "InitMeta";
        private const string PayMethodsGroup = "CustomPaymentMethods";

        private readonly IItemCategoryService _cats;
        private readonly IUnitService _units;
        private readonly ICurrencyService _curr;
        private readonly IAccountService _accounts;
        private readonly ISettingsService _settings;
        private readonly IDbContextFactory<DBContext> _factory;
        private readonly IMessageService _msg;

        public UC_Initialization_Management_VM(
            IItemCategoryService cats,
            IUnitService units,
            ICurrencyService curr,
            IAccountService accounts,
            ISettingsService settings,
            IDbContextFactory<DBContext> factory,
            IMessageService msg)
        {
            _cats = cats;
            _units = units;
            _curr = curr;
            _accounts = accounts;
            _settings = settings;
            _factory = factory;
            _msg = msg;

            SaveCategoryCommand = new AsyncRelayCommand(SaveCategoryAsync);
            SaveUnitCommand = new AsyncRelayCommand(SaveUnitAsync);
            SaveCurrencyCommand = new AsyncRelayCommand(SaveCurrencyAsync);
            SaveCashBoxCommand = new AsyncRelayCommand(SaveCashBoxAsync);
            SaveBankCommand = new AsyncRelayCommand(SaveBankAsync);
            SavePaymentMethodCommand = new AsyncRelayCommand(SavePaymentMethodAsync);

            _ = LoadAllAsync();
        }

        public IAsyncRelayCommand SaveCategoryCommand { get; }
        public IAsyncRelayCommand SaveUnitCommand { get; }
        public IAsyncRelayCommand SaveCurrencyCommand { get; }
        public IAsyncRelayCommand SaveCashBoxCommand { get; }
        public IAsyncRelayCommand SaveBankCommand { get; }
        public IAsyncRelayCommand SavePaymentMethodCommand { get; }

        public ObservableCollection<InitRow> Categories { get; } = new();
        public ObservableCollection<ParentOption> ParentCategories { get; } = new();
        public ObservableCollection<InitRow> Units { get; } = new();
        public ObservableCollection<CurrencyRow> Currencies { get; } = new();
        public ObservableCollection<PaymentMethodRow> PaymentMethods { get; } = new();
        public ObservableCollection<CashBoxRow> CashBoxes { get; } = new();
        public ObservableCollection<BankRow> Banks { get; } = new();
        public ObservableCollection<EmployeeOption> Employees { get; } = new();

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

        // الصناديق
        [ObservableProperty] private CashBoxRow? _selectedCashBox;
        [ObservableProperty] private EmployeeOption? _selectedCashier;
        [ObservableProperty] private CurrencyRow? _selectedCashBoxCurrency;
        [ObservableProperty] private string _cashBoxCode = string.Empty;
        [ObservableProperty] private string _cashBoxName = string.Empty;
        [ObservableProperty] private string _cashBoxDescription = string.Empty;
        [ObservableProperty] private bool _isDefaultCashBox;

        // البنوك
        [ObservableProperty] private BankRow? _selectedBank;
        [ObservableProperty] private CurrencyRow? _selectedBankCurrency;
        [ObservableProperty] private string _bankName = string.Empty;
        [ObservableProperty] private string _bankAccountNumber = string.Empty;
        [ObservableProperty] private string _bankPhone = string.Empty;
        [ObservableProperty] private string _bankAddress = string.Empty;
        [ObservableProperty] private string _bankDescription = string.Empty;

        // طرق الدفع
        [ObservableProperty] private PaymentMethodRow? _selectedPaymentMethod;
        [ObservableProperty] private string _paymentMethodId = string.Empty;
        [ObservableProperty] private string _paymentMethodName = string.Empty;
        [ObservableProperty] private string _paymentMethodDescription = string.Empty;

        partial void OnSelectedCategoryChanged(InitRow? value)
        {
            if (value == null) return;
            CategoryCode = value.Code;
            CategoryName = value.Name;
            CategoryDescription = value.Description;
            SelectedParentCategory = ParentCategories.FirstOrDefault(p => p.Id == value.ParentId) ?? ParentCategories.FirstOrDefault();
        }

        partial void OnSelectedUnitChanged(InitRow? value)
        {
            if (value == null) return;
            UnitCode = value.Code;
            UnitName = value.Name;
            UnitSymbol = value.Symbol;
            UnitDescription = value.Description;
        }

        partial void OnSelectedCurrencyChanged(CurrencyRow? value)
        {
            if (value == null) return;
            CurrencyCode = value.Code;
            CurrencyName = value.Name;
            CurrencyRate = value.ExchangeRate;
            IsBaseCurrency = value.IsBase;
        }

        partial void OnSelectedCashBoxChanged(CashBoxRow? value)
        {
            if (value == null) return;
            CashBoxCode = value.Code;
            CashBoxName = value.Name;
            CashBoxDescription = value.Description;
            IsDefaultCashBox = value.IsDefault;
            SelectedCashier = Employees.FirstOrDefault(e => e.Name == value.CashierName);
            SelectedCashBoxCurrency = Currencies.FirstOrDefault(c => c.Id == value.CurrencyId) ?? Currencies.FirstOrDefault(c => c.IsBase);
        }

        partial void OnSelectedBankChanged(BankRow? value)
        {
            if (value == null) return;
            BankName = value.BankName;
            BankAccountNumber = value.BankAccountNumber;
            BankPhone = value.Phone;
            BankAddress = value.Address;
            BankDescription = value.Notes;
            SelectedBankCurrency = Currencies.FirstOrDefault(c => c.Id == value.CurrencyId) ?? Currencies.FirstOrDefault(c => c.IsBase);
        }

        partial void OnSelectedPaymentMethodChanged(PaymentMethodRow? value)
        {
            if (value == null) return;
            PaymentMethodId = value.Id.ToString();
            PaymentMethodName = value.Name;
            PaymentMethodDescription = value.Description;
        }

        private sealed class CashBoxMeta { public string? Cashier { get; set; } public string? Description { get; set; } }
        private sealed class BankMeta { public string? AccountNumber { get; set; } public string? Phone { get; set; } public string? Address { get; set; } public string? Notes { get; set; } }

        private async Task LoadAllAsync()
        {
            try
            {
                var meta = await _settings.GetGroupAsync(MetaGroup);

                // 1) التصنيفات
                var cats = await _cats.GetAllAsync();
                Categories.Clear();
                ParentCategories.Clear();
                ParentCategories.Add(new ParentOption { Id = null, DisplayName = "بدون (تصنيف رئيسي)" });
                foreach (var c in cats)
                {
                    Categories.Add(new InitRow
                    {
                        Id = c.Id,
                        Name = c.Name,
                        ParentId = c.ParentId,
                        ParentName = cats.FirstOrDefault(x => x.Id == c.ParentId)?.Name ?? "-",
                        Description = meta.TryGetValue($"CatDesc:{c.Id}", out var d) ? d : string.Empty
                    });
                    ParentCategories.Add(new ParentOption { Id = c.Id, DisplayName = c.Name });
                }
                SelectedParentCategory = ParentCategories[0];

                // 2) الوحدات
                Units.Clear();
                foreach (var u in await _units.GetAllAsync())
                {
                    Units.Add(new InitRow
                    {
                        Id = u.Id,
                        Name = u.Name,
                        Symbol = meta.TryGetValue($"UnitSym:{u.Id}", out var s) ? s : string.Empty,
                        Description = meta.TryGetValue($"UnitDesc:{u.Id}", out var d) ? d : string.Empty
                    });
                }

                // 3) العملات
                Currencies.Clear();
                var currList = await _curr.GetAllAsync();
                foreach (var c in currList)
                    Currencies.Add(new CurrencyRow { Id = c.Id, Code = c.Code, Name = c.Name, Symbol = c.Symbol, ExchangeRate = c.ExchangeRate, IsBase = c.IsBase, IsActive = c.IsActive });

                var baseCur = Currencies.FirstOrDefault(c => c.IsBase) ?? Currencies.FirstOrDefault();
                SelectedCashBoxCurrency ??= baseCur;
                SelectedBankCurrency ??= baseCur;

                // 4) الموظفون / أمناء الصناديق + الصناديق والبنوك الفعلية من دليل الحسابات
                await using (var db = await _factory.CreateDbContextAsync())
                {
                    var users = await db.Users.AsNoTracking().Where(u => u.IsActive).OrderBy(u => u.Id).Select(u => new EmployeeOption { Id = u.Id, Name = u.FullName }).ToListAsync();
                    Employees.Clear();
                    foreach (var u in users) Employees.Add(u);

                    var st = await db.AccountingSettings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == 1);
                    var allAccs = await db.Accounts.AsNoTracking().Include(a => a.Currency).Where(a => a.AccountType == AccountType.Sub).OrderBy(a => a.AccountNumber).ToListAsync();

                    var cashAcc = allAccs.FirstOrDefault(a => a.Id == st?.CashAccountId);
                    var bankAcc = allAccs.FirstOrDefault(a => a.Id == st?.BankAccountId);
                    var exclude = new[] { st?.CustomersAccountId, st?.InventoryAccountId, st?.InputTaxAccountId, st?.SuppliersAccountId, st?.OutputTaxAccountId }
                        .Where(x => x != null).Select(x => x!.Value).ToHashSet();

                    CashBoxes.Clear();
                    Banks.Clear();

                    foreach (var a in allAccs)
                    {
                        if (exclude.Contains(a.Id)) continue;
                        bool isBank = a.Id == st?.BankAccountId
                                      || (bankAcc != null && a.ParentId == bankAcc.ParentId && a.Id != st?.CashAccountId && (a.Name.Contains("بنك") || a.Name.Contains("مصرف") || meta.ContainsKey($"BankMeta:{a.Id}")))
                                      || meta.ContainsKey($"BankMeta:{a.Id}");
                        bool isCash = !isBank && (a.Id == st?.CashAccountId
                                      || (cashAcc != null && a.ParentId == cashAcc.ParentId && (a.Name.Contains("صندوق") || a.Name.Contains("نقد") || a.Name.Contains("خزين") || meta.ContainsKey($"CashMeta:{a.Id}")))
                                      || meta.ContainsKey($"CashMeta:{a.Id}"));

                        var curCode = a.Currency?.Code ?? baseCur?.Code ?? "YER";
                        if (isCash)
                        {
                            CashBoxMeta? cm = null;
                            if (meta.TryGetValue($"CashMeta:{a.Id}", out var cj)) try { cm = JsonSerializer.Deserialize<CashBoxMeta>(cj); } catch { }
                            CashBoxes.Add(new CashBoxRow
                            {
                                Id = a.Id, Code = a.AccountNumber, Name = a.Name,
                                CashierName = string.IsNullOrWhiteSpace(cm?.Cashier) ? "-" : cm.Cashier!,
                                CurrencyId = a.CurrencyId ?? baseCur?.Id, CurrencyCode = curCode,
                                Status = a.IsActive && !a.IsSuspended ? "نشط" : "موقوف",
                                IsDefault = a.Id == st?.CashAccountId,
                                Description = cm?.Description ?? string.Empty
                            });
                        }
                        else if (isBank)
                        {
                            BankMeta? bm = null;
                            if (meta.TryGetValue($"BankMeta:{a.Id}", out var bj)) try { bm = JsonSerializer.Deserialize<BankMeta>(bj); } catch { }
                            Banks.Add(new BankRow
                            {
                                Id = a.Id, Code = a.AccountNumber, BankName = a.Name,
                                BankAccountNumber = bm?.AccountNumber ?? a.AccountNumber,
                                CurrencyId = a.CurrencyId ?? baseCur?.Id, CurrencyCode = curCode,
                                Phone = bm?.Phone ?? string.Empty, Address = bm?.Address ?? string.Empty,
                                Status = a.IsActive && !a.IsSuspended ? "نشط" : "موقوف",
                                Notes = bm?.Notes ?? string.Empty
                            });
                        }
                    }
                }

                // 5) طرق الدفع (الأساسية + المخصصة المحفوظة)
                var pmGroup = await _settings.GetGroupAsync(PayMethodsGroup);
                PaymentMethods.Clear();
                PaymentMethods.Add(new PaymentMethodRow { Id = 1, Name = "نقدي", Description = pmGroup.GetValueOrDefault("SysDesc:1", "دفع فوري في الصندوق"), IsSystem = true });
                PaymentMethods.Add(new PaymentMethodRow { Id = 2, Name = "آجل", Description = pmGroup.GetValueOrDefault("SysDesc:2", "على حساب العميل/المورد"), IsSystem = true });
                PaymentMethods.Add(new PaymentMethodRow { Id = 3, Name = "تحويل", Description = pmGroup.GetValueOrDefault("SysDesc:3", "تحويل بنكي"), IsSystem = true });
                foreach (var kv in pmGroup.Where(k => k.Key.StartsWith("Custom:", StringComparison.Ordinal)).OrderBy(k => k.Key))
                {
                    if (int.TryParse(kv.Key["Custom:".Length..], out var cid))
                    {
                        var parts = kv.Value.Split('|', 2);
                        PaymentMethods.Add(new PaymentMethodRow { Id = cid, Name = parts[0], Description = parts.Length > 1 ? parts[1] : string.Empty, IsSystem = false });
                    }
                }
            }
            catch (ValidationException ex) { _msg.Show(ex.Message, Title, MessageType.Warning); }
            catch (Exception ex) { _msg.Show("تعذر تحميل بيانات التهيئة.", Title, MessageType.Error, details: ex.GetBaseException().Message); }
        }

        private async Task SaveMetaAsync(string key, string value)
        {
            var g = await _settings.GetGroupAsync(MetaGroup);
            g[key] = value ?? string.Empty;
            await _settings.SaveGroupAsync(MetaGroup, g);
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
            int id;
            if (SelectedCategory != null)
            {
                id = SelectedCategory.Id;
                await _cats.RenameAsync(id, CategoryName, parent);
            }
            else
            {
                id = await _cats.AddAsync(CategoryName, parent);
            }
            await SaveMetaAsync($"CatDesc:{id}", CategoryDescription.Trim());
            SelectedCategory = null; CategoryCode = string.Empty; CategoryName = string.Empty; CategoryDescription = string.Empty;
        }, "تم حفظ التصنيف بنجاح.");

        private Task SaveUnitAsync() => Guard(async () =>
        {
            int id;
            if (SelectedUnit != null)
            {
                id = SelectedUnit.Id;
                await _units.RenameAsync(id, UnitName);
            }
            else
            {
                id = await _units.AddAsync(UnitName);
            }
            var g = await _settings.GetGroupAsync(MetaGroup);
            g[$"UnitSym:{id}"] = UnitSymbol.Trim();
            g[$"UnitDesc:{id}"] = UnitDescription.Trim();
            await _settings.SaveGroupAsync(MetaGroup, g);
            SelectedUnit = null; UnitCode = string.Empty; UnitName = string.Empty; UnitSymbol = string.Empty; UnitDescription = string.Empty;
        }, "تم حفظ وحدة القياس بنجاح.");

        private Task SaveCashBoxAsync() => Guard(async () =>
        {
            var name = (CashBoxName ?? string.Empty).Trim();
            if (name.Length == 0) throw new ValidationException("أدخل اسم الصندوق.");

            int accountId;
            await using (var db = await _factory.CreateDbContextAsync())
            {
                var st = await db.AccountingSettings.FirstOrDefaultAsync(x => x.Id == 1);
                var refCash = st?.CashAccountId != null ? await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == st.CashAccountId) : null;
                var parentId = refCash?.ParentId ?? (await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.AccountType == AccountType.Main && a.Category == AccountCategory.Assets))?.Id;

                if (SelectedCashBox != null)
                {
                    var existing = await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == SelectedCashBox.Id)
                        ?? throw new ValidationException("حساب الصندوق غير موجود.");
                    existing.Name = name;
                    if (!await _accounts.HasMovementsAsync(existing.Id) && SelectedCashBoxCurrency != null)
                        existing.CurrencyId = SelectedCashBoxCurrency.Id;
                    accountId = await _accounts.SaveAsync(existing);
                }
                else
                {
                    var nextCode = await _accounts.GenerateNextCodeAsync(parentId);
                    accountId = await _accounts.SaveAsync(new Account
                    {
                        AccountNumber = nextCode,
                        Name = name,
                        ParentId = parentId,
                        Level = (refCash?.Level ?? 3),
                        AccountType = AccountType.Sub,
                        Category = AccountCategory.Assets,
                        FinalReport = FinalReportType.BalanceSheet,
                        Nature = AccountNature.Debit,
                        CurrencyId = SelectedCashBoxCurrency?.Id,
                        IsActive = true
                    });
                }

                if (IsDefaultCashBox && st != null)
                {
                    st.CashAccountId = accountId;
                    await db.SaveChangesAsync();
                }
            }

            var metaJson = JsonSerializer.Serialize(new CashBoxMeta { Cashier = SelectedCashier?.Name, Description = CashBoxDescription.Trim() });
            await SaveMetaAsync($"CashMeta:{accountId}", metaJson);
            SelectedCashBox = null; CashBoxCode = string.Empty; CashBoxName = string.Empty; CashBoxDescription = string.Empty; IsDefaultCashBox = false;
        }, "تم حفظ الصندوق وربطه بدليل الحسابات بنجاح.");

        private Task SaveBankAsync() => Guard(async () =>
        {
            var name = (BankName ?? string.Empty).Trim();
            if (name.Length == 0) throw new ValidationException("أدخل اسم البنك.");

            int accountId;
            await using (var db = await _factory.CreateDbContextAsync())
            {
                var st = await db.AccountingSettings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == 1);
                var refBank = st?.BankAccountId != null ? await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == st.BankAccountId) : null;
                var parentId = refBank?.ParentId ?? (await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.AccountType == AccountType.Main && a.Category == AccountCategory.Assets))?.Id;

                if (SelectedBank != null)
                {
                    var existing = await db.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == SelectedBank.Id)
                        ?? throw new ValidationException("حساب البنك غير موجود.");
                    existing.Name = name;
                    if (!await _accounts.HasMovementsAsync(existing.Id) && SelectedBankCurrency != null)
                        existing.CurrencyId = SelectedBankCurrency.Id;
                    accountId = await _accounts.SaveAsync(existing);
                }
                else
                {
                    var nextCode = await _accounts.GenerateNextCodeAsync(parentId);
                    accountId = await _accounts.SaveAsync(new Account
                    {
                        AccountNumber = nextCode,
                        Name = name,
                        ParentId = parentId,
                        Level = (refBank?.Level ?? 3),
                        AccountType = AccountType.Sub,
                        Category = AccountCategory.Assets,
                        FinalReport = FinalReportType.BalanceSheet,
                        Nature = AccountNature.Debit,
                        CurrencyId = SelectedBankCurrency?.Id,
                        IsActive = true
                    });
                }
            }

            var metaJson = JsonSerializer.Serialize(new BankMeta
            {
                AccountNumber = BankAccountNumber.Trim(),
                Phone = BankPhone.Trim(),
                Address = BankAddress.Trim(),
                Notes = BankDescription.Trim()
            });
            await SaveMetaAsync($"BankMeta:{accountId}", metaJson);
            SelectedBank = null; BankName = string.Empty; BankAccountNumber = string.Empty; BankPhone = string.Empty; BankAddress = string.Empty; BankDescription = string.Empty;
        }, "تم حفظ البنك وربطه بدليل الحسابات بنجاح.");

        private Task SavePaymentMethodAsync() => Guard(async () =>
        {
            var name = (PaymentMethodName ?? string.Empty).Trim();
            if (name.Length == 0) throw new ValidationException("أدخل اسم طريقة الدفع.");

            var g = await _settings.GetGroupAsync(PayMethodsGroup);
            if (SelectedPaymentMethod != null && SelectedPaymentMethod.IsSystem)
            {
                g[$"SysDesc:{SelectedPaymentMethod.Id}"] = PaymentMethodDescription.Trim();
            }
            else if (SelectedPaymentMethod != null)
            {
                g[$"Custom:{SelectedPaymentMethod.Id}"] = $"{name}|{PaymentMethodDescription.Trim()}";
            }
            else
            {
                int nextId = PaymentMethods.Count == 0 ? 4 : Math.Max(4, PaymentMethods.Max(x => x.Id) + 1);
                g[$"Custom:{nextId}"] = $"{name}|{PaymentMethodDescription.Trim()}";
            }
            await _settings.SaveGroupAsync(PayMethodsGroup, g);
            SelectedPaymentMethod = null; PaymentMethodId = string.Empty; PaymentMethodName = string.Empty; PaymentMethodDescription = string.Empty;
        }, "تم حفظ طريقة الدفع بنجاح.");

        private Task SaveCurrencyAsync() => Guard(async () =>
        {
            var sel = SelectedCurrency;
            if (sel != null && sel.IsBase && !IsBaseCurrency)
                throw new ValidationException("يجب وجود عملة أساسية واحدة؛ لتغييرها اختر عملة أخرى وفعّل خيار «عملة أساسية».");

            var id = await _curr.SaveAsync(new CurrencyInput
            {
                Id = sel?.Id,
                Code = sel?.Code ?? CurrencyCode,
                Name = CurrencyName,
                Symbol = sel?.Symbol ?? string.Empty,
                Rate = IsBaseCurrency ? 1m : CurrencyRate,
                IsActive = sel?.IsActive ?? true
            });

            if (IsBaseCurrency && (sel == null || !sel.IsBase))
            {
                await using var db = await _factory.CreateDbContextAsync();
                if (await db.JournalEntries.AsNoTracking().AnyAsync(j => j.IsPosted))
                    throw new ValidationException("تم حفظ العملة، لكن لا يمكن تغيير العملة الأساسية بعد وجود قيود يومية مرحّلة.");

                var allCur = await db.Currencies.ToListAsync();
                foreach (var c in allCur)
                {
                    c.IsBase = c.Id == id;
                    if (c.IsBase) { c.ExchangeRate = 1m; c.IsActive = true; }
                }
                var comp = await db.CompanySettings.FirstOrDefaultAsync();
                if (comp != null) comp.BaseCurrencyId = id;
                await db.SaveChangesAsync();
                DataChangeHub.Publish(nameof(Currency));
            }

            SelectedCurrency = null; CurrencyCode = string.Empty; CurrencyName = string.Empty; CurrencyRate = 1m; IsBaseCurrency = false;
        }, "تم حفظ العملة بنجاح.");
    }
}
