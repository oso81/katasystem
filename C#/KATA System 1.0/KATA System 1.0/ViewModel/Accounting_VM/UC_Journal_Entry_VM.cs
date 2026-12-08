using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Helpers;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Accounting_VM
{
    /// <summary>سطر قيد يومي. المحلي والأجنبي يتزامنان: للعملة الأساسية الأجنبي = المحلي، وللأجنبية المحلي = الأجنبي × السعر.</summary>
    public partial class JournalRow : ObservableObject
    {
        private bool _sync;
        public JournalLookups? Lookups { get; set; }
        public int AccountId { get; private set; }
        public int CurrencyId { get; private set; }
        public decimal Rate { get; private set; } = 1m;
        public bool IsBase { get; private set; } = true;
        public event Action? Changed;

        [ObservableProperty] private bool _isSelected;
        [ObservableProperty] private string _accountCode = string.Empty;
        [ObservableProperty] private string _accountName = string.Empty;
        [ObservableProperty] private string _currencyCode = string.Empty;
        [ObservableProperty] private string _lineDescription = string.Empty;
        [ObservableProperty] private decimal _localDebit;
        [ObservableProperty] private decimal _foreignDebit;
        [ObservableProperty] private decimal _localCredit;
        [ObservableProperty] private decimal _foreignCredit;
        [ObservableProperty] private string _customerCode = string.Empty;
        [ObservableProperty] private string _supplierCode = string.Empty;

        public int? CustomerId => int.TryParse(CustomerCode?.Trim(), out var v) ? v : null;
        public int? SupplierId => int.TryParse(SupplierCode?.Trim(), out var v) ? v : null;

        partial void OnAccountCodeChanged(string value)
        {
            var a = Lookups?.Accounts.FirstOrDefault(x => x.Code == (value ?? string.Empty).Trim());
            AccountId = a?.Id ?? 0; AccountName = a?.Name ?? string.Empty;
            if (a != null) ApplyCurrency(Lookups!.Currencies.FirstOrDefault(c => c.Id == a.CurrencyId) ?? Lookups.Currencies.FirstOrDefault(c => c.IsBase));
            Changed?.Invoke();
        }
        partial void OnCurrencyCodeChanged(string value)
        {
            var c = Lookups?.Currencies.FirstOrDefault(x => string.Equals(x.Code, (value ?? string.Empty).Trim(), StringComparison.OrdinalIgnoreCase));
            if (c != null && c.Id != CurrencyId) ApplyCurrency(c);
        }
        public void ApplyCurrency(Currency? c)
        {
            if (c == null) return;
            CurrencyId = c.Id; IsBase = c.IsBase; Rate = c.IsBase ? 1m : c.ExchangeRate;
            if (CurrencyCode != c.Code) { _sync = true; CurrencyCode = c.Code; _sync = false; }
            SyncFromForeign(true); SyncFromForeign(false);
        }
        public void SetRate(decimal r) { Rate = r; }

        private void SyncFromForeign(bool debit)
        {
            _sync = true;
            if (debit) LocalDebit = IsBase ? ForeignDebit : MoneyMath.ToLocal(ForeignDebit, Rate);
            else LocalCredit = IsBase ? ForeignCredit : MoneyMath.ToLocal(ForeignCredit, Rate);
            _sync = false;
        }
        partial void OnLocalDebitChanged(decimal value)
        {
            if (_sync) return;
            _sync = true;
            ForeignDebit = IsBase || Rate == 0 ? value : MoneyMath.RoundAmount(value / Rate);
            if (value > 0) { LocalCredit = 0; ForeignCredit = 0; }
            _sync = false; Changed?.Invoke();
        }
        partial void OnLocalCreditChanged(decimal value)
        {
            if (_sync) return;
            _sync = true;
            ForeignCredit = IsBase || Rate == 0 ? value : MoneyMath.RoundAmount(value / Rate);
            if (value > 0) { LocalDebit = 0; ForeignDebit = 0; }
            _sync = false; Changed?.Invoke();
        }
        partial void OnForeignDebitChanged(decimal value)
        {
            if (_sync) return;
            SyncFromForeign(true);
            if (value > 0) { _sync = true; LocalCredit = 0; ForeignCredit = 0; _sync = false; }
            Changed?.Invoke();
        }
        partial void OnForeignCreditChanged(decimal value)
        {
            if (_sync) return;
            SyncFromForeign(false);
            if (value > 0) { _sync = true; LocalDebit = 0; ForeignDebit = 0; _sync = false; }
            Changed?.Invoke();
        }
    }

    public partial class UC_Journal_Entry_VM : ObservableObject
    {
        private const string Title = "القيد اليومي";
        private readonly IJournalService _svc;
        private readonly IMessageService _msg;
        private JournalLookups _lookups = new();
        private List<int> _ids = new();
        private int _currentId;
        private byte[]? _rowVersion;

        public UC_Journal_Entry_VM(IJournalService svc, IMessageService msg)
        {
            _svc = svc; _msg = msg;
            SaveCommand = new AsyncRelayCommand(() => SaveAsync(false));
            PostEntryCommand = new AsyncRelayCommand(() => SaveAsync(true));
            NewCommand = new AsyncRelayCommand(NewCoreAsync);
            DeleteCommand = new AsyncRelayCommand(DeleteAsync);
            FirstCommand = new AsyncRelayCommand(() => GoAsync(0, true));
            LastCommand = new AsyncRelayCommand(() => GoAsync(int.MaxValue, true));
            NextCommand = new AsyncRelayCommand(() => GoAsync(1, false));
            PreviousCommand = new AsyncRelayCommand(() => GoAsync(-1, false));
            SearchCommand = new AsyncRelayCommand(SearchAsync);
            PrintCommand = new AsyncRelayCommand(PrintA4Async);
            ExportCommand = new AsyncRelayCommand(ExportPdfAsync);
            ListCommand = new AsyncRelayCommand(ExportExcelAsync);
            PreviewJournalCommand = new RelayCommand(Preview);
            LoadFromRecurringCommand = new AsyncRelayCommand(LoadFromRecurringAsync);
            JournalLines.CollectionChanged += (_, e) =>
            {
                if (e.NewItems != null) foreach (JournalRow r in e.NewItems) { r.Lookups = _lookups; r.Changed += Recalc; }
                if (e.OldItems != null) foreach (JournalRow r in e.OldItems) r.Changed -= Recalc;
                Recalc();
            };
            _ = InitAsync();
            LiveData.Register(this, static vm => _ = vm.ReloadLookupsAsync());
        }

        public IAsyncRelayCommand SaveCommand { get; }
        public IAsyncRelayCommand PostEntryCommand { get; }
        public IAsyncRelayCommand NewCommand { get; }
        public IAsyncRelayCommand DeleteCommand { get; }
        public IAsyncRelayCommand FirstCommand { get; }
        public IAsyncRelayCommand LastCommand { get; }
        public IAsyncRelayCommand NextCommand { get; }
        public IAsyncRelayCommand PreviousCommand { get; }
        public IAsyncRelayCommand SearchCommand { get; }
        public IAsyncRelayCommand PrintCommand { get; }
        public IAsyncRelayCommand ExportCommand { get; }
        public IAsyncRelayCommand ListCommand { get; }
        public IRelayCommand PreviewJournalCommand { get; }
        public IAsyncRelayCommand LoadFromRecurringCommand { get; }

        public ObservableCollection<JournalRow> JournalLines { get; } = new();
        public ObservableCollection<string> DocumentTypes { get; } = new(new[] { "قيد يومي" });
        public ObservableCollection<KeyValuePair<int, string>> RecurringTemplates { get; } = new();
        public ObservableCollection<string> PrintTemplates { get; } = new();
        [ObservableProperty] private string _selectedDocumentType = "قيد يومي";
        [ObservableProperty] private KeyValuePair<int, string>? _selectedRecurringTemplate;
        [ObservableProperty] private string? _selectedPrintTemplate;
        [ObservableProperty] private JournalRow? _selectedJournalLine;
        [ObservableProperty] private DateTime? _entryDate = DateTime.Today;
        [ObservableProperty] private string _entryNumber = string.Empty;
        [ObservableProperty] private string _referenceNumber = string.Empty;
        [ObservableProperty] private string _description = string.Empty;
        [ObservableProperty] private string _notes = string.Empty;
        [ObservableProperty] private string _searchText = string.Empty;
        [ObservableProperty] private bool _isRecurring;
        [ObservableProperty] private bool _showAffectedParentAccounts;
        [ObservableProperty] private decimal _totalDebit;
        [ObservableProperty] private decimal _totalCredit;
        [ObservableProperty] private decimal _balanceDifference;
        [ObservableProperty] private bool _isBalanced;
        private bool _isPosted;
        /// <summary>للعرض فقط: الترحيل يتم بزر «اعتماد وترحيل» وليس بهذا المربع</summary>
        public bool IsPosted { get => _isPosted; set { OnPropertyChanged(); } }

        private void Recalc()
        {
            TotalDebit = MoneyMath.RoundAmount(JournalLines.Sum(l => l.LocalDebit));
            TotalCredit = MoneyMath.RoundAmount(JournalLines.Sum(l => l.LocalCredit));
            BalanceDifference = MoneyMath.RoundAmount(TotalDebit - TotalCredit);
            IsBalanced = TotalDebit > 0 && BalanceDifference == 0;
        }

        private async Task<CompanySetting?> GetCompanySafeAsync()
        {
            if (App.Services?.GetService(typeof(ISettingsService)) is ISettingsService st)
                try { return await st.GetCompanyAsync(); } catch { }
            return null;
        }

        private List<PrintableJournalLine> BuildJournalPrintLines() => JournalLines
            .Where(l => !string.IsNullOrWhiteSpace(l.AccountCode) || l.LocalDebit > 0 || l.LocalCredit > 0)
            .Select(l => new PrintableJournalLine
            {
                AccountNumber = l.AccountCode, AccountName = l.AccountName,
                Debit = l.LocalDebit, Credit = l.LocalCredit, Description = l.LineDescription
            }).ToList();

        private async Task PrintA4Async()
        {
            try
            {
                var lines = BuildJournalPrintLines();
                if (lines.Count == 0) { _msg.Show("لا توجد سطور في القيد للطباعة.", Title, MessageType.Information); return; }
                var comp = await GetCompanySafeAsync();
                DocumentPrinter.PrintJournalA4(
                    comp, EntryNumber, EntryDate ?? DateTime.Today, ReferenceNumber,
                    Description, IsPosted ? "مرحل" : "غير مرحل (مسودة)", lines, TotalDebit, TotalCredit);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ExportPdfAsync()
        {
            try
            {
                var lines = BuildJournalPrintLines();
                if (lines.Count == 0) { _msg.Show("لا توجد سطور في القيد للتصدير.", Title, MessageType.Information); return; }
                var comp = await GetCompanySafeAsync();
                var path = DocumentPrinter.ExportJournalPdf(
                    comp, EntryNumber, EntryDate ?? DateTime.Today, ReferenceNumber,
                    Description, IsPosted ? "مرحل" : "غير مرحل (مسودة)", lines, TotalDebit, TotalCredit);
                if (path != null) _msg.Show($"تم تصدير القيد إلى PDF بنجاح:\n{path}", Title, MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ExportExcelAsync()
        {
            try
            {
                var lines = BuildJournalPrintLines();
                if (lines.Count == 0) { _msg.Show("لا توجد سطور في القيد للتصدير.", Title, MessageType.Information); return; }
                var comp = await GetCompanySafeAsync();
                var path = DocumentPrinter.ExportJournalExcel(
                    comp, EntryNumber, EntryDate ?? DateTime.Today, ReferenceNumber,
                    Description, IsPosted ? "مرحل" : "غير مرحل (مسودة)", lines, TotalDebit, TotalCredit);
                if (path != null) _msg.Show($"تم تصدير القيد إلى Excel بنجاح:\n{path}", Title, MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private void Fail(Exception ex)
        {
            if (ex is ValidationException) _msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning);
            else _msg.Show("حدث خطأ غير متوقع.", Title, MessageType.Error, details: ex.GetBaseException().Message);
        }

        private async Task InitAsync()
        {
            try { await ReloadLookupsAsync(); _ids = await _svc.GetIdsAsync(); await NewCoreAsync(); }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ReloadLookupsAsync()
        {
            try
            {
                _lookups = await _svc.GetLookupsAsync();
                foreach (var r in JournalLines) r.Lookups = _lookups;
                await LoadRecurringTemplatesAsync();
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task LoadRecurringTemplatesAsync()
        {
            try
            {
                var list = await _svc.ListAsync(DocumentType.Manual, null, null, null);
                var recurring = new List<KeyValuePair<int, string>>();
                foreach (var row in list.Take(100))
                {
                    var j = await _svc.GetAsync(row.Id);
                    if (j != null && j.IsRecurring)
                        recurring.Add(new KeyValuePair<int, string>(j.Id, $"{j.DocumentNumber} — {j.Description}"));
                }
                RecurringTemplates.Clear();
                foreach (var item in recurring) RecurringTemplates.Add(item);
                if (SelectedRecurringTemplate == null && RecurringTemplates.Count > 0)
                    SelectedRecurringTemplate = RecurringTemplates[0];
            }
            catch { }
        }

        private async Task LoadFromRecurringAsync()
        {
            try
            {
                if (SelectedRecurringTemplate == null || SelectedRecurringTemplate.Value.Key == 0)
                {
                    _msg.Show("لا يوجد قالب قيد دوري محدد. احفظ قيداً مع تفعيل خيار «قيد دوري» أولاً ليظهر في القائمة.", Title, MessageType.Information);
                    return;
                }
                var tpl = await _svc.GetAsync(SelectedRecurringTemplate.Value.Key);
                if (tpl == null) { _msg.Show("تعذر العثور على القيد الدوري المختار.", Title, MessageType.Warning); return; }

                await NewCoreAsync();
                ReferenceNumber = tpl.ReferenceNumber ?? string.Empty;
                Description = tpl.Description ?? string.Empty;
                Notes = tpl.Notes ?? string.Empty;
                IsRecurring = false;
                JournalLines.Clear();
                foreach (var l in tpl.Lines.OrderBy(x => x.Id))
                {
                    var r = new JournalRow { Lookups = _lookups };
                    r.AccountCode = l.Account.AccountNumber;
                    r.ApplyCurrency(_lookups.Currencies.FirstOrDefault(c => c.Id == l.CurrencyId) ?? l.Currency);
                    r.SetRate(l.ExchangeRate);
                    r.LineDescription = l.Description ?? string.Empty;
                    r.ForeignDebit = l.DebitForeign; r.ForeignCredit = l.CreditForeign;
                    r.LocalDebit = l.DebitLocal; r.LocalCredit = l.CreditLocal;
                    r.CustomerCode = l.CustomerId?.ToString() ?? string.Empty; r.SupplierCode = l.SupplierId?.ToString() ?? string.Empty;
                    JournalLines.Add(r);
                }
                Recalc();
                _msg.Show($"تم تحميل سطور القيد الدوري «{tpl.DocumentNumber}» كمسودة جديدة جاهزة للحفظ والترحيل.", Title, MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private bool GuardEditable()
        {
            if (!_isPosted) return true;
            _msg.Show("القيد مرحّل ولا يمكن تعديله.", Title, MessageType.Warning);
            return false;
        }

        private async Task NewCoreAsync()
        {
            try
            {
                _currentId = 0; _rowVersion = null; _isPosted = false; OnPropertyChanged(nameof(IsPosted));
                JournalLines.Clear(); EntryDate = DateTime.Today; ReferenceNumber = string.Empty; Description = string.Empty; Notes = string.Empty; IsRecurring = false;
                EntryNumber = await _svc.PeekNumberAsync();
            }
            catch (Exception ex) { Fail(ex); }
        }

        private JournalDto BuildDto()
        {
            var dto = new JournalDto
            {
                Id = _currentId, RowVersion = _rowVersion, Date = (EntryDate ?? DateTime.Today).Date, ReferenceNumber = ReferenceNumber,
                Description = Description, Notes = Notes, IsRecurring = IsRecurring
            };
            foreach (var r in JournalLines.Where(r => r.AccountCode.Trim().Length > 0 || r.LocalDebit != 0 || r.LocalCredit != 0))
            {
                if (r.AccountId == 0) throw new ValidationException($"رقم الحساب «{r.AccountCode}» غير موجود أو غير فرعي.");
                if (r.CurrencyId == 0) throw new ValidationException($"حدد عملة الحساب {r.AccountCode}.");
                dto.Lines.Add(new JournalLineDto
                {
                    AccountId = r.AccountId, CurrencyId = r.CurrencyId, ExchangeRate = r.Rate, Debit = r.ForeignDebit, Credit = r.ForeignCredit,
                    Description = r.LineDescription, CustomerId = r.CustomerId, SupplierId = r.SupplierId
                });
            }
            return dto;
        }

        private async Task SaveAsync(bool post)
        {
            if (!GuardEditable()) return;
            try
            {
                var dto = BuildDto();
                if (post)
                {
                    var ask = _msg.Show($"سيتم ترحيل القيد بمجموع {TotalDebit:N3}، ولا يمكن تعديله بعد ذلك. متابعة؟", "تأكيد الترحيل", MessageType.Question, MessageBoxButtons.YesNo);
                    if (ask != DialogResult.Yes) return;
                }
                var res = await _svc.SaveAsync(dto, post);
                _ids = await _svc.GetIdsAsync();
                var j = await _svc.GetAsync(res.Id);
                if (j != null) Load(j);
                _msg.Show(post ? $"تم ترحيل القيد {res.DocumentNumber}." : $"تم حفظ المسودة {res.DocumentNumber}.", Title, MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private void Load(JournalEntry j)
        {
            _currentId = j.Id; _rowVersion = j.RowVersion; _isPosted = j.IsPosted; OnPropertyChanged(nameof(IsPosted));
            EntryNumber = j.DocumentNumber; EntryDate = j.EntryDate; ReferenceNumber = j.ReferenceNumber ?? string.Empty;
            Description = j.Description ?? string.Empty; Notes = j.Notes ?? string.Empty; IsRecurring = j.IsRecurring;
            JournalLines.Clear();
            foreach (var l in j.Lines.OrderBy(x => x.Id))
            {
                var r = new JournalRow { Lookups = _lookups };
                r.AccountCode = l.Account.AccountNumber;
                r.ApplyCurrency(_lookups.Currencies.FirstOrDefault(c => c.Id == l.CurrencyId) ?? l.Currency);
                r.SetRate(l.ExchangeRate);
                r.LineDescription = l.Description ?? string.Empty;
                r.ForeignDebit = l.DebitForeign; r.ForeignCredit = l.CreditForeign;
                r.LocalDebit = l.DebitLocal; r.LocalCredit = l.CreditLocal;
                r.CustomerCode = l.CustomerId?.ToString() ?? string.Empty; r.SupplierCode = l.SupplierId?.ToString() ?? string.Empty;
                JournalLines.Add(r);
            }
            Recalc();
        }

        private async Task DeleteAsync()
        {
            try
            {
                if (_currentId == 0) { _msg.Show("لا يوجد قيد محفوظ لحذفه.", Title, MessageType.Warning); return; }
                if (_isPosted) { _msg.Show("لا يحذف قيد مرحّل.", Title, MessageType.Warning); return; }
                var ask = _msg.Show($"حذف المسودة {EntryNumber}؟", "تأكيد الحذف", MessageType.Question, MessageBoxButtons.YesNo);
                if (ask != DialogResult.Yes) return;
                await _svc.DeleteDraftAsync(_currentId);
                _ids = await _svc.GetIdsAsync();
                await NewCoreAsync();
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task GoAsync(int step, bool absolute)
        {
            try
            {
                _ids = await _svc.GetIdsAsync();
                if (_ids.Count == 0) { _msg.Show("لا توجد قيود يدوية محفوظة.", Title, MessageType.Information); return; }
                var idx = _currentId == 0 ? (step > 0 ? -1 : _ids.Count) : _ids.IndexOf(_currentId);
                var target = absolute ? (step == 0 ? 0 : _ids.Count - 1) : Math.Clamp(idx + step, 0, _ids.Count - 1);
                var j = await _svc.GetAsync(_ids[target]);
                if (j != null) Load(j);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task SearchAsync()
        {
            try
            {
                var key = (SearchText ?? string.Empty).Trim();
                if (key.Length == 0) return;
                var j = await _svc.FindAsync(key);
                if (j == null) { _msg.Show("لا يوجد قيد بهذا الرقم.", "بحث", MessageType.Information); return; }
                Load(j);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private void Preview()
        {
            var lines = string.Join("\n", JournalLines.Where(l => l.AccountId != 0).Select(l => $"{l.AccountCode} {l.AccountName}: مدين {l.LocalDebit:N3} | دائن {l.LocalCredit:N3}"));
            _msg.Show(lines.Length == 0 ? "لا توجد أسطر." : $"{lines}\nالإجمالي: مدين {TotalDebit:N3} | دائن {TotalCredit:N3} | الفرق {BalanceDifference:N3}", "معاينة القيد", MessageType.Information);
        }
    }
}
