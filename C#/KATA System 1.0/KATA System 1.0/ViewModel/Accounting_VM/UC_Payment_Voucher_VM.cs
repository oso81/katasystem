using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Helpers;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Accounting_VM
{
    /// <summary>فاتورة مفتوحة في شاشة السند، مع المبلغ المخصص عليها</summary>
    public partial class OpenInvoiceRow : ObservableObject
    {
        public int InvoiceId { get; set; }
        public string Number { get; set; } = string.Empty;
        public DateTime Date { get; set; }
        public decimal NetTotal { get; set; }
        public decimal Remaining { get; set; }
        public int CurrencyId { get; set; }
        public decimal ExchangeRate { get; set; } = 1m;
        [ObservableProperty] private decimal _allocated;
        public event Action? Changed;
        partial void OnAllocatedChanged(decimal value) => Changed?.Invoke();
    }

    /// <summary>سند قبض من عميل / سند صرف لمورد: يعرض رصيد الطرف وفواتيره المفتوحة ويخصص المبلغ عليها (الأقدم أولاً تلقائياً أو يدوياً).
    /// المتبقي بلا تخصيص يبقى دفعة على الحساب. المعتمد لا يعدل، ويُعكس بقيد عكسي.</summary>
    public partial class VoucherLineRow : ObservableObject
    {
        public string AccountCode { get; set; } = string.Empty;
        public string AccountName { get; set; } = string.Empty;
        public string CurrencyCode { get; set; } = string.Empty;
        public string LineDescription { get; set; } = string.Empty;
        public decimal LocalAmount { get; set; }
        public string Side { get; set; } = string.Empty;
        public string CustomerCode { get; set; } = string.Empty;
        public string SupplierCode { get; set; } = string.Empty;
        [ObservableProperty] private bool _isSelected;
    }

    public partial class UC_Payment_Voucher_VM : ObservableObject
    {
        private readonly IVoucherService _svc;
        private readonly IPartyLedgerService _ledger;
        private readonly IMessageService _msg;
        private List<int> _ids = new();
        private int _currentId;
        private byte[]? _rowVersion;
        private DocumentStatus _status = DocumentStatus.Draft;
        private bool _loading;
        private bool _overflowWarned;

        public UC_Payment_Voucher_VM(IVoucherService svc, IPartyLedgerService ledger, IMessageService msg)
        {
            _svc = svc; _ledger = ledger; _msg = msg;
            SaveCommand = new AsyncRelayCommand(SaveDraftAsync);
            ApproveVoucherCommand = new AsyncRelayCommand(ApproveAsync);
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
            ViewJournalEntryCommand = new AsyncRelayCommand(() => ViewJournalAsync(false));
            ViewReversalJournalCommand = new AsyncRelayCommand(() => ViewJournalAsync(true));
            ReverseCommand = new AsyncRelayCommand(ReverseAsync);
            AutoAllocateCommand = new RelayCommand(AutoAllocate);
            ClearAllocationCommand = new RelayCommand(() => { foreach (var r in OpenInvoices) r.Allocated = 0; });
            SetReceiptCommand = new AsyncRelayCommand(() => SwitchTypeAsync(true));
            SetPaymentCommand = new AsyncRelayCommand(() => SwitchTypeAsync(false));
            OpenInvoices.CollectionChanged += (_, e) =>
            {
                if (e.NewItems != null) foreach (OpenInvoiceRow r in e.NewItems) r.Changed += RecalcAllocation;
                if (e.OldItems != null) foreach (OpenInvoiceRow r in e.OldItems) r.Changed -= RecalcAllocation;
                RecalcAllocation();
            };
            _ = InitAsync();
            LiveData.Register(this, static vm => _ = vm.RefreshLookupsAsync());
        }

        public IAsyncRelayCommand SaveCommand { get; }
        public IAsyncRelayCommand ApproveVoucherCommand { get; }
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
        public IAsyncRelayCommand ViewJournalEntryCommand { get; }
        public IAsyncRelayCommand ViewReversalJournalCommand { get; }
        public IAsyncRelayCommand ReverseCommand { get; }
        public IRelayCommand AutoAllocateCommand { get; }
        public IRelayCommand ClearAllocationCommand { get; }
        public IAsyncRelayCommand SetReceiptCommand { get; }
        public IAsyncRelayCommand SetPaymentCommand { get; }

        public ObservableCollection<PartyOption> Parties { get; } = new();
        public ObservableCollection<Account> CashBoxes { get; } = new();
        public ObservableCollection<CurrencyOption> Currencies { get; } = new();
        public ObservableCollection<string> PaymentMethods { get; } = new(new[] { "نقدي", "تحويل" });
        public ObservableCollection<OpenInvoiceRow> OpenInvoices { get; } = new();
        public ObservableCollection<VoucherLineRow> VoucherLines { get; } = new();
        public ObservableCollection<string> VoucherTypes { get; } = new(new[] { "سند قبض (من عميل)", "سند صرف (إلى مورد)" });
        private bool _typeSync;
        private string _selectedVoucherType = "سند قبض (من عميل)";
        public string SelectedVoucherType
        {
            get => _selectedVoucherType;
            set
            {
                if (value == null || value == _selectedVoucherType) return;
                _selectedVoucherType = value; OnPropertyChanged();
                if (!_typeSync) { if (value == VoucherTypes[0]) SetReceiptCommand.Execute(null); else SetPaymentCommand.Execute(null); }
            }
        }
        public bool IsCash { get => SelectedPaymentMethod == "نقدي"; set { if (value) SelectedPaymentMethod = "نقدي"; } }
        public bool IsBankTransfer { get => SelectedPaymentMethod == "تحويل"; set { if (value) SelectedPaymentMethod = "تحويل"; } }
        partial void OnSelectedPaymentMethodChanged(string value) { OnPropertyChanged(nameof(IsCash)); OnPropertyChanged(nameof(IsBankTransfer)); }
        [ObservableProperty] private string _remarks = string.Empty;

        [ObservableProperty] private bool _isReceipt = true;
        [ObservableProperty] private string _voucherNumber = string.Empty;
        [ObservableProperty] private DateTime? _voucherDate = DateTime.Today;
        [ObservableProperty] private PartyOption? _selectedParty;
        [ObservableProperty] private Account? _selectedCashBox;
        [ObservableProperty] private CurrencyOption? _selectedCurrency;
        [ObservableProperty] private decimal _exchangeRate = 1m;
        [ObservableProperty] private string _selectedPaymentMethod = "نقدي";
        [ObservableProperty] private string _receiverName = string.Empty;
        [ObservableProperty] private string _notes = string.Empty;
        [ObservableProperty] private string _statusText = "مسودة";
        [ObservableProperty] private bool _isReadOnlyDocument;
        [ObservableProperty] private bool _canReverse;
        [ObservableProperty] private bool _isRateEditable;
        [ObservableProperty] private string _searchText = string.Empty;
        [ObservableProperty] private string _reverseReason = string.Empty;
        [ObservableProperty] private string _partyBalanceText = string.Empty;
        [ObservableProperty] private decimal _amount;
        [ObservableProperty] private decimal _allocatedTotal;
        [ObservableProperty] private decimal _onAccount;
        [ObservableProperty] private string _typeTitle = "سند قبض من عميل";
        [ObservableProperty] private string _partyLabel = "العميل";
        [ObservableProperty] [NotifyPropertyChangedFor(nameof(HasCancelInfo))] private string _cancelInfo = string.Empty;
        public bool HasCancelInfo => !string.IsNullOrWhiteSpace(CancelInfo);

        public decimal TotalDebit => MoneyMath.TryToLocal(Amount, ExchangeRate, out var loc) ? loc : 0m;
        public decimal TotalCredit => TotalDebit;

        private static bool IsBankAccount(Account? account)
        {
            if (account == null) return false;
            var name = account.Name ?? string.Empty;
            var num = account.AccountNumber ?? string.Empty;
            return name.Contains("بنك", StringComparison.OrdinalIgnoreCase)
                || name.Contains("مصرف", StringComparison.OrdinalIgnoreCase)
                || name.Contains("bank", StringComparison.OrdinalIgnoreCase)
                || num.StartsWith("1102", StringComparison.Ordinal);
        }

        partial void OnSelectedCashBoxChanged(Account? value)
        {
            if (_loading || value == null) return;
            SelectedPaymentMethod = IsBankAccount(value) ? "تحويل" : "نقدي";
        }

        partial void OnAmountChanged(decimal value) => RecalcAllocation();
        partial void OnExchangeRateChanged(decimal value) { if (!_loading) RecalcAllocation(); }
        partial void OnSelectedPartyChanged(PartyOption? value) { if (!_loading) _ = OnPartyPickedAsync(value); }
        partial void OnSelectedCurrencyChanged(CurrencyOption? value)
        {
            IsRateEditable = value != null && !value.IsBase && !IsReadOnlyDocument;
            if (!_loading && value != null) ExchangeRate = value.ExchangeRate;
        }

        private VoucherType Type => IsReceipt ? VoucherType.Receipt : VoucherType.Payment;

        private async Task<CompanySetting?> GetCompanySafeAsync()
        {
            if (App.Services?.GetService(typeof(ISettingsService)) is ISettingsService st)
                try { return await st.GetCompanyAsync(); } catch { }
            return null;
        }

        private async Task PrintA4Async()
        {
            try
            {
                if (Amount <= 0) { _msg.Show("أدخل مبلغ السند قبل الطباعة.", TypeTitle, MessageType.Information); return; }
                var comp = await GetCompanySafeAsync();
                DocumentPrinter.PrintVoucherA4(
                    comp, TypeTitle, VoucherNumber, VoucherDate ?? DateTime.Today, StatusText,
                    SelectedParty?.Name ?? "-", SelectedCashBox?.Name ?? "-",
                    SelectedPaymentMethod, Amount, SelectedCurrency?.DisplayName ?? string.Empty,
                    ReceiverName, Notes, Remarks);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ExportPdfAsync()
        {
            try
            {
                if (Amount <= 0) { _msg.Show("أدخل مبلغ السند قبل التصدير.", TypeTitle, MessageType.Information); return; }
                var comp = await GetCompanySafeAsync();
                var path = DocumentPrinter.ExportVoucherPdf(
                    comp, TypeTitle, VoucherNumber, VoucherDate ?? DateTime.Today, StatusText,
                    SelectedParty?.Name ?? "-", SelectedCashBox?.Name ?? "-",
                    SelectedPaymentMethod, Amount, SelectedCurrency?.DisplayName ?? string.Empty,
                    ReceiverName, Notes, Remarks);
                if (path != null) _msg.Show($"تم تصدير السند إلى PDF بنجاح:\n{path}", TypeTitle, MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ExportExcelAsync()
        {
            try
            {
                if (Amount <= 0) { _msg.Show("أدخل مبلغ السند قبل التصدير.", TypeTitle, MessageType.Information); return; }
                var comp = await GetCompanySafeAsync();
                var path = DocumentPrinter.ExportVoucherExcel(
                    comp, TypeTitle, VoucherNumber, VoucherDate ?? DateTime.Today, StatusText,
                    SelectedParty?.Name ?? "-", SelectedCashBox?.Name ?? "-",
                    SelectedPaymentMethod, Amount, SelectedCurrency?.DisplayName ?? string.Empty,
                    ReceiverName, Notes, Remarks);
                if (path != null) _msg.Show($"تم تصدير السند إلى Excel بنجاح:\n{path}", TypeTitle, MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private void Fail(Exception ex)
        {
            if (ex is ValidationException) _msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning);
            else if (ex is OverflowException || ex.GetBaseException() is OverflowException)
                _msg.Show($"القيم المدخلة تتجاوز الحد الأقصى المسموح به ({MoneyMath.MaxAmount:N0}). يرجى إدخال قيم صحيحة.", "تحقق من البيانات", MessageType.Warning);
            else _msg.Show("حدث خطأ غير متوقع.", TypeTitle, MessageType.Error, details: ex.GetBaseException().Message);
        }

        private void NotifyOverflowIfNeeded()
        {
            if (_loading || _overflowWarned) return;
            _overflowWarned = true;
            _msg.Show($"القيم المدخلة تتجاوز الحد الأقصى المسموح به ({MoneyMath.MaxAmount:N0}). يرجى إدخال قيم صحيحة.", "تحقق من البيانات", MessageType.Warning);
        }

        private void RecalcAllocation()
        {
            decimal alloc = 0m;
            bool overflow = !MoneyMath.IsValidAmount(Amount) || !MoneyMath.IsValidRate(ExchangeRate);
            if (!overflow && SelectedCurrency?.IsBase != true && ExchangeRate > 0 && !MoneyMath.TryToLocal(Amount, ExchangeRate, out _))
                overflow = true;
            if (!overflow)
            {
                foreach (var r in OpenInvoices)
                {
                    if (!MoneyMath.IsValidAmount(r.Allocated) || !MoneyMath.TryAddAmount(alloc, r.Allocated, out alloc))
                    {
                        overflow = true;
                        break;
                    }
                }
            }
            if (overflow || !MoneyMath.TrySubtractAmount(Amount, alloc, out var onAcc))
            {
                AllocatedTotal = 0m;
                OnAccount = 0m;
                NotifyOverflowIfNeeded();
                return;
            }
            _overflowWarned = false;
            AllocatedTotal = alloc;
            OnAccount = onAcc;
            OnPropertyChanged(nameof(TotalDebit));
            OnPropertyChanged(nameof(TotalCredit));
        }

        // الأقدم أولاً: يوزع المبلغ على الفواتير المفتوحة ويترك الزائد دفعة على الحساب
        private void AutoAllocate()
        {
            if (IsReadOnlyDocument) return;
            if (!MoneyMath.IsValidAmount(Amount)) { NotifyOverflowIfNeeded(); return; }
            var left = MoneyMath.RoundAmount(Amount);
            foreach (var r in OpenInvoices.OrderBy(r => r.Date).ThenBy(r => r.InvoiceId))
            {
                var take = Math.Min(left, r.Remaining);
                r.Allocated = take < 0 ? 0 : take;
                left -= r.Allocated;
            }
        }

        private void ApplyTypeTexts()
        {
            TypeTitle = IsReceipt ? "سند قبض من عميل" : "سند صرف لمورد";
            PartyLabel = IsReceipt ? "العميل" : "المورد";
            _typeSync = true; SelectedVoucherType = IsReceipt ? VoucherTypes[0] : VoucherTypes[1]; _typeSync = false;
        }

        private async Task LoadPartiesAsync()
        {
            var lk = await _svc.GetLookupsAsync(Type);
            Parties.Clear(); foreach (var p in lk.Parties) Parties.Add(p);
            CashBoxes.Clear(); foreach (var a in lk.CashBoxes) CashBoxes.Add(a);
            Currencies.Clear();
            foreach (var c in lk.Currencies) Currencies.Add(new CurrencyOption { Id = c.Id, DisplayName = $"{c.Code} - {c.Name}", ExchangeRate = c.ExchangeRate, IsBase = c.IsBase });
        }

        private async Task RefreshLookupsAsync()
        {
            try
            {
                if (_loading) return;
                var lk = await _svc.GetLookupsAsync(Type);
                LiveData.Merge(Parties, lk.Parties, p => p.Id, SelectedParty?.Id);
                LiveData.Merge(CashBoxes, lk.CashBoxes, a => a.Id, SelectedCashBox?.Id);
                if (SelectedParty != null && !IsReadOnlyDocument) await ReloadOpenInvoicesKeepingAsync(SelectedParty.Id);
            }
            catch { /* تحديث خلفي */ }
        }

        // عند تحديث حي: نحدّث المتبقي ونبقي ما خصصه المستخدم (مقصوصاً على المتبقي الجديد)
        private async Task ReloadOpenInvoicesKeepingAsync(int partyId)
        {
            var keep = OpenInvoices.ToDictionary(r => r.InvoiceId, r => r.Allocated);
            var list = await _svc.GetOpenInvoicesAsync(Type, partyId);
            if (SelectedParty?.Id != partyId) return;
            OpenInvoices.Clear();
            foreach (var o in list)
                OpenInvoices.Add(new OpenInvoiceRow
                {
                    InvoiceId = o.Id, Number = o.Number, Date = o.Date, NetTotal = o.NetTotal, Remaining = o.Remaining,
                    CurrencyId = o.CurrencyId, ExchangeRate = o.ExchangeRate,
                    Allocated = keep.TryGetValue(o.Id, out var a) ? Math.Min(a, o.Remaining) : 0m
                });
            await UpdateBalanceAsync(partyId);
        }

        private async Task UpdateBalanceAsync(int? partyId)
        {
            if (partyId == null || partyId <= 0) { PartyBalanceText = string.Empty; return; }
            try
            {
                var kind = IsReceipt ? PartyKind.Customer : PartyKind.Supplier;
                var b = await _ledger.GetBalanceAsync(kind, partyId.Value);
                PartyBalanceText = IsReceipt
                    ? (b > 0 ? $"عليه لنا: {AmountFormat.Format(b)}" : b < 0 ? $"له عندنا (دفعة مقدمة): {AmountFormat.Format(-b)}" : $"الرصيد: {AmountFormat.Format(0m)}")
                    : (b > 0 ? $"له علينا: {AmountFormat.Format(b)}" : b < 0 ? $"لنا عنده (دفعة مقدمة): {AmountFormat.Format(-b)}" : $"الرصيد: {AmountFormat.Format(0m)}");
            }
            catch (Exception) { PartyBalanceText = string.Empty; }
        }

        private async Task InitAsync()
        {
            try
            {
                await LoadPartiesAsync();
                _ids = await _svc.GetIdsAsync(Type);
                await NewCoreAsync();
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task SwitchTypeAsync(bool receipt)
        {
            try
            {
                if (_currentId != 0 && IsReceipt != receipt) { _msg.Show("افتح سنداً جديداً أولاً لتغيير النوع.", TypeTitle, MessageType.Information); return; }
                if (IsReceipt == receipt && _currentId == 0 && Parties.Count > 0) return;
                _loading = true; IsReceipt = receipt; ApplyTypeTexts(); _loading = false;
                await LoadPartiesAsync();
                _ids = await _svc.GetIdsAsync(Type);
                await NewCoreAsync();
            }
            catch (Exception ex) { _loading = false; Fail(ex); }
        }

        private async Task NewCoreAsync()
        {
            try
            {
                _loading = true;
                _overflowWarned = false;
                _currentId = 0; _rowVersion = null; _status = DocumentStatus.Draft;
                OpenInvoices.Clear();
                SelectedParty = null; PartyBalanceText = string.Empty;
                Amount = 0; ReceiverName = string.Empty; Notes = string.Empty; Remarks = string.Empty; VoucherLines.Clear(); ReverseReason = string.Empty; CancelInfo = string.Empty;
                VoucherDate = DateTime.Today;
                SelectedCashBox = CashBoxes.FirstOrDefault();
                SelectedPaymentMethod = IsBankAccount(SelectedCashBox) ? "تحويل" : "نقدي";
                SelectedCurrency = Currencies.FirstOrDefault(c => c.IsBase) ?? Currencies.FirstOrDefault();
                ExchangeRate = SelectedCurrency?.ExchangeRate ?? 1m;
                IsReadOnlyDocument = false; CanReverse = false; StatusText = "مسودة";
                ApplyTypeTexts();
                VoucherNumber = await _svc.PeekNextNumberAsync(Type);
                _loading = false;
                IsRateEditable = SelectedCurrency != null && !SelectedCurrency.IsBase;
                RecalcAllocation();
            }
            catch (Exception ex) { _loading = false; Fail(ex); }
        }

        private async Task OnPartyPickedAsync(PartyOption? p)
        {
            try
            {
                OpenInvoices.Clear();
                if (p == null) { PartyBalanceText = string.Empty; return; }
                foreach (var o in await _svc.GetOpenInvoicesAsync(Type, p.Id))
                    OpenInvoices.Add(new OpenInvoiceRow
                    {
                        InvoiceId = o.Id, Number = o.Number, Date = o.Date, NetTotal = o.NetTotal, Remaining = o.Remaining,
                        CurrencyId = o.CurrencyId, ExchangeRate = o.ExchangeRate
                    });
                await UpdateBalanceAsync(p.Id);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task LoadVoucherAsync(Voucher v)
        {
            _loading = true;
            _overflowWarned = false;
            var receipt = v.VoucherType == VoucherType.Receipt;
            if (IsReceipt != receipt)
            {
                IsReceipt = receipt; ApplyTypeTexts();
                await LoadPartiesAsync();
            }
            _currentId = v.Id; _rowVersion = v.RowVersion; _status = v.Status;
            VoucherNumber = v.DocumentNumber; VoucherDate = v.VoucherDate;
            int? pid = receipt ? v.CustomerId : (v.BeneficiaryType == BeneficiaryType.Account && v.AccountId != null ? -v.AccountId : v.SupplierId);
            SelectedParty = Parties.FirstOrDefault(p => p.Id == pid);
            if (SelectedParty == null && pid != null) { var po = new PartyOption { Id = pid.Value, Name = (pid < 0 ? "مصروف: " : string.Empty) + (v.BeneficiaryName ?? string.Empty) }; Parties.Add(po); SelectedParty = po; }
            SelectedCashBox = CashBoxes.FirstOrDefault(a => a.Id == v.CashAccountId);
            if (SelectedCashBox == null && v.CashAccount != null) { CashBoxes.Add(v.CashAccount); SelectedCashBox = v.CashAccount; }
            SelectedCurrency = Currencies.FirstOrDefault(c => c.Id == v.CurrencyId);
            ExchangeRate = v.ExchangeRate;
            SelectedPaymentMethod = v.PaymentMethod == VoucherPaymentMethod.Transfer ? "تحويل" : "نقدي";
            ReceiverName = v.ReceiverName ?? string.Empty; Notes = v.Description ?? string.Empty; Remarks = v.Notes ?? string.Empty;
            Amount = v.Amount; ReverseReason = string.Empty;
            StatusText = v.Status == DocumentStatus.Cancelled ? "معكوس" : PurchaseLabels.Status(v.Status);
            CancelInfo = v.Status == DocumentStatus.Cancelled ? $"عُكس بتاريخ {v.CancelledAt:yyyy/MM/dd}: {v.CancelReason}" : string.Empty;
            IsReadOnlyDocument = v.Status != DocumentStatus.Draft; _currentId = v.Id; _status = v.Status; _ = FillLinesAsync();
            CanReverse = v.Status == DocumentStatus.Posted;
            OpenInvoices.Clear();
            if (v.Status == DocumentStatus.Draft && pid != null)
            {
                // مسودة: الفواتير المفتوحة الآن مع ما خُصص في المسودة
                var saved = v.Allocations.ToDictionary(a => (receipt ? a.SalesInvoiceId : a.PurchaseInvoiceId) ?? 0, a => a.Amount);
                foreach (var o in await _svc.GetOpenInvoicesAsync(v.VoucherType, pid.Value))
                    OpenInvoices.Add(new OpenInvoiceRow
                    {
                        InvoiceId = o.Id, Number = o.Number, Date = o.Date, NetTotal = o.NetTotal, Remaining = o.Remaining,
                        CurrencyId = o.CurrencyId, ExchangeRate = o.ExchangeRate,
                        Allocated = saved.TryGetValue(o.Id, out var a) ? Math.Min(a, o.Remaining) : 0m
                    });
            }
            else
            {
                // معتمد/معكوس: يعرض التخصيصات المحفوظة فقط
                foreach (var a in v.Allocations)
                {
                    var inv = receipt ? a.SalesInvoice : null; var pinv = receipt ? null : a.PurchaseInvoice;
                    OpenInvoices.Add(new OpenInvoiceRow
                    {
                        InvoiceId = (receipt ? a.SalesInvoiceId : a.PurchaseInvoiceId) ?? 0,
                        Number = inv?.DocumentNumber ?? pinv?.DocumentNumber ?? string.Empty,
                        Date = inv?.DocumentDate ?? pinv?.DocumentDate ?? v.VoucherDate,
                        NetTotal = inv?.NetTotal ?? pinv?.NetTotal ?? 0m,
                        Remaining = inv?.RemainingAmount ?? pinv?.RemainingAmount ?? 0m,
                        Allocated = a.Amount
                    });
                }
            }
            _loading = false;
            IsRateEditable = SelectedCurrency != null && !SelectedCurrency.IsBase && !IsReadOnlyDocument;
            RecalcAllocation();
            await UpdateBalanceAsync(pid);
        }

        private bool GuardEditable()
        {
            if (!IsReadOnlyDocument) return true;
            _msg.Show("السند معتمد ولا يمكن تعديله. افتح سنداً جديداً أو اعكسه.", TypeTitle, MessageType.Warning);
            return false;
        }

        private VoucherDto BuildDto() => new()
        {
            Id = _currentId, RowVersion = _rowVersion, Type = Type, Date = VoucherDate ?? DateTime.Today,
            PartyId = SelectedParty?.Id ?? 0, CashAccountId = SelectedCashBox?.Id ?? 0,
            CurrencyId = SelectedCurrency?.Id ?? 0, ExchangeRate = ExchangeRate, Amount = Amount,
            PaymentMethod = SelectedPaymentMethod == "تحويل" ? VoucherPaymentMethod.Transfer : VoucherPaymentMethod.Cash,
            ReceiverName = ReceiverName, Notes = Notes, Remarks = Remarks,
            Allocations = OpenInvoices.Where(r => r.Allocated != 0).Select(r => new VoucherAllocationDto { InvoiceId = r.InvoiceId, Amount = r.Allocated }).ToList()
        };

        private async Task SaveDraftAsync()
        {
            if (!GuardEditable()) return;
            try
            {
                var res = await _svc.SaveDraftAsync(BuildDto());
                _ids = await _svc.GetIdsAsync(Type);
                var v = await _svc.GetAsync(res.Id);
                if (v != null) await LoadVoucherAsync(v);
                _msg.Show($"تم حفظ السند {res.DocumentNumber} كمسودة. لم يتغير أي رصيد بعد.", TypeTitle, MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ApproveAsync()
        {
            if (!GuardEditable()) return;
            try
            {
                var extra = OnAccount > 0 ? $"\nمبلغ {AmountFormat.Format(OnAccount)} بلا تخصيص سيبقى دفعة على حساب {(IsReceipt ? "العميل" : "المورد")}." : string.Empty;
                var ask = _msg.Show($"سيتم اعتماد {TypeTitle} بمبلغ {AmountFormat.Format(Amount)} وإنشاء قيد محاسبي، ولا يمكن تعديله بعد ذلك (يُعكس بقيد عكسي فقط).{extra}\nمتابعة؟",
                    "تأكيد الاعتماد", MessageType.Question, MessageBoxButtons.YesNo);
                if (ask != DialogResult.Yes) return;
                var res = await _svc.PostAsync(BuildDto());
                _ids = await _svc.GetIdsAsync(Type);
                var v = await _svc.GetAsync(res.Id);
                if (v != null) await LoadVoucherAsync(v);
                _msg.Show($"تم اعتماد السند {res.DocumentNumber} وإنشاء القيد {res.JournalNumber}.", TypeTitle, MessageType.Success);
                if (res.Warnings.Count > 0) _msg.Show(string.Join("\n", res.Warnings), TypeTitle, MessageType.Warning);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ReverseAsync()
        {
            try
            {
                if (_currentId == 0 || _status != DocumentStatus.Posted) { _msg.Show("يُعكس السند المعتمد فقط.", TypeTitle, MessageType.Warning); return; }
                var reason = ReverseReason;
                if (string.IsNullOrWhiteSpace(reason))
                {
                    var input = KATASystem_1_0.Views.Dialogs.InputDialog.Ask(
                        "عكس السند",
                        $"أدخل سبب عكس السند رقم {VoucherNumber} (سيُنشأ قيد عكسي ويرجع متبقي الفواتير المخصصة):",
                        okText: "تأكيد العكس");
                    if (input == null) return;   // ألغى المستخدم النافذة
                    reason = input.Trim();
                }
                if (string.IsNullOrWhiteSpace(reason)) { _msg.Show("يرجى إدخال سبب العكس لإتمام العملية.", TypeTitle, MessageType.Warning); return; }
                var ask = _msg.Show($"سيُنشأ قيد عكسي للسند {VoucherNumber} ويرجع متبقي الفواتير المخصصة. لا يمكن التراجع عن العكس.\nالسبب: {reason}\nمتابعة؟",
                    "تأكيد عكس السند", MessageType.Question, MessageBoxButtons.YesNo);
                if (ask != DialogResult.Yes) return;
                ReverseReason = reason;
                var res = await _svc.ReverseAsync(_currentId, reason);
                var v = await _svc.GetAsync(res.Id);
                if (v != null) await LoadVoucherAsync(v);
                _msg.Show($"تم عكس السند {res.DocumentNumber} بالقيد {res.JournalNumber}.", TypeTitle, MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task DeleteAsync()
        {
            try
            {
                if (_currentId == 0) { _msg.Show("لا يوجد سند محفوظ لحذفه.", TypeTitle, MessageType.Warning); return; }
                if (_status != DocumentStatus.Draft) { _msg.Show("لا يمكن حذف سند معتمد. استخدم عكس السند.", TypeTitle, MessageType.Warning); return; }
                var ask = _msg.Show($"حذف المسودة {VoucherNumber}؟", "تأكيد الحذف", MessageType.Question, MessageBoxButtons.YesNo);
                if (ask != DialogResult.Yes) return;
                await _svc.DeleteDraftAsync(_currentId);
                _ids = await _svc.GetIdsAsync(Type);
                await NewCoreAsync();
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task OpenAsync(int id)
        {
            var v = await _svc.GetAsync(id);
            if (v == null) { _msg.Show("السند غير موجود.", TypeTitle, MessageType.Warning); return; }
            await LoadVoucherAsync(v);
        }

        private async Task GoAsync(int step, bool absolute)
        {
            try
            {
                _ids = await _svc.GetIdsAsync(Type);
                if (_ids.Count == 0) { _msg.Show("لا توجد سندات محفوظة من هذا النوع.", TypeTitle, MessageType.Information); return; }
                var idx = _currentId == 0 ? (step > 0 ? -1 : _ids.Count) : _ids.IndexOf(_currentId);
                var target = absolute ? (step == 0 ? 0 : _ids.Count - 1) : Math.Clamp(idx + step, 0, _ids.Count - 1);
                await OpenAsync(_ids[target]);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task SearchAsync()
        {
            try
            {
                var key = (SearchText ?? string.Empty).Trim();
                if (key.Length == 0) return;
                var hits = await _svc.FindByNumberAsync(key);
                var hit = hits.FirstOrDefault(p => string.Equals(p.DocumentNumber, key, StringComparison.OrdinalIgnoreCase)) ?? hits.FirstOrDefault();
                if (hit == null) { _msg.Show("لا يوجد سند بهذا الرقم.", "بحث", MessageType.Information); return; }
                await LoadVoucherAsync(hit);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task FillLinesAsync()
        {
            try
            {
                VoucherLines.Clear();
                if (_currentId == 0 || _status == DocumentStatus.Draft) return;
                var je = await _svc.GetJournalAsync(_currentId, false);
                if (je == null) return;
                foreach (var l in je.Lines)
                    VoucherLines.Add(new VoucherLineRow
                    {
                        AccountCode = l.Account.AccountNumber, AccountName = l.Account.Name, CurrencyCode = l.Currency?.Code ?? string.Empty,
                        LineDescription = l.DebitLocal > 0 ? "مدين" : "دائن", LocalAmount = l.DebitLocal > 0 ? l.DebitLocal : l.CreditLocal,
                        CustomerCode = l.CustomerId?.ToString() ?? string.Empty, SupplierCode = l.SupplierId?.ToString() ?? string.Empty
                    });
            }
            catch { /* معاينة فقط */ }
        }

        private async Task ViewJournalAsync(bool reversal)
        {
            try
            {
                if (_currentId == 0 || _status == DocumentStatus.Draft) { _msg.Show("القيد يُنشأ عند اعتماد السند.", "القيد المحاسبي", MessageType.Information); return; }
                var je = await _svc.GetJournalAsync(_currentId, reversal);
                if (je == null) { _msg.Show(reversal ? "السند غير معكوس." : "لا يوجد قيد لهذا السند.", "القيد المحاسبي", MessageType.Warning); return; }
                var lines = string.Join("\n", je.Lines.Select(l =>
                    $"{l.Account.AccountNumber} {l.Account.Name}: مدين {AmountFormat.Format(l.DebitLocal)} | دائن {AmountFormat.Format(l.CreditLocal)}"));
                _msg.Show($"القيد {je.DocumentNumber} بتاريخ {je.EntryDate:yyyy/MM/dd}\n{lines}\nالإجمالي: {AmountFormat.Format(je.TotalDebit)}", "القيد المحاسبي", MessageType.Information);
            }
            catch (Exception ex) { Fail(ex); }
        }
    }
}
