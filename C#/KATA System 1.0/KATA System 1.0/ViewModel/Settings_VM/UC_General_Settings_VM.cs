using System.Collections.ObjectModel;
using System.Printing;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Settings_VM
{
    public class CurrencyItem
    {
        public int Id { get; init; }
        public string DisplayName { get; init; } = string.Empty;
    }

    /// <summary>صف في جدول الترقيم. StartNumber = أول رقم سيُصدر (آخر رقم مستخدم + 1).</summary>
    public partial class NumberingRuleRow : ObservableObject
    {
        public int Id { get; init; }
        public DocumentType Type { get; init; }
        public string DocumentType => Names.TryGetValue(Type, out var n) ? n : Type.ToString();
        [ObservableProperty] private string _prefix = string.Empty;
        [ObservableProperty] private long _startNumber = 1;
        [ObservableProperty] private int _digitsCount = 6;
        public long OriginalLastNumber { get; init; }
        public int Year => DateTime.Now.Year;

        private static readonly Dictionary<DocumentType, string> Names = new()
        {
            [Core.Models.DocumentType.Manual] = "يدوي",
            [Core.Models.DocumentType.PurchaseInvoice] = "فاتورة مشتريات",
            [Core.Models.DocumentType.PurchaseReturn] = "مرتجع مشتريات",
            [Core.Models.DocumentType.SalesInvoice] = "فاتورة مبيعات",
            [Core.Models.DocumentType.SalesReturn] = "مرتجع مبيعات",
            [Core.Models.DocumentType.ReceiptVoucher] = "سند قبض",
            [Core.Models.DocumentType.PaymentVoucher] = "سند صرف",
            [Core.Models.DocumentType.StockTransfer] = "تحويل مخزني",
            [Core.Models.DocumentType.InventoryCount] = "جرد",
            [Core.Models.DocumentType.JournalEntry] = "قيد يومية",
        };
    }

    public partial class UC_General_Settings_VM : ObservableObject
    {
        private readonly ISettingsService _settings;
        private readonly IMessageService _msg;
        private CompanySetting _company = new();
        private int _savedFontSize = ThemeManager.DefaultFontSize;
        private bool _savedCompactSidebar;
        private bool _savedShowDecimalPlaces;
        private bool _suppressCompactSidebarPreview;

        public UC_General_Settings_VM(ISettingsService settings, IMessageService msg)
        {
            _settings = settings;
            _msg = msg;
            DateFormats = new() { "yyyy-MM-dd", "dd/MM/yyyy", "MM/dd/yyyy", "dd-MM-yyyy" };
            PaperSizes = new() { "A4", "A5", "A3", "Letter", "80mm", "58mm" };
            FontSizes = new() { 12, 13, 14, 15, 16, 18 };
            InstalledPrinters = LoadPrinters();

            SaveSettingsCommand = new AsyncRelayCommand(SaveAsync);
            ResetDefaultCommand = new AsyncRelayCommand(ResetAsync);
            BrowseLogoCommand = new RelayCommand(BrowseLogo);
            SetLightThemeCommand = new RelayCommand(() => ThemeManager.ApplyTheme(false));
            SetDarkThemeCommand = new RelayCommand(() => ThemeManager.ApplyTheme(true));
            _ = LoadAsync();
        }

        // ===== القوائم =====
        public ObservableCollection<string> DateFormats { get; }
        public ObservableCollection<string> PaperSizes { get; }
        public ObservableCollection<int> FontSizes { get; }
        public ObservableCollection<string> InstalledPrinters { get; }
        public ObservableCollection<CurrencyItem> Currencies { get; } = new();
        public ObservableCollection<NumberingRuleRow> NumberingRules { get; } = new();

        // ===== المنشأة =====
        [ObservableProperty] private string _companyName = string.Empty;
        [ObservableProperty] private string? _tradeName;
        [ObservableProperty] private string? _address;
        [ObservableProperty] private string? _phone;
        [ObservableProperty] private string? _mobile;
        [ObservableProperty] private string? _email;
        [ObservableProperty] private string? _taxNumber;
        [ObservableProperty] private CurrencyItem? _defaultCurrency;
        [ObservableProperty] private string? _logoPath;

        // ===== السياسات =====
        [ObservableProperty] private bool _allowEditAfterSave;
        [ObservableProperty] private bool _allowDeleteUnposted;
        [ObservableProperty] private bool _confirmBeforeDelete;
        [ObservableProperty] private bool _enableAuditLog;
        [ObservableProperty] private bool _allowBackdatedEntries;
        [ObservableProperty] private bool _preventDuplicateNumbers;

        // ===== التاريخ والوقت =====
        [ObservableProperty] private string? _selectedDateFormat;
        [ObservableProperty] [NotifyPropertyChangedFor(nameof(Is24HourFormat))] private bool _is12HourFormat;
        public bool Is24HourFormat
        {
            get => !Is12HourFormat;
            set { if (value == Is12HourFormat) Is12HourFormat = !value; }
        }

        // ===== الطباعة =====
        [ObservableProperty] private string? _defaultPrinter;
        [ObservableProperty] private string? _defaultPaperSize;
        [ObservableProperty] private bool _showCompanyHeaderOnPrint;
        [ObservableProperty] private bool _showLogoOnPrint;
        [ObservableProperty] private bool _previewBeforePrint;

        // ===== الترقيم =====
        [ObservableProperty] private bool _enableAutoNumbering;
        [ObservableProperty] private bool _includeFiscalYear;
        [ObservableProperty] private bool _resetNumberingYearly;

        // ===== الإشعارات (تُحفظ في AppSettings) =====
        [ObservableProperty] private bool _notifyLowStock;
        [ObservableProperty] private bool _notifyOutOfStock;
        [ObservableProperty] private bool _notifyExpiringItems;
        [ObservableProperty] private bool _notifyUnpostedDocs;
        [ObservableProperty] private bool _notifyFiscalYearEnd;
        [ObservableProperty] private bool _notifyUnbalancedJournals;
        [ObservableProperty] private bool _notifyFailedLogins;
        [ObservableProperty] private bool _notifyPermissionChanges;
        [ObservableProperty] private bool _notifyBackupFailure;

        // ===== المظهر =====
        [ObservableProperty] private int _selectedFontSize = ThemeManager.DefaultFontSize;
        [ObservableProperty] private bool _compactSidebar;
        [ObservableProperty] private bool _showDecimalPlaces;

        partial void OnSelectedFontSizeChanged(int value)
        {
            ThemeManager.ApplyFontSize(value);
        }

        partial void OnCompactSidebarChanged(bool value)
        {
            if (_suppressCompactSidebarPreview) return;
            ThemeManager.ApplyCompactSidebar(value);
        }

        partial void OnShowDecimalPlacesChanged(bool value)
        {
            if (_suppressCompactSidebarPreview) return;
            AmountFormat.ShowDecimals = value;
        }

        [ObservableProperty] private int _selectedTabIndex;
        [ObservableProperty] private bool _isBusy;

        public IAsyncRelayCommand SaveSettingsCommand { get; }
        public IAsyncRelayCommand ResetDefaultCommand { get; }
        public IRelayCommand BrowseLogoCommand { get; }
        public IRelayCommand SetLightThemeCommand { get; }
        public IRelayCommand SetDarkThemeCommand { get; }

        private static ObservableCollection<string> LoadPrinters()
        {
            var list = new ObservableCollection<string>();
            try
            {
                using var server = new LocalPrintServer();
                foreach (var q in server.GetPrintQueues()) list.Add(q.Name);
            }
            catch { /* لا توجد طابعات أو الخدمة متوقفة: تبقى القائمة فارغة */ }
            return list;
        }

        private static bool B(Dictionary<string, string> d, string key, bool def)
            => d.TryGetValue(key, out var v) && bool.TryParse(v, out var b) ? b : def;

        private async Task LoadAsync()
        {
            try
            {
                IsBusy = true;
                _company = await _settings.GetCompanyAsync();
                var currencies = await _settings.GetActiveCurrenciesAsync();
                Currencies.Clear();
                foreach (var c in currencies)
                    Currencies.Add(new CurrencyItem { Id = c.Id, DisplayName = $"{c.Name} ({c.Code})" });

                CompanyName = _company.CompanyName; TradeName = _company.TradeName; Address = _company.Address;
                Phone = _company.Phone; Mobile = _company.Mobile; Email = _company.Email; TaxNumber = _company.TaxNumber;
                DefaultCurrency = Currencies.FirstOrDefault(x => x.Id == _company.BaseCurrencyId);
                LogoPath = _company.LogoPath;

                AllowEditAfterSave = _company.AllowEditAfterSave; AllowDeleteUnposted = _company.AllowDeleteUnposted;
                ConfirmBeforeDelete = _company.ConfirmBeforeDelete; EnableAuditLog = _company.EnableAuditLog;
                AllowBackdatedEntries = _company.AllowBackDatedEntries; PreventDuplicateNumbers = _company.PreventDuplicateNumbers;
                EnableAutoNumbering = _company.AutoNumbering;

                if (!DateFormats.Contains(_company.DateFormat)) DateFormats.Add(_company.DateFormat);
                SelectedDateFormat = _company.DateFormat;
                Is12HourFormat = !_company.Use24HourClock;

                if (!string.IsNullOrEmpty(_company.DefaultPrinter) && !InstalledPrinters.Contains(_company.DefaultPrinter))
                    InstalledPrinters.Add(_company.DefaultPrinter);
                DefaultPrinter = _company.DefaultPrinter;
                if (!PaperSizes.Contains(_company.PaperSize)) PaperSizes.Add(_company.PaperSize);
                DefaultPaperSize = _company.PaperSize;
                ShowCompanyHeaderOnPrint = _company.ShowCompanyInHeader; ShowLogoOnPrint = _company.ShowLogo;
                PreviewBeforePrint = _company.PreviewBeforePrint;

                var g = await _settings.GetGroupAsync(GeneralSettingKeys.Group);
                NotifyLowStock = B(g, GeneralSettingKeys.NotifyLowStock, true);
                NotifyOutOfStock = B(g, GeneralSettingKeys.NotifyOutOfStock, true);
                NotifyExpiringItems = B(g, GeneralSettingKeys.NotifyExpiringItems, true);
                NotifyUnpostedDocs = B(g, GeneralSettingKeys.NotifyUnpostedDocs, false);
                NotifyFiscalYearEnd = B(g, GeneralSettingKeys.NotifyFiscalYearEnd, true);
                NotifyUnbalancedJournals = B(g, GeneralSettingKeys.NotifyUnbalancedJournals, true);
                NotifyFailedLogins = B(g, GeneralSettingKeys.NotifyFailedLogins, true);
                NotifyPermissionChanges = B(g, GeneralSettingKeys.NotifyPermissionChanges, true);
                NotifyBackupFailure = B(g, GeneralSettingKeys.NotifyBackupFailure, true);
                IncludeFiscalYear = B(g, GeneralSettingKeys.IncludeFiscalYear, false);
                ResetNumberingYearly = B(g, GeneralSettingKeys.ResetNumberingYearly, false);

                _savedCompactSidebar = B(g, GeneralSettingKeys.CompactSidebar, false);
                _savedShowDecimalPlaces = B(g, GeneralSettingKeys.ShowDecimalPlaces, false);
                _savedFontSize = g.TryGetValue(GeneralSettingKeys.FontSize, out var fs) && int.TryParse(fs, out var f)
                    ? ThemeManager.ClampFontSize(f)
                    : ThemeManager.DefaultFontSize;
                if (!FontSizes.Contains(_savedFontSize)) FontSizes.Add(_savedFontSize);

                _suppressCompactSidebarPreview = true;
                try
                {
                    CompactSidebar = _savedCompactSidebar;
                    ShowDecimalPlaces = _savedShowDecimalPlaces;
                }
                finally
                {
                    _suppressCompactSidebarPreview = false;
                }

                SelectedFontSize = _savedFontSize;
                ThemeManager.ApplyFontSize(_savedFontSize);
                AmountFormat.ShowDecimals = _savedShowDecimalPlaces;

                NumberingRules.Clear();
                foreach (var s in await _settings.GetSequencesAsync())
                    NumberingRules.Add(new NumberingRuleRow
                    {
                        Id = s.Id, Type = s.DocumentType, Prefix = s.Prefix, DigitsCount = s.Padding,
                        StartNumber = s.LastNumber + 1, OriginalLastNumber = s.LastNumber
                    });
            }
            catch (Exception ex)
            {
                _msg.Show("تعذر تحميل الإعدادات. تأكد أن قاعدة البيانات تعمل وأن الترحيلات مطبقة.", "الإعدادات العامة", MessageType.Error, details: ex.Message);
            }
            finally { IsBusy = false; }
        }

        private async Task SaveAsync()
        {
            try
            {
                IsBusy = true;
                if (DefaultCurrency == null) throw new ValidationException("اختر العملة الأساسية.");

                _company.CompanyName = (CompanyName ?? string.Empty).Trim();
                _company.TradeName = TradeName; _company.Address = Address; _company.Phone = Phone; _company.Mobile = Mobile;
                _company.Email = string.IsNullOrWhiteSpace(Email) ? null : Email.Trim();
                _company.TaxNumber = TaxNumber; _company.BaseCurrencyId = DefaultCurrency.Id; _company.LogoPath = LogoPath;
                _company.AllowEditAfterSave = AllowEditAfterSave; _company.AllowDeleteUnposted = AllowDeleteUnposted;
                _company.ConfirmBeforeDelete = ConfirmBeforeDelete; _company.EnableAuditLog = EnableAuditLog;
                _company.AllowBackDatedEntries = AllowBackdatedEntries; _company.PreventDuplicateNumbers = PreventDuplicateNumbers;
                _company.AutoNumbering = EnableAutoNumbering;
                _company.DateFormat = SelectedDateFormat ?? "yyyy-MM-dd";
                _company.Use24HourClock = !Is12HourFormat;
                _company.DefaultPrinter = DefaultPrinter; _company.PaperSize = DefaultPaperSize ?? "A4";
                _company.ShowCompanyInHeader = ShowCompanyHeaderOnPrint; _company.ShowLogo = ShowLogoOnPrint;
                _company.PreviewBeforePrint = PreviewBeforePrint;
                _company.IsDarkMode = ThemeManager.IsDarkMode;

                var rules = NumberingRules.Select(r => new NumberSequence
                {
                    Id = r.Id, DocumentType = r.Type, Prefix = (r.Prefix ?? string.Empty).Trim(),
                    Padding = r.DigitsCount, LastNumber = r.StartNumber - 1
                }).ToList();

                int fontSizeToSave = ThemeManager.ClampFontSize(SelectedFontSize);

                await _settings.SaveCompanyAsync(_company);
                await _settings.SaveSequencesAsync(rules);
                await _settings.SaveGroupAsync(GeneralSettingKeys.Group, new Dictionary<string, string>
                {
                    [GeneralSettingKeys.NotifyLowStock] = NotifyLowStock.ToString(),
                    [GeneralSettingKeys.NotifyOutOfStock] = NotifyOutOfStock.ToString(),
                    [GeneralSettingKeys.NotifyExpiringItems] = NotifyExpiringItems.ToString(),
                    [GeneralSettingKeys.NotifyUnpostedDocs] = NotifyUnpostedDocs.ToString(),
                    [GeneralSettingKeys.NotifyFiscalYearEnd] = NotifyFiscalYearEnd.ToString(),
                    [GeneralSettingKeys.NotifyUnbalancedJournals] = NotifyUnbalancedJournals.ToString(),
                    [GeneralSettingKeys.NotifyFailedLogins] = NotifyFailedLogins.ToString(),
                    [GeneralSettingKeys.NotifyPermissionChanges] = NotifyPermissionChanges.ToString(),
                    [GeneralSettingKeys.NotifyBackupFailure] = NotifyBackupFailure.ToString(),
                    [GeneralSettingKeys.IncludeFiscalYear] = IncludeFiscalYear.ToString(),
                    [GeneralSettingKeys.ResetNumberingYearly] = ResetNumberingYearly.ToString(),
                    [GeneralSettingKeys.FontSize] = fontSizeToSave.ToString(),
                    [GeneralSettingKeys.CompactSidebar] = CompactSidebar.ToString(),
                    [GeneralSettingKeys.ShowDecimalPlaces] = ShowDecimalPlaces.ToString(),
                });

                _savedFontSize = fontSizeToSave;
                _savedCompactSidebar = CompactSidebar;
                _savedShowDecimalPlaces = ShowDecimalPlaces;
                ThemeManager.ApplyFontSize(fontSizeToSave);
                ThemeManager.ApplyCompactSidebar(CompactSidebar);
                AmountFormat.ShowDecimals = ShowDecimalPlaces;
                Helpers.AmountDisplay.RefreshOpenWindows();
                DataChangeHub.Publish(null);

                _msg.Show("تم حفظ الإعدادات بنجاح.", "الإعدادات العامة", MessageType.Success);
                await LoadAsync();
            }
            catch (ValidationException vex)
            {
                _msg.Show(vex.Message, "تحقق من البيانات", MessageType.Warning);
            }
            catch (Exception ex)
            {
                _msg.Show("حدث خطأ أثناء الحفظ.", "الإعدادات العامة", MessageType.Error, details: ex.Message);
            }
            finally { IsBusy = false; }
        }

        private async Task ResetAsync()
        {
            var r = _msg.Show("سيتم تجاهل التغييرات غير المحفوظة وإعادة تحميل القيم المحفوظة. هل تريد المتابعة؟",
                "إعادة تعيين", MessageType.Question, MessageBoxButtons.YesNo);
            if (r != DialogResult.Yes) return;
            ThemeManager.ApplyTheme(_company.IsDarkMode);
            ThemeManager.ApplyFontSize(_savedFontSize);
            ThemeManager.ApplyCompactSidebar(_savedCompactSidebar);
            AmountFormat.ShowDecimals = _savedShowDecimalPlaces;
            await LoadAsync();
        }

        private void BrowseLogo()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = "اختر شعار المنشأة",
                Filter = "الصور|*.png;*.jpg;*.jpeg;*.bmp"
            };
            if (dlg.ShowDialog() == true) LogoPath = dlg.FileName;
        }
    }
}
