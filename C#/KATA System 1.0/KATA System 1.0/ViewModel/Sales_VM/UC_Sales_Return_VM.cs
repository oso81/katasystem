using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Helpers;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Sales_VM
{
    /// <summary>سطر مرتجع: كل شيء للعرض فقط عدا الكمية المرجعة. الخدمة تعيد الحساب من الفاتورة الأصلية عند الحفظ.</summary>
    public partial class SalesReturnLineRow : ObservableObject
    {
        public int ItemUnitId { get; set; }
        public string Barcode { get; set; } = string.Empty;
        public string ItemName { get; set; } = string.Empty;
        public string UnitName { get; set; } = string.Empty;
        public decimal SoldQuantity { get; set; }
        public decimal PreviouslyReturned { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal DiscountPerUnit { get; set; }
        public decimal TaxPerUnit { get; set; }
        public decimal Available => SoldQuantity - PreviouslyReturned;

        [ObservableProperty] private decimal _returnQuantity;
        [ObservableProperty] private decimal _discount;
        [ObservableProperty] private decimal _tax;
        [ObservableProperty] private decimal _lineTotal;

        public bool HasOverflow { get; private set; }

        public event Action? Changed;

        private bool _suppress;

        partial void OnReturnQuantityChanged(decimal value) { if (_suppress) return; Recalc(); Changed?.Invoke(); }

        private void Recalc()
        {
            if (!MoneyMath.IsValidQuantity(ReturnQuantity) ||
                !MoneyMath.TryMultiplyAmount(DiscountPerUnit, ReturnQuantity, out var disc) ||
                !MoneyMath.TryMultiplyAmount(TaxPerUnit, ReturnQuantity, out var tax) ||
                !MoneyMath.TryLineTotal(ReturnQuantity, UnitPrice, disc, tax, out var total))
            {
                HasOverflow = true;
                Discount = 0m; Tax = 0m; LineTotal = 0m;
                return;
            }
            HasOverflow = false;
            Discount = disc;
            Tax = tax;
            LineTotal = total;
        }

        /// <summary>يضبط القيم المحفوظة كما هي (عند فتح مرتجع محفوظ)</summary>
        public void SetStored(decimal qty, decimal discount, decimal tax, decimal total)
        {
            _suppress = true;
            try { ReturnQuantity = qty; }
            finally { _suppress = false; }
            HasOverflow = false;
            Discount = discount; Tax = tax; LineTotal = total;
        }
    }

    /// <summary>مرتجع مبيعات: اختيار العميل والفاتورة الأصلية، إدخال الكميات المرجعة، حفظ كمسودة، واعتماد يُخرج من المخزون ويعكس القيد</summary>
    public partial class UC_Sales_Return_VM : ObservableObject
    {
        private readonly ISalesReturnService _svc;
        private readonly ISalesService _lookupSvc;
        private readonly IMessageService _msg;
        private List<int> _ids = new();
        private int _currentId;
        private byte[]? _rowVersion;
        private DocumentStatus _status = DocumentStatus.Draft;
        private bool _loading;
        private bool _overflowWarned;
        private SalesReturnableInvoice? _source;

        public UC_Sales_Return_VM(ISalesReturnService svc, ISalesService lookupSvc, IMessageService msg)
        {
            _svc = svc; _lookupSvc = lookupSvc; _msg = msg;
            SaveCommand = new AsyncRelayCommand(SaveDraftAsync);
            ApproveReturnCommand = new AsyncRelayCommand(ApproveAsync);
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
            ViewJournalEntryCommand = new AsyncRelayCommand(ViewJournalAsync);
            ReturnItems.CollectionChanged += (_, e) =>
            {
                if (e.NewItems != null) foreach (SalesReturnLineRow r in e.NewItems) r.Changed += RecalcTotals;
                if (e.OldItems != null) foreach (SalesReturnLineRow r in e.OldItems) r.Changed -= RecalcTotals;
                RecalcTotals();
            };
            _ = InitAsync();
            LiveData.Register(this, static vm => _ = vm.RefreshLookupsAsync());
        }

        public IAsyncRelayCommand SaveCommand { get; }
        public IAsyncRelayCommand ApproveReturnCommand { get; }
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

        public ObservableCollection<Customer> Customers { get; } = new();
        public ObservableCollection<SalesReturnInvoiceOption> SalesInvoices { get; } = new();
        public ObservableCollection<Warehouse> Warehouses { get; } = new();
        public ObservableCollection<Account> CashBoxes { get; } = new();
        public ObservableCollection<CurrencyOption> Currencies { get; } = new();
        public ObservableCollection<string> PaymentMethods { get; } = new(PurchaseLabels.PaymentNames);
        public ObservableCollection<string> StatusOptions { get; } = new(PurchaseLabels.StatusNames);
        public ObservableCollection<SalesReturnLineRow> ReturnItems { get; } = new();

        [ObservableProperty] private string _returnNumber = string.Empty;
        [ObservableProperty] private string _notes = string.Empty;
        [ObservableProperty] private DateTime? _returnDate = DateTime.Today;
        [ObservableProperty] private Customer? _selectedCustomer;
        [ObservableProperty] private SalesReturnInvoiceOption? _selectedSalesInvoice;
        [ObservableProperty] private Warehouse? _selectedWarehouse;
        [ObservableProperty] private Account? _selectedCashBox;
        [ObservableProperty] private CurrencyOption? _selectedCurrency;
        [ObservableProperty] private string _selectedPaymentMethod = "آجل";
        [ObservableProperty] private string _selectedStatus = "مسودة";
        [ObservableProperty] private decimal _exchangeRate = 1m;
        [ObservableProperty] private bool _isReadOnlyDocument;
        [ObservableProperty] private string _searchText = string.Empty;
        [ObservableProperty] private SalesReturnLineRow? _selectedReturnItem;

        [ObservableProperty] private decimal _subtotalBeforeDiscount;
        [ObservableProperty] private decimal _totalDiscount;
        [ObservableProperty] private decimal _totalTax;
        [ObservableProperty] private decimal _grandTotal;
        [ObservableProperty] private decimal _refundedAmount;
        [ObservableProperty] private decimal _balanceReduction;

        partial void OnRefundedAmountChanged(decimal value)
        {
            if (!MoneyMath.IsValidAmount(value) || !MoneyMath.TrySubtractAmount(GrandTotal, value, out var rem))
            {
                BalanceReduction = 0m;
                NotifyOverflowIfNeeded();
                return;
            }
            BalanceReduction = Math.Max(0m, rem);
        }
        partial void OnSelectedPaymentMethodChanged(string value) => RecalcTotals();
        partial void OnSelectedCustomerChanged(Customer? value) { if (!_loading) _ = OnCustomerPickedAsync(value); }
        partial void OnSelectedSalesInvoiceChanged(SalesReturnInvoiceOption? value) { if (!_loading) _ = OnInvoicePickedAsync(value); }

        private bool FullRefundMethod => PurchaseLabels.ParsePayment(SelectedPaymentMethod) is PaymentMethod.Cash or PaymentMethod.Transfer;

        private async Task<CompanySetting?> GetCompanySafeAsync()
        {
            if (App.Services?.GetService(typeof(ISettingsService)) is ISettingsService st)
                try { return await st.GetCompanyAsync(); } catch { }
            return null;
        }

        private List<PrintableInvoiceLine> BuildReturnPrintLines() => ReturnItems
            .Where(r => r.ReturnQuantity > 0)
            .Select(r => new PrintableInvoiceLine
            {
                ItemName = r.ItemName, UnitName = r.UnitName, Quantity = r.ReturnQuantity,
                UnitPrice = r.UnitPrice, Discount = r.Discount, Tax = r.Tax, LineTotal = r.LineTotal
            }).ToList();

        private async Task PrintA4Async()
        {
            try
            {
                var lines = BuildReturnPrintLines();
                if (lines.Count == 0) { _msg.Show("لا توجد أصناف مرجعة للطباعة.", "مرتجع مبيعات", MessageType.Information); return; }
                var comp = await GetCompanySafeAsync();
                DocumentPrinter.PrintInvoiceA4(
                    comp, "مرتجع مبيعات", ReturnNumber, ReturnDate ?? DateTime.Today,
                    "العميل", SelectedCustomer?.Name ?? "عميل نقدي",
                    SelectedWarehouse?.Name ?? "-", SelectedPaymentMethod, SelectedStatus, Notes,
                    lines, SubtotalBeforeDiscount, TotalDiscount, TotalTax, GrandTotal, RefundedAmount, BalanceReduction,
                    SelectedCurrency?.DisplayName, "المبلغ المعاد", "تخفيض الرصيد");
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ExportPdfAsync()
        {
            try
            {
                var lines = BuildReturnPrintLines();
                if (lines.Count == 0) { _msg.Show("لا توجد أصناف مرجعة للتصدير.", "مرتجع مبيعات", MessageType.Information); return; }
                var comp = await GetCompanySafeAsync();
                var path = DocumentPrinter.ExportInvoicePdf(
                    comp, "مرتجع مبيعات", "SalesReturn", ReturnNumber, ReturnDate ?? DateTime.Today,
                    "العميل", SelectedCustomer?.Name ?? "عميل نقدي",
                    SelectedWarehouse?.Name ?? "-", SelectedPaymentMethod, SelectedStatus, Notes,
                    lines, SubtotalBeforeDiscount, TotalDiscount, TotalTax, GrandTotal, RefundedAmount, BalanceReduction,
                    SelectedCurrency?.DisplayName, "المبلغ المعاد", "تخفيض الرصيد");
                if (path != null) _msg.Show($"تم تصدير المرتجع إلى PDF بنجاح:\n{path}", "مرتجع مبيعات", MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ExportExcelAsync()
        {
            try
            {
                var lines = BuildReturnPrintLines();
                if (lines.Count == 0) { _msg.Show("لا توجد أصناف مرجعة للتصدير.", "مرتجع مبيعات", MessageType.Information); return; }
                var comp = await GetCompanySafeAsync();
                var path = DocumentPrinter.ExportInvoiceExcel(
                    comp, "مرتجع مبيعات", "SalesReturn", ReturnNumber, ReturnDate ?? DateTime.Today,
                    "العميل", SelectedCustomer?.Name ?? "عميل نقدي",
                    SelectedWarehouse?.Name ?? "-", SelectedPaymentMethod, SelectedStatus,
                    lines, SubtotalBeforeDiscount, TotalDiscount, TotalTax, GrandTotal, RefundedAmount, BalanceReduction);
                if (path != null) _msg.Show($"تم تصدير المرتجع إلى Excel بنجاح:\n{path}", "مرتجع مبيعات", MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private void Fail(Exception ex)
        {
            if (ex is ValidationException) _msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning);
            else if (ex is OverflowException || ex.GetBaseException() is OverflowException)
                _msg.Show("القيم المدخلة تتجاوز الحد الأقصى المسموح به للكمية أو المبلغ. يرجى إدخال قيم صحيحة.", "تحقق من البيانات", MessageType.Warning);
            else _msg.Show("حدث خطأ غير متوقع.", "مرتجع مبيعات", MessageType.Error, details: ex.GetBaseException().Message);
        }

        private void NotifyOverflowIfNeeded()
        {
            if (_loading || _overflowWarned) return;
            _overflowWarned = true;
            _msg.Show("القيم المدخلة تتجاوز الحد الأقصى المسموح به للكمية أو المبلغ. يرجى إدخال قيم صحيحة.", "تحقق من البيانات", MessageType.Warning);
        }

        private void RecalcTotals()
        {
            decimal sub = 0m, disc = 0m, tax = 0m, grand = 0m;
            bool overflow = false;
            foreach (var r in ReturnItems)
            {
                if (r.HasOverflow || !MoneyMath.IsValidQuantity(r.ReturnQuantity) ||
                    !MoneyMath.TryMultiplyAmount(r.ReturnQuantity, r.UnitPrice, out var gross) ||
                    !MoneyMath.TryAddAmount(sub, gross, out sub) ||
                    !MoneyMath.TryAddAmount(disc, r.Discount, out disc) ||
                    !MoneyMath.TryAddAmount(tax, r.Tax, out tax) ||
                    !MoneyMath.TryAddAmount(grand, r.LineTotal, out grand))
                {
                    overflow = true;
                    break;
                }
            }

            if (overflow)
            {
                SubtotalBeforeDiscount = 0m;
                TotalDiscount = 0m;
                TotalTax = 0m;
                GrandTotal = 0m;
                if (FullRefundMethod && !_loading) RefundedAmount = 0m;
                BalanceReduction = 0m;
                NotifyOverflowIfNeeded();
                return;
            }

            _overflowWarned = false;
            SubtotalBeforeDiscount = sub;
            TotalDiscount = disc;
            TotalTax = tax;
            GrandTotal = grand;
            if (FullRefundMethod && !_loading) RefundedAmount = GrandTotal;
            BalanceReduction = MoneyMath.TrySubtractAmount(GrandTotal, RefundedAmount, out var rem) ? Math.Max(0m, rem) : 0m;
        }

        // تحديث القوائم (العميلون، المستودعات، الصناديق، فواتير العميل) بعد أي حفظ في أي شاشة، دون مسح ما أدخله المستخدم
        private async Task RefreshLookupsAsync()
        {
            try
            {
                if (_loading) return;
                var lk = await _lookupSvc.GetLookupsAsync(SalesInvoiceType.Normal);
                LiveData.Merge(Customers, lk.Customers, s => s.Id, SelectedCustomer?.Id);
                LiveData.Merge(Warehouses, lk.Warehouses, w => w.Id, SelectedWarehouse?.Id);
                LiveData.Merge(CashBoxes, lk.CashBoxes, a => a.Id, SelectedCashBox?.Id);
                var opts = await _svc.GetInvoiceOptionsAsync(SelectedCustomer?.Id);
                LiveData.Merge(SalesInvoices, opts, o => o.Id, SelectedSalesInvoice?.Id);
            }
            catch { /* تحديث خلفي: لا نزعج المستخدم برسالة */ }
        }

        private async Task InitAsync()
        {
            try
            {
                var lk = await _lookupSvc.GetLookupsAsync(SalesInvoiceType.Normal);
                Customers.Clear(); foreach (var s in lk.Customers) Customers.Add(s);
                Warehouses.Clear(); foreach (var w in lk.Warehouses) Warehouses.Add(w);
                CashBoxes.Clear(); foreach (var a in lk.CashBoxes) CashBoxes.Add(a);
                Currencies.Clear();
                foreach (var c in lk.Currencies) Currencies.Add(new CurrencyOption { Id = c.Id, DisplayName = $"{c.Code} - {c.Name}", ExchangeRate = c.ExchangeRate, IsBase = c.IsBase });
                _ids = await _svc.GetIdsAsync();
                await NewCoreAsync();
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task NewCoreAsync()
        {
            try
            {
                _loading = true;
                _overflowWarned = false;
                _currentId = 0; _rowVersion = null; _status = DocumentStatus.Draft; _source = null;
                ReturnItems.Clear(); SalesInvoices.Clear();
                Notes = string.Empty; ReturnDate = DateTime.Today;
                SelectedCustomer = null; SelectedSalesInvoice = null; SelectedCashBox = CashBoxes.FirstOrDefault();
                SelectedWarehouse = Warehouses.FirstOrDefault(w => w.IsDefault) ?? Warehouses.FirstOrDefault();
                SelectedCurrency = Currencies.FirstOrDefault(c => c.IsBase) ?? Currencies.FirstOrDefault();
                ExchangeRate = 1m;
                SelectedPaymentMethod = "آجل"; SelectedStatus = "مسودة"; RefundedAmount = 0;
                IsReadOnlyDocument = false;
                ReturnNumber = await _svc.PeekNextNumberAsync();
                _loading = false;
                RecalcTotals();
            }
            catch (Exception ex) { _loading = false; Fail(ex); }
        }

        private async Task OnCustomerPickedAsync(Customer? s)
        {
            try
            {
                _loading = true;
                SalesInvoices.Clear(); ReturnItems.Clear(); _source = null; SelectedSalesInvoice = null;
                _loading = false;
                foreach (var o in await _svc.GetInvoiceOptionsAsync(s?.Id)) SalesInvoices.Add(o);
                if (SalesInvoices.Count == 0)
                    _msg.Show("لا توجد فواتير مبيعات معتمدة (مرحّلة) لهذا العميل. المرتجع يُنشأ فقط على فاتورة معتمدة، فاعتمد الفاتورة أولاً من شاشة فاتورة المبيعات.", "لا توجد فواتير", MessageType.Warning);
                RecalcTotals();
            }
            catch (Exception ex) { _loading = false; Fail(ex); }
        }

        private async Task OnInvoicePickedAsync(SalesReturnInvoiceOption? o)
        {
            try
            {
                ReturnItems.Clear(); _source = null;
                if (o == null) { RecalcTotals(); return; }
                var src = await _svc.GetReturnableAsync(o.Id);
                if (src == null) { _msg.Show("الفاتورة غير موجودة.", "مرتجع مبيعات", MessageType.Warning); return; }
                ApplySource(src, null);
                if (!ReturnItems.Any(r => r.Available > 0))
                    _msg.Show("تم إرجاع كل كميات هذه الفاتورة سابقاً.", "مرتجع مبيعات", MessageType.Information);
            }
            catch (Exception ex) { Fail(ex); }
        }

        /// <summary>يملأ الرأس والسطور من الفاتورة الأصلية؛ ownQuantities لمرتجع محفوظ (كمية كل وحدة فيه)</summary>
        private void ApplySource(SalesReturnableInvoice src, Dictionary<int, SalesReturnLine>? stored)
        {
            _source = src;
            var was = _loading; _loading = true;
            SelectedWarehouse = Warehouses.FirstOrDefault(w => w.Id == src.WarehouseId) ?? SelectedWarehouse;
            SelectedCurrency = Currencies.FirstOrDefault(c => c.Id == src.CurrencyId);
            ExchangeRate = src.ExchangeRate;
            ReturnItems.Clear();
            foreach (var l in src.Lines)
            {
                var own = stored != null && stored.TryGetValue(l.ItemUnitId, out var sl) ? sl : null;
                var prev = l.ReturnedQuantity;
                if (own != null && _status == DocumentStatus.Posted) prev -= own.Quantity;   // المرتجع المعتمد لا يحسب ضمن "سابقاً" لنفسه
                var row = new SalesReturnLineRow
                {
                    ItemUnitId = l.ItemUnitId, Barcode = l.Barcode, ItemName = l.ItemName, UnitName = l.UnitName,
                    SoldQuantity = l.SoldQuantity, PreviouslyReturned = prev, UnitPrice = l.UnitPrice,
                    DiscountPerUnit = l.DiscountPerUnit, TaxPerUnit = l.TaxPerUnit
                };
                if (own != null) row.SetStored(own.Quantity, own.DiscountAmount, own.TaxAmount, own.LineTotal);
                ReturnItems.Add(row);
            }
            _loading = was;
            RecalcTotals();
        }

        private async Task LoadReturnAsync(SalesReturn ret)
        {
            _loading = true;
            _overflowWarned = false;
            _currentId = ret.Id; _rowVersion = ret.RowVersion; _status = ret.Status;
            ReturnNumber = ret.DocumentNumber;
            Notes = ret.Description ?? string.Empty;
            ReturnDate = ret.DocumentDate;
            SelectedCustomer = Customers.FirstOrDefault(s => s.Id == ret.CustomerId);
            if (SelectedCustomer == null && ret.Customer != null) { Customers.Add(ret.Customer); SelectedCustomer = ret.Customer; }
            SalesInvoices.Clear();
            foreach (var o in await _svc.GetInvoiceOptionsAsync(ret.CustomerId)) SalesInvoices.Add(o);
            var cur = SalesInvoices.FirstOrDefault(o => o.Id == ret.OriginalInvoiceId);
            if (cur == null && ret.OriginalInvoice != null)
            { cur = new SalesReturnInvoiceOption { Id = ret.OriginalInvoice.Id, CustomerName = ret.Customer?.Name ?? string.Empty, InvoiceNumber = ret.OriginalInvoice.DocumentNumber, Date = ret.OriginalInvoice.DocumentDate, NetTotal = ret.OriginalInvoice.NetTotal }; SalesInvoices.Add(cur); }
            SelectedSalesInvoice = cur;
            SelectedCashBox = CashBoxes.FirstOrDefault(a => a.Id == ret.CashAccountId);
            SelectedPaymentMethod = PurchaseLabels.Payment(ret.PaymentMethod);
            SelectedStatus = PurchaseLabels.Status(ret.Status);
            IsReadOnlyDocument = ret.Status != DocumentStatus.Draft;
            var src = ret.OriginalInvoiceId == null ? null : await _svc.GetReturnableAsync(ret.OriginalInvoiceId.Value);
            if (src != null) ApplySource(src, ret.Lines.ToDictionary(l => l.ItemUnitId));
            SelectedWarehouse = Warehouses.FirstOrDefault(w => w.Id == ret.WarehouseId) ?? SelectedWarehouse;
            _loading = false;
            RecalcTotals();
            RefundedAmount = ret.PaidAmount;
            BalanceReduction = ret.RemainingAmount;
        }

        private bool GuardEditable()
        {
            if (!IsReadOnlyDocument) return true;
            _msg.Show("المرتجع معتمد ولا يمكن تعديله. افتح مرتجعاً جديداً.", "مرتجع مبيعات", MessageType.Warning);
            return false;
        }

        private SalesReturnDto BuildDto()
        {
            // الكمية لا تتجاوز المتاح؛ الخدمة تتحقق مرة ثانية بعد القفل
            return new()
            {
                Id = _currentId, RowVersion = _rowVersion, Date = ReturnDate ?? DateTime.Today,
                OriginalInvoiceId = SelectedSalesInvoice?.Id ?? 0, WarehouseId = SelectedWarehouse?.Id ?? 0,
                PaymentMethod = PurchaseLabels.ParsePayment(SelectedPaymentMethod), CashAccountId = SelectedCashBox?.Id,
                Notes = Notes, RefundedAmount = RefundedAmount,
                Lines = ReturnItems.Where(r => r.ReturnQuantity != 0).Select(r => new SalesReturnLineDto { ItemUnitId = r.ItemUnitId, Quantity = r.ReturnQuantity }).ToList()
            };
        }

        private async Task SaveDraftAsync()
        {
            if (!GuardEditable()) return;
            try
            {
                var res = await _svc.SaveDraftAsync(BuildDto());
                _ids = await _svc.GetIdsAsync();
                var ret = await _svc.GetAsync(res.Id);
                if (ret != null) await LoadReturnAsync(ret);
                _msg.Show($"تم حفظ المرتجع {res.DocumentNumber} كمسودة. لم يتغير المخزون ولا الحسابات بعد.", "مرتجع مبيعات", MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ApproveAsync()
        {
            if (!GuardEditable()) return;
            try
            {
                var ask = _msg.Show($"سيتم اعتماد المرتجع بإجمالي {GrandTotal:N3}: يعود إلى المخزون ويُنشأ قيد محاسبي عكسي، ولا يمكن تعديله بعد ذلك. متابعة؟",
                    "تأكيد الاعتماد", MessageType.Question, MessageBoxButtons.YesNo);
                if (ask != DialogResult.Yes) return;
                var res = await _svc.PostAsync(BuildDto());
                _ids = await _svc.GetIdsAsync();
                var ret = await _svc.GetAsync(res.Id);
                if (ret != null) await LoadReturnAsync(ret);
                _msg.Show($"تم اعتماد المرتجع {res.DocumentNumber} وإنشاء القيد {res.JournalNumber}.", "مرتجع مبيعات", MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task DeleteAsync()
        {
            try
            {
                if (_currentId == 0) { _msg.Show("لا يوجد مرتجع محفوظ لحذفه.", "مرتجع مبيعات", MessageType.Warning); return; }
                if (_status != DocumentStatus.Draft) { _msg.Show("لا يمكن حذف مرتجع معتمد.", "مرتجع مبيعات", MessageType.Warning); return; }
                var ask = _msg.Show($"حذف المسودة {ReturnNumber}؟", "تأكيد الحذف", MessageType.Question, MessageBoxButtons.YesNo);
                if (ask != DialogResult.Yes) return;
                await _svc.DeleteDraftAsync(_currentId);
                _ids = await _svc.GetIdsAsync();
                await NewCoreAsync();
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task OpenAsync(int id)
        {
            var ret = await _svc.GetAsync(id);
            if (ret == null) { _msg.Show("المرتجع غير موجود.", "مرتجع مبيعات", MessageType.Warning); return; }
            await LoadReturnAsync(ret);
        }

        private async Task GoAsync(int step, bool absolute)
        {
            try
            {
                _ids = await _svc.GetIdsAsync();
                if (_ids.Count == 0) { _msg.Show("لا توجد مرتجعات محفوظة.", "مرتجع مبيعات", MessageType.Information); return; }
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
                if (hit == null) { _msg.Show("لا يوجد مرتجع بهذا الرقم.", "بحث", MessageType.Information); return; }
                await LoadReturnAsync(hit);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ViewJournalAsync()
        {
            try
            {
                if (_currentId == 0 || _status != DocumentStatus.Posted) { _msg.Show("القيد يُنشأ عند اعتماد المرتجع.", "القيد المحاسبي", MessageType.Information); return; }
                var je = await _svc.GetJournalAsync(_currentId);
                if (je == null) { _msg.Show("لا يوجد قيد لهذا المرتجع.", "القيد المحاسبي", MessageType.Warning); return; }
                var lines = string.Join("\n", je.Lines.Select(l =>
                    $"{l.Account.AccountNumber} {l.Account.Name}: مدين {l.DebitLocal:N3} | دائن {l.CreditLocal:N3}"));
                _msg.Show($"القيد {je.DocumentNumber} بتاريخ {je.EntryDate:yyyy/MM/dd}\n{lines}\nالإجمالي: {je.TotalDebit:N3}", "القيد المحاسبي", MessageType.Information);
            }
            catch (Exception ex) { Fail(ex); }
        }
    }
}
