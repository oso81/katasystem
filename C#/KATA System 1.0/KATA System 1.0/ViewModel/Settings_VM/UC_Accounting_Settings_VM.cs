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
    public class AccountPickItem
    {
        public int Id { get; init; }
        public string DisplayName { get; init; } = string.Empty;
        public override string ToString() => DisplayName;
    }

    /// <summary>صف فترة مالية: تبديل «مغلق» ينفذ الإقفال/الفتح فعلياً عبر الخدمة ويرجع التبديل عند الرفض.</summary>
    public partial class FiscalPeriodRow : ObservableObject
    {
        private readonly Func<FiscalPeriodRow, bool, Task<bool>> _apply;
        private bool _closed, _busy;
        public int Id { get; }
        public string MonthName { get; }
        public int Year { get; }
        public FiscalPeriodRow(FiscalPeriod p, Func<FiscalPeriodRow, bool, Task<bool>> apply)
        {
            Id = p.Id; Year = p.StartDate.Year; MonthName = JournalMonthName(p.StartDate.Month); _closed = p.IsClosed; _apply = apply;
        }
        private static string JournalMonthName(int m) => new[] { "كانون الثاني", "شباط", "آذار", "نيسان", "أيار", "حزيران", "تموز", "آب", "أيلول", "تشرين الأول", "تشرين الثاني", "كانون الأول" }[m - 1];
        public bool IsClosed
        {
            get => _closed;
            set
            {
                if (_closed == value || _busy) return;
                _ = ChangeAsync(value);
            }
        }
        private async Task ChangeAsync(bool value)
        {
            _busy = true;
            bool ok = await _apply(this, value);
            _busy = false;
            _closed = ok ? value : _closed;
            OnPropertyChanged(nameof(IsClosed));
        }
    }

    /// <summary>إعدادات المحاسبة الكاملة: سياسات القيود والترحيل + ربط الحسابات الافتراضية + إدارة الفترات المالية</summary>
    public partial class UC_Accounting_Settings_VM : ObservableObject
    {
        private const string Screen = "Settings.Accounting";
        private const string Title = "إعدادات الحسابات";
        private const string PolicyGroup = "AccountingPolicy";
        private const string ExtraLinksGroup = "AccountingLinks";

        private readonly IJournalService _svc;
        private readonly IDbContextFactory<DBContext> _factory;
        private readonly ISettingsService _settings;
        private readonly IPermissionService _perm;
        private readonly IAuditService _audit;
        private readonly IMessageService _msg;

        public UC_Accounting_Settings_VM(
            IJournalService svc,
            IDbContextFactory<DBContext> factory,
            ISettingsService settings,
            IPermissionService perm,
            IAuditService audit,
            IMessageService msg)
        {
            _svc = svc;
            _factory = factory;
            _settings = settings;
            _perm = perm;
            _audit = audit;
            _msg = msg;

            _fiscalYearStart = new DateTime(DateTime.Today.Year, 1, 1);
            _fiscalYearEnd = new DateTime(DateTime.Today.Year, 12, 31);
            GenerateFiscalPeriodsCommand = new AsyncRelayCommand(GenerateAsync);
            SaveAccountingSettingsCommand = new AsyncRelayCommand(SaveAllAsync);
            _ = LoadAsync();
        }

        public ObservableCollection<FiscalPeriodRow> FiscalPeriods { get; } = new();
        public ObservableCollection<AccountPickItem> Accounts { get; } = new();
        public IAsyncRelayCommand GenerateFiscalPeriodsCommand { get; }
        public IAsyncRelayCommand SaveAccountingSettingsCommand { get; }

        // ===== 1. سياسات القيود والترحيل =====
        [ObservableProperty] private bool _allowManualJournals = true;
        [ObservableProperty] private bool _allowDuplicateAccountInJournal = true;
        [ObservableProperty] private bool _requireJournalDescription = true;
        [ObservableProperty] private bool _allowMultiCurrencyJournals = true;
        [ObservableProperty] private bool _allowReversingEntries = true;
        [ObservableProperty] private bool _autoPostOnSave;
        [ObservableProperty] private bool _requireApprovalBeforePost = true;
        [ObservableProperty] private bool _allowUnpost = true;
        [ObservableProperty] private bool _autoNumberSubAccounts = true;
        [ObservableProperty] private bool _enableFiscalYearClosing = true;
        [ObservableProperty] private bool _requireAuditBeforeClosing;

        // ===== 2. ربط الحسابات الافتراضية =====
        [ObservableProperty] private AccountPickItem? _cashAccount;
        [ObservableProperty] private AccountPickItem? _bankAccount;
        [ObservableProperty] private AccountPickItem? _customersAccount;
        [ObservableProperty] private AccountPickItem? _suppliersAccount;
        [ObservableProperty] private AccountPickItem? _salesAccount;
        [ObservableProperty] private AccountPickItem? _salesReturnsAccount;
        [ObservableProperty] private AccountPickItem? _purchasesAccount;
        [ObservableProperty] private AccountPickItem? _purchaseReturnsAccount;
        [ObservableProperty] private AccountPickItem? _inventoryAccount;
        [ObservableProperty] private AccountPickItem? _cogsAccount;
        [ObservableProperty] private AccountPickItem? _currencyDiffAccount;
        [ObservableProperty] private AccountPickItem? _vatAccount;
        [ObservableProperty] private AccountPickItem? _profitLossAccount;
        [ObservableProperty] private AccountPickItem? _allowedDiscountAccount;
        [ObservableProperty] private AccountPickItem? _earnedDiscountAccount;

        // ===== 3. الفترات المالية =====
        [ObservableProperty] private DateTime? _fiscalYearStart;
        [ObservableProperty] private DateTime? _fiscalYearEnd;

        partial void OnFiscalYearStartChanged(DateTime? value)
        {
            if (value.HasValue) FiscalYearEnd = new DateTime(value.Value.Year, 12, 31);
        }

        private static bool B(Dictionary<string, string> d, string k, bool def)
            => d.TryGetValue(k, out var v) && bool.TryParse(v, out var b) ? b : def;

        private static int? IntOrNull(Dictionary<string, string> d, string k)
            => d.TryGetValue(k, out var v) && int.TryParse(v, out var id) && id > 0 ? id : null;

        private AccountPickItem? Pick(int? id) => id == null ? null : Accounts.FirstOrDefault(a => a.Id == id.Value);

        private async Task LoadAsync()
        {
            try
            {
                // 1) الفترات المالية
                var list = await _svc.GetPeriodsAsync();
                FiscalPeriods.Clear();
                foreach (var p in list.OrderByDescending(x => x.StartDate))
                    FiscalPeriods.Add(new FiscalPeriodRow(p, ApplyAsync));

                // 2) قائمة الحسابات النشطة + الحسابات الافتراضية من AccountingSettings
                await using (var db = await _factory.CreateDbContextAsync())
                {
                    var accs = await db.Accounts.AsNoTracking()
                        .Where(a => a.IsActive && !a.IsSuspended)
                        .OrderBy(a => a.AccountNumber)
                        .Select(a => new AccountPickItem { Id = a.Id, DisplayName = $"{a.AccountNumber} - {a.Name}" })
                        .ToListAsync();
                    Accounts.Clear();
                    foreach (var a in accs) Accounts.Add(a);

                    var st = await db.AccountingSettings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == 1)
                             ?? await db.AccountingSettings.AsNoTracking().FirstOrDefaultAsync();
                    var extra = await _settings.GetGroupAsync(ExtraLinksGroup);
                    if (st != null)
                    {
                        CashAccount = Pick(st.CashAccountId);
                        BankAccount = Pick(st.BankAccountId);
                        CustomersAccount = Pick(st.CustomersAccountId);
                        SuppliersAccount = Pick(st.SuppliersAccountId);
                        SalesAccount = Pick(st.SalesAccountId);
                        SalesReturnsAccount = Pick(st.SalesReturnAccountId);
                        InventoryAccount = Pick(st.InventoryAccountId);
                        CogsAccount = Pick(st.CostOfGoodsSoldAccountId);
                        VatAccount = Pick(st.OutputTaxAccountId ?? st.InputTaxAccountId);
                        AllowedDiscountAccount = Pick(st.SalesDiscountAccountId);
                        EarnedDiscountAccount = Pick(st.PurchaseDiscountAccountId);
                    }
                    PurchasesAccount = Pick(IntOrNull(extra, nameof(PurchasesAccount)) ?? st?.InventoryAccountId);
                    PurchaseReturnsAccount = Pick(IntOrNull(extra, nameof(PurchaseReturnsAccount)) ?? st?.InventoryAccountId);
                    CurrencyDiffAccount = Pick(IntOrNull(extra, nameof(CurrencyDiffAccount)) ?? st?.InventoryAdjustmentAccountId);
                    ProfitLossAccount = Pick(IntOrNull(extra, nameof(ProfitLossAccount)));
                }

                // 3) سياسات القيود والترحيل
                var pol = await _settings.GetGroupAsync(PolicyGroup);
                AllowManualJournals = B(pol, nameof(AllowManualJournals), true);
                AllowDuplicateAccountInJournal = B(pol, nameof(AllowDuplicateAccountInJournal), true);
                RequireJournalDescription = B(pol, nameof(RequireJournalDescription), true);
                AllowMultiCurrencyJournals = B(pol, nameof(AllowMultiCurrencyJournals), true);
                AllowReversingEntries = B(pol, nameof(AllowReversingEntries), true);
                AutoPostOnSave = B(pol, nameof(AutoPostOnSave), false);
                RequireApprovalBeforePost = B(pol, nameof(RequireApprovalBeforePost), true);
                AllowUnpost = B(pol, nameof(AllowUnpost), true);
                AutoNumberSubAccounts = B(pol, nameof(AutoNumberSubAccounts), true);
                EnableFiscalYearClosing = B(pol, nameof(EnableFiscalYearClosing), true);
                RequireAuditBeforeClosing = B(pol, nameof(RequireAuditBeforeClosing), false);
            }
            catch (ValidationException ex) { _msg.Show(ex.Message, Title, MessageType.Warning); }
            catch (Exception ex) { _msg.Show("تعذر تحميل إعدادات الحسابات.", Title, MessageType.Error, details: ex.GetBaseException().Message); }
        }

        private async Task SaveAllAsync()
        {
            try
            {
                if (!_perm.Can(Screen, PermissionAction.Edit))
                    throw new ValidationException("ليست لديك صلاحية تعديل إعدادات الحسابات.");

                // 1) حفظ السياسات في AppSettings
                var policies = new Dictionary<string, string>
                {
                    [nameof(AllowManualJournals)] = AllowManualJournals.ToString(),
                    [nameof(AllowDuplicateAccountInJournal)] = AllowDuplicateAccountInJournal.ToString(),
                    [nameof(RequireJournalDescription)] = RequireJournalDescription.ToString(),
                    [nameof(AllowMultiCurrencyJournals)] = AllowMultiCurrencyJournals.ToString(),
                    [nameof(AllowReversingEntries)] = AllowReversingEntries.ToString(),
                    [nameof(AutoPostOnSave)] = AutoPostOnSave.ToString(),
                    [nameof(RequireApprovalBeforePost)] = RequireApprovalBeforePost.ToString(),
                    [nameof(AllowUnpost)] = AllowUnpost.ToString(),
                    [nameof(AutoNumberSubAccounts)] = AutoNumberSubAccounts.ToString(),
                    [nameof(EnableFiscalYearClosing)] = EnableFiscalYearClosing.ToString(),
                    [nameof(RequireAuditBeforeClosing)] = RequireAuditBeforeClosing.ToString()
                };
                await _settings.SaveGroupAsync(PolicyGroup, policies);

                // 2) حفظ الحسابات الافتراضية الأساسية في جدول AccountingSettings
                await using (var db = await _factory.CreateDbContextAsync())
                {
                    var st = await db.AccountingSettings.FirstOrDefaultAsync(x => x.Id == 1)
                             ?? await db.AccountingSettings.FirstOrDefaultAsync();
                    if (st == null)
                    {
                        st = new AccountingSetting();
                        db.AccountingSettings.Add(st);
                    }
                    st.CashAccountId = CashAccount?.Id;
                    st.BankAccountId = BankAccount?.Id;
                    st.CustomersAccountId = CustomersAccount?.Id;
                    st.SuppliersAccountId = SuppliersAccount?.Id;
                    st.SalesAccountId = SalesAccount?.Id;
                    st.SalesReturnAccountId = SalesReturnsAccount?.Id;
                    st.InventoryAccountId = InventoryAccount?.Id;
                    st.CostOfGoodsSoldAccountId = CogsAccount?.Id;
                    if (VatAccount != null) st.OutputTaxAccountId = VatAccount.Id;
                    st.SalesDiscountAccountId = AllowedDiscountAccount?.Id;
                    st.PurchaseDiscountAccountId = EarnedDiscountAccount?.Id;
                    await db.SaveChangesAsync();
                }

                // 3) حفظ روابط الحسابات الإضافية
                var extraLinks = new Dictionary<string, string>
                {
                    [nameof(PurchasesAccount)] = (PurchasesAccount?.Id ?? 0).ToString(),
                    [nameof(PurchaseReturnsAccount)] = (PurchaseReturnsAccount?.Id ?? 0).ToString(),
                    [nameof(CurrencyDiffAccount)] = (CurrencyDiffAccount?.Id ?? 0).ToString(),
                    [nameof(ProfitLossAccount)] = (ProfitLossAccount?.Id ?? 0).ToString()
                };
                await _settings.SaveGroupAsync(ExtraLinksGroup, extraLinks);

                await _audit.LogAsync(AuditAction.Update, Screen, nameof(AccountingSetting), "1", null, JsonSerializer.Serialize(policies), "تحديث إعدادات وسياسات الحسابات");
                DataChangeHub.Publish(nameof(AccountingSetting));
                _msg.Show("تم حفظ إعدادات الحسابات وربط الحسابات الافتراضية بنجاح.", Title, MessageType.Success);
            }
            catch (ValidationException ex) { _msg.Show(ex.Message, Title, MessageType.Warning); }
            catch (Exception ex) { _msg.Show("تعذر حفظ إعدادات الحسابات.", Title, MessageType.Error, details: ex.GetBaseException().Message); }
        }

        private async Task<bool> ApplyAsync(FiscalPeriodRow row, bool closed)
        {
            try { await _svc.SetPeriodClosedAsync(row.Id, closed); return true; }
            catch (ValidationException ex) { _msg.Show(ex.Message, "الفترات المالية", MessageType.Warning); return false; }
            catch (Exception ex) { _msg.Show("تعذر تنفيذ العملية.", "الفترات المالية", MessageType.Error, details: ex.GetBaseException().Message); return false; }
        }

        private async Task GenerateAsync()
        {
            if (!FiscalYearStart.HasValue) { _msg.Show("اختر تاريخ بداية السنة.", "الفترات المالية", MessageType.Warning); return; }
            int year = FiscalYearStart.Value.Year;
            try
            {
                bool created = await _svc.CreateYearAsync(year);
                _msg.Show(created ? $"تم إنشاء فترات سنة {year} (12 شهراً)." : $"فترات سنة {year} موجودة مسبقاً.", "الفترات المالية", created ? MessageType.Success : MessageType.Information);
                await LoadAsync();
            }
            catch (ValidationException ex) { _msg.Show(ex.Message, "الفترات المالية", MessageType.Warning); }
            catch (Exception ex) { _msg.Show("تعذر إنشاء الفترات.", "الفترات المالية", MessageType.Error, details: ex.GetBaseException().Message); }
        }
    }
}
