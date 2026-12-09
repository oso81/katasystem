using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Helpers;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Accounting_VM
{
    public class EnumOption<T> where T : struct, Enum
    {
        public T Value { get; init; }
        public string Name { get; init; } = string.Empty;
    }

    public class AccountItem
    {
        public int Id { get; init; }
        public int Level { get; init; }
        public string DisplayName { get; init; } = string.Empty;
    }

    public partial class AccountNode : ObservableObject
    {
        public Account Account { get; }
        public ObservableCollection<AccountNode> Children { get; } = new();
        public Action<AccountNode>? Selected { get; set; }
        public AccountNode(Account a) => Account = a;
        public string AccountCode => Account.AccountNumber;
        public string AccountName => Account.IsActive ? Account.Name : Account.Name + " (موقوف)";
        [ObservableProperty] private bool _isExpanded;
        [ObservableProperty] private bool _isSelected;
        partial void OnIsSelectedChanged(bool value) { if (value) Selected?.Invoke(this); }
    }

    public partial class AccountCurrencyRow : ObservableObject
    {
        public int CurrencyId { get; init; }
        public string CurrencyCode { get; init; } = string.Empty;
        public string CurrencyName { get; init; } = string.Empty;
        public decimal ExchangeRate { get; init; } = 1m;
        public Action<AccountCurrencyRow>? Enabled { get; set; }
        [ObservableProperty] private bool _isEnabled;
        [ObservableProperty] private decimal _minLimit;
        [ObservableProperty] private decimal _maxLimit;
        [ObservableProperty] private decimal _openingBalance;
        partial void OnIsEnabledChanged(bool value) { if (value) Enabled?.Invoke(this); }
    }

    public partial class UC_Chart_Of_Accounts_VM : ObservableObject
    {
        private readonly IAccountService _accounts;
        private readonly ISettingsService _settings;
        private readonly IMessageService _msg;
        private List<Account> _all = new();
        private List<Currency> _currencies = new();
        private bool _loadingForm;
        private bool _syncingRows;
        private int _currentId;   // 0 = حساب جديد

        public UC_Chart_Of_Accounts_VM(IAccountService accounts, ISettingsService settings, IMessageService msg)
        {
            _accounts = accounts; _settings = settings; _msg = msg;
            AccountTypes = new()
            {
                new() { Value = AccountType.Main, Name = "رئيسي" },
                new() { Value = AccountType.Sub, Name = "فرعي" }
            };
            AccountCategories = new()
            {
                new() { Value = AccountCategory.Assets, Name = "أصول" }, new() { Value = AccountCategory.Liabilities, Name = "خصوم" },
                new() { Value = AccountCategory.Equity, Name = "حقوق ملكية" }, new() { Value = AccountCategory.Revenue, Name = "إيرادات" },
                new() { Value = AccountCategory.Expenses, Name = "مصروفات" }
            };
            FinalReportTypes = new()
            {
                new() { Value = FinalReportType.BalanceSheet, Name = "الميزانية العمومية" },
                new() { Value = FinalReportType.IncomeStatement, Name = "قائمة الدخل" },
                new() { Value = FinalReportType.TradingAccount, Name = "حساب المتاجرة" }
            };
            LinkedEntities = new() { "غير مرتبط", "مرتبط بعميل / مورد / صندوق" };

            NewCommand = new RelayCommand(NewAccount);
            SaveCommand = new AsyncRelayCommand(SaveAsync);
            DeleteCommand = new AsyncRelayCommand(DeleteAsync);
            GenerateAccountCodeCommand = new AsyncRelayCommand(GenerateCodeAsync);
            ExpandAllCommand = new RelayCommand(() => SetExpanded(AccountsTree, true));
            CollapseAllCommand = new RelayCommand(() => SetExpanded(AccountsTree, false));
            FirstCommand = new RelayCommand(() => Go(0, absolute: true));
            LastCommand = new RelayCommand(() => Go(int.MaxValue, absolute: true));
            NextCommand = new RelayCommand(() => Go(1));
            PreviousCommand = new RelayCommand(() => Go(-1));
            SearchCommand = new RelayCommand(JumpToSearch);
            PrintCommand = new AsyncRelayCommand(PrintChartAsync);
            ExportCommand = new AsyncRelayCommand(ExportPdfAsync);
            ListCommand = new AsyncRelayCommand(ExportExcelAsync);
            _ = LoadAsync(null);
        }

        // ===== أوامر شريط الأدوات الموحد =====
        public IRelayCommand NewCommand { get; }
        public IAsyncRelayCommand SaveCommand { get; }
        public IAsyncRelayCommand DeleteCommand { get; }
        public IRelayCommand FirstCommand { get; }
        public IRelayCommand LastCommand { get; }
        public IRelayCommand NextCommand { get; }
        public IRelayCommand PreviousCommand { get; }
        public IRelayCommand SearchCommand { get; }
        // الأوامر التالية غير مستعملة في هذه الشاشة (الزر يبقى غير فعال)
        public System.Windows.Input.ICommand? EditCommand => null;
        public IAsyncRelayCommand PrintCommand { get; }
        public IAsyncRelayCommand ExportCommand { get; }
        public IAsyncRelayCommand ListCommand { get; }
        public string SearchText { get => TreeSearchText; set => TreeSearchText = value; }

        public IAsyncRelayCommand GenerateAccountCodeCommand { get; }
        public IRelayCommand ExpandAllCommand { get; }
        public IRelayCommand CollapseAllCommand { get; }

        // ===== الشجرة والقوائم =====
        public ObservableCollection<AccountNode> AccountsTree { get; } = new();
        public ObservableCollection<AccountItem> ParentAccounts { get; } = new();
        public ObservableCollection<EnumOption<AccountType>> AccountTypes { get; }
        public ObservableCollection<EnumOption<AccountCategory>> AccountCategories { get; }
        public ObservableCollection<EnumOption<FinalReportType>> FinalReportTypes { get; }
        public ObservableCollection<string> LinkedEntities { get; }
        public ObservableCollection<AccountCurrencyRow> AccountCurrencies { get; } = new();

        // ===== النموذج =====
        [ObservableProperty] private AccountItem? _selectedParentAccount;
        [ObservableProperty] private string _accountCode = string.Empty;
        [ObservableProperty] private string _accountName = string.Empty;
        [ObservableProperty] private int _accountLevel = 1;
        [ObservableProperty] private EnumOption<AccountType>? _selectedAccountType;
        [ObservableProperty] private EnumOption<AccountCategory>? _selectedAccountCategory;
        [ObservableProperty] private EnumOption<FinalReportType>? _selectedFinalReportType;
        [ObservableProperty] private bool _isStopped;
        [ObservableProperty] [NotifyPropertyChangedFor(nameof(IsCreditNature))] private bool _isDebitNature = true;
        public bool IsCreditNature { get => !IsDebitNature; set { if (value == IsDebitNature) IsDebitNature = !value; } }
        [ObservableProperty] private string? _selectedLinkedEntity;
        [ObservableProperty] private decimal _currentBalance;
        [ObservableProperty] private string _treeSearchText = string.Empty;

        partial void OnTreeSearchTextChanged(string value) => RebuildTree(_currentId == 0 ? null : _currentId);

        partial void OnSelectedParentAccountChanged(AccountItem? value)
        {
            if (_loadingForm) return;
            AccountLevel = value == null || value.Id == 0 ? 1 : value.Level + 1;
            if (value != null && value.Id != 0)
            {
                // الحساب الجديد يرث تصنيف الأب وتقريره الختامي وطبيعته
                var p = _all.FirstOrDefault(a => a.Id == value.Id);
                if (p != null)
                {
                    SelectedAccountCategory = AccountCategories.First(c => c.Value == p.Category);
                    SelectedFinalReportType = FinalReportTypes.First(c => c.Value == p.FinalReport);
                    IsDebitNature = p.Nature == AccountNature.Debit;
                }
            }
            if (_currentId == 0) _ = GenerateCodeAsync();
        }

        private void Fail(Exception ex)
        {
            if (ex is ValidationException) _msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning);
            else _msg.Show("حدث خطأ غير متوقع.", "دليل الحسابات", MessageType.Error, details: ex.GetBaseException().Message);
        }

        private async Task LoadAsync(int? selectId)
        {
            try
            {
                _all = await _accounts.GetAllAsync();
                _currencies = await _settings.GetActiveCurrenciesAsync();
                ParentAccounts.Clear();
                ParentAccounts.Add(new AccountItem { Id = 0, Level = 0, DisplayName = "— بدون (حساب رئيسي أعلى) —" });
                foreach (var a in _all.Where(a => a.AccountType == AccountType.Main && a.IsActive))
                    ParentAccounts.Add(new AccountItem { Id = a.Id, Level = a.Level, DisplayName = $"{a.AccountNumber} - {a.Name}" });
                RebuildTree(selectId);
                if (selectId == null && _currentId == 0) NewAccount();
            }
            catch (Exception ex) { Fail(ex); }
        }

        private void RebuildTree(int? selectId)
        {
            var expanded = new HashSet<int>();
            Collect(AccountsTree);
            void Collect(IEnumerable<AccountNode> nodes) { foreach (var n in nodes) { if (n.IsExpanded) expanded.Add(n.Account.Id); Collect(n.Children); } }

            var q = (TreeSearchText ?? string.Empty).Trim();
            var byParent = _all.ToLookup(a => a.ParentId);
            var matches = q.Length == 0 ? null : _all.Where(a => a.AccountNumber.Contains(q, StringComparison.OrdinalIgnoreCase) || a.Name.Contains(q, StringComparison.OrdinalIgnoreCase)).Select(a => a.Id).ToHashSet();
            var visible = new HashSet<int>();
            if (matches != null)
                foreach (var id in matches)
                    for (int? cur = id; cur != null; cur = _all.FirstOrDefault(a => a.Id == cur)?.ParentId) visible.Add(cur.Value);

            AccountNode? toSelect = null;
            AccountNode Build(Account a)
            {
                var node = new AccountNode(a) { Selected = OnNodeSelected, IsExpanded = expanded.Contains(a.Id) || matches != null };
                foreach (var c in byParent[a.Id].OrderBy(x => x.AccountNumber))
                    if (matches == null || visible.Contains(c.Id)) node.Children.Add(Build(c));
                if (selectId == a.Id) toSelect = node;
                return node;
            }
            _suppressSelect = true;
            AccountsTree.Clear();
            foreach (var r in byParent[null].OrderBy(x => x.AccountNumber))
                if (matches == null || visible.Contains(r.Id)) AccountsTree.Add(Build(r));
            _suppressSelect = false;
            if (toSelect != null)
            {
                // نوسّع آباء الحساب المحدد حتى يظهر
                foreach (var n in Flatten(AccountsTree)) if (Flatten(n.Children).Contains(toSelect)) n.IsExpanded = true;
                _suppressSelect = true; toSelect.IsSelected = true; _suppressSelect = false;
            }
        }

        private bool _suppressSelect;
        private static IEnumerable<AccountNode> Flatten(IEnumerable<AccountNode> nodes)
        {
            foreach (var n in nodes) { yield return n; foreach (var c in Flatten(n.Children)) yield return c; }
        }
        private static void SetExpanded(IEnumerable<AccountNode> nodes, bool v) { foreach (var n in Flatten(nodes)) n.IsExpanded = v; }

        private void OnNodeSelected(AccountNode node)
        {
            if (_suppressSelect) return;
            _ = LoadAccountAsync(node.Account);
        }

        private async Task LoadAccountAsync(Account a)
        {
            _loadingForm = true;
            try
            {
                _currentId = a.Id;
                SelectedParentAccount = ParentAccounts.FirstOrDefault(p => p.Id == (a.ParentId ?? 0));
                AccountCode = a.AccountNumber; AccountName = a.Name; AccountLevel = a.Level;
                SelectedAccountType = AccountTypes.First(x => x.Value == a.AccountType);
                SelectedAccountCategory = AccountCategories.First(x => x.Value == a.Category);
                SelectedFinalReportType = FinalReportTypes.First(x => x.Value == a.FinalReport);
                IsStopped = a.IsSuspended || !a.IsActive;
                IsDebitNature = a.Nature == AccountNature.Debit;
                SelectedLinkedEntity = LinkedEntities[a.IsLinked ? 1 : 0];
                BuildCurrencyRows(a.CurrencyId, a.MinBalance, a.MaxBalance, a.OpeningBalance);
            }
            finally { _loadingForm = false; }
            try { CurrentBalance = await _accounts.GetBalanceAsync(a.Id); } catch { CurrentBalance = 0; }
        }

        private void BuildCurrencyRows(int? currencyId, decimal min, decimal max, decimal opening)
        {
            _syncingRows = true;
            AccountCurrencies.Clear();
            var enabledId = currencyId ?? _currencies.FirstOrDefault(c => c.IsBase)?.Id;
            foreach (var c in _currencies)
            {
                var on = c.Id == enabledId;
                AccountCurrencies.Add(new AccountCurrencyRow
                {
                    CurrencyId = c.Id, CurrencyCode = c.Code, CurrencyName = c.Name, ExchangeRate = c.ExchangeRate,
                    IsEnabled = on, MinLimit = on ? min : 0, MaxLimit = on ? max : 0, OpeningBalance = on ? opening : 0,
                    Enabled = OnRowEnabled
                });
            }
            _syncingRows = false;
        }

        // الحساب بعملة واحدة: تفعيل صف يُلغي تفعيل البقية وينقل القيم إليه
        private void OnRowEnabled(AccountCurrencyRow row)
        {
            if (_syncingRows) return;
            _syncingRows = true;
            var prev = AccountCurrencies.FirstOrDefault(r => r != row && r.IsEnabled);
            if (prev != null) { row.MinLimit = prev.MinLimit; row.MaxLimit = prev.MaxLimit; row.OpeningBalance = prev.OpeningBalance; }
            foreach (var r in AccountCurrencies.Where(r => r != row)) { r.IsEnabled = false; r.MinLimit = r.MaxLimit = r.OpeningBalance = 0; }
            _syncingRows = false;
        }

        private void NewAccount()
        {
            _loadingForm = true;
            try
            {
                var sel = AccountsTree.Count > 0 ? Flatten(AccountsTree).FirstOrDefault(n => n.IsSelected)?.Account : null;
                _currentId = 0;
                AccountName = string.Empty; AccountCode = string.Empty; IsStopped = false;
                SelectedAccountType = AccountTypes.First(x => x.Value == AccountType.Sub);
                SelectedLinkedEntity = LinkedEntities[0];
                CurrentBalance = 0;
                var parent = sel != null && sel.AccountType == AccountType.Main ? sel : null;
                SelectedParentAccount = ParentAccounts.FirstOrDefault(p => p.Id == (parent?.Id ?? 0)) ?? ParentAccounts.FirstOrDefault();
                AccountLevel = parent == null ? 1 : parent.Level + 1;
                SelectedAccountCategory = AccountCategories.First(x => x.Value == (parent?.Category ?? AccountCategory.Assets));
                SelectedFinalReportType = FinalReportTypes.First(x => x.Value == (parent?.FinalReport ?? FinalReportType.BalanceSheet));
                IsDebitNature = (parent?.Nature ?? AccountNature.Debit) == AccountNature.Debit;
                BuildCurrencyRows(null, 0, 0, 0);
            }
            finally { _loadingForm = false; }
            _ = GenerateCodeAsync();
        }

        private async Task GenerateCodeAsync()
        {
            try
            {
                if (_currentId != 0) return;
                var pid = SelectedParentAccount is { Id: > 0 } p ? p.Id : (int?)null;
                AccountCode = await _accounts.GenerateNextCodeAsync(pid);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task SaveAsync()
        {
            try
            {
                var row = AccountCurrencies.FirstOrDefault(r => r.IsEnabled);
                var dto = new Account
                {
                    Id = _currentId, AccountNumber = AccountCode, Name = AccountName,
                    ParentId = SelectedParentAccount is { Id: > 0 } p ? p.Id : null,
                    AccountType = SelectedAccountType?.Value ?? AccountType.Sub,
                    Category = SelectedAccountCategory?.Value ?? AccountCategory.Assets,
                    FinalReport = SelectedFinalReportType?.Value ?? FinalReportType.BalanceSheet,
                    Nature = IsDebitNature ? AccountNature.Debit : AccountNature.Credit,
                    CurrencyId = row?.CurrencyId,
                    MinBalance = row?.MinLimit ?? 0, MaxBalance = row?.MaxLimit ?? 0, OpeningBalance = row?.OpeningBalance ?? 0,
                    IsSuspended = IsStopped
                };
                var id = await _accounts.SaveAsync(dto);
                await LoadAsync(id);
                if (_all.FirstOrDefault(a => a.Id == id) is { } saved) await LoadAccountAsync(saved);
                _msg.Show("تم حفظ الحساب.", "دليل الحسابات", MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task DeleteAsync()
        {
            try
            {
                if (_currentId == 0) throw new ValidationException("اختر حساباً من الشجرة لحذفه.");
                var r = _msg.Show($"هل تريد حذف الحساب \"{AccountName}\"؟ لا يمكن التراجع.", "حذف حساب", MessageType.Question, MessageBoxButtons.YesNo);
                if (r != DialogResult.Yes) return;
                await _accounts.DeleteAsync(_currentId);
                _currentId = 0;
                await LoadAsync(null);
                NewAccount();
                _msg.Show("تم حذف الحساب.", "دليل الحسابات", MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private void Go(int delta, bool absolute = false)
        {
            var flat = Flatten(AccountsTree).ToList();
            if (flat.Count == 0) return;
            var cur = flat.FindIndex(n => n.IsSelected);
            var idx = absolute ? (delta == int.MaxValue ? flat.Count - 1 : 0) : Math.Clamp((cur < 0 ? 0 : cur) + delta, 0, flat.Count - 1);
            foreach (var n in flat) if (n.IsSelected && n != flat[idx]) { _suppressSelect = true; n.IsSelected = false; _suppressSelect = false; }
            flat[idx].IsSelected = true;
        }

        private void JumpToSearch()
        {
            var first = Flatten(AccountsTree).FirstOrDefault();
            if (first != null) first.IsSelected = true;
        }

        private (List<ExportColumn> Cols, List<IReadOnlyList<string>> Rows) BuildChartExport()
        {
            var cols = new List<ExportColumn>
            {
                new() { Header = "رقم الحساب", Weight = 1.1 },
                new() { Header = "اسم الحساب", Weight = 2.4 },
                new() { Header = "النوع", Weight = 0.8 },
                new() { Header = "التصنيف", Weight = 1.0 },
                new() { Header = "المستوى", IsNumeric = true, Weight = 0.7 },
                new() { Header = "الرصيد الافتتاحي", IsNumeric = true, Weight = 1.2 },
                new() { Header = "الحالة", Weight = 0.8 }
            };
            string CatName(AccountCategory c) => AccountCategories.FirstOrDefault(x => x.Value == c)?.Name ?? c.ToString();
            var rows = _all.OrderBy(a => a.AccountNumber, StringComparer.Ordinal).Select(a => (IReadOnlyList<string>)new[]
            {
                a.AccountNumber,
                new string(' ', Math.Max(0, (a.Level - 1) * 2)) + a.Name,
                a.AccountType == AccountType.Main ? "رئيسي" : "فرعي",
                CatName(a.Category),
                a.Level.ToString(),
                a.OpeningBalance.ToAmountString(),
                a.IsActive ? "نشط" : "موقوف"
            }).ToList();
            return (cols, rows);
        }

        private async Task PrintChartAsync()
        {
            try
            {
                if (_all.Count == 0) { _msg.Show("لا توجد حسابات للطباعة.", "دليل الحسابات", MessageType.Information); return; }
                var (cols, rows) = BuildChartExport();
                var comp = await _settings.GetCompanyAsync();
                ReportExporter.PrintReport(comp, "دليل الحسابات", $"عدد الحسابات: {_all.Count}", cols, rows);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ExportPdfAsync()
        {
            try
            {
                if (_all.Count == 0) { _msg.Show("لا توجد حسابات للتصدير.", "دليل الحسابات", MessageType.Information); return; }
                var (cols, rows) = BuildChartExport();
                var comp = await _settings.GetCompanyAsync();
                var path = ReportExporter.ExportToPdfFile(comp, "دليل الحسابات", "ChartOfAccounts", $"عدد الحسابات: {_all.Count}", cols, rows);
                if (path != null) _msg.Show($"تم تصدير دليل الحسابات إلى PDF:\n{path}", "دليل الحسابات", MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ExportExcelAsync()
        {
            try
            {
                if (_all.Count == 0) { _msg.Show("لا توجد حسابات للتصدير.", "دليل الحسابات", MessageType.Information); return; }
                var (cols, rows) = BuildChartExport();
                var comp = await _settings.GetCompanyAsync();
                var path = ReportExporter.ExportToExcel("دليل الحسابات", "ChartOfAccounts", cols, rows, null, $"عدد الحسابات: {_all.Count}", comp);
                if (path != null) _msg.Show($"تم تصدير دليل الحسابات إلى Excel:\n{path}", "دليل الحسابات", MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }
    }
}
