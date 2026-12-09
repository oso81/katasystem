using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Helpers;
using KATASystem_1_0.Views.Services;
using KATASystem_1_0.ViewModel;

namespace KATASystem_1_0.ViewModel.Sales_VM
{
    /// <summary>سطر في جدول أصناف الفاتورة. الإجمالي والضريبة التلقائية تُحسب هنا للعرض، والخدمة تعيد الحساب عند الحفظ.</summary>
    public partial class SalesLineRow : ObservableObject
    {
        public int ItemId { get; set; }
        public int ItemUnitId { get; set; }
        public string ItemCode { get; set; } = string.Empty;
        public string Barcode { get; set; } = string.Empty;
        public string ItemName { get; set; } = string.Empty;
        public string UnitName { get; set; } = string.Empty;
        public string Note { get; set; } = string.Empty;
        public decimal TaxRate { get; set; }
        public ObservableCollection<ItemUnit> AvailableUnits { get; } = new();

        [ObservableProperty] private ItemUnit? _selectedUnit;
        [ObservableProperty] private bool _isSelected;
        [ObservableProperty] private decimal _orderedQuantity = 1;
        [ObservableProperty] private decimal _unitPrice;
        [ObservableProperty] private decimal _discount;
        [ObservableProperty] private decimal _tax;

        public decimal Quantity
        {
            get => OrderedQuantity;
            set => OrderedQuantity = value;
        }

        public decimal LineTotal => MoneyMath.TryLineTotal(OrderedQuantity, UnitPrice, Discount, Tax, out var total) ? total : 0m;

        public event Action? Changed;

        private bool _suppress;

        private void AutoTax() => Tax = MoneyMath.TryAutoTax(OrderedQuantity, UnitPrice, Discount, TaxRate, out var tax) ? tax : 0m;
        private void Touch() { OnPropertyChanged(nameof(LineTotal)); Changed?.Invoke(); }

        partial void OnSelectedUnitChanged(ItemUnit? value)
        {
            if (_suppress || value == null) return;
            ItemUnitId = value.Id;
            UnitName = value.Unit?.Name ?? string.Empty;
            Barcode = value.Barcodes.OrderByDescending(b => b.IsPrimary).Select(b => b.Barcode).FirstOrDefault() ?? string.Empty;
            OnPropertyChanged(nameof(UnitName));
            OnPropertyChanged(nameof(Barcode));
            var nextPrice = value.RetailPrice > 0 ? value.RetailPrice : value.WholesalePrice;
            if (UnitPrice != nextPrice) UnitPrice = nextPrice;
            else { AutoTax(); Touch(); }
        }

        partial void OnOrderedQuantityChanged(decimal value) { OnPropertyChanged(nameof(Quantity)); if (_suppress) return; AutoTax(); Touch(); }
        partial void OnUnitPriceChanged(decimal value) { if (_suppress) return; AutoTax(); Touch(); }
        partial void OnDiscountChanged(decimal value) { if (_suppress) return; AutoTax(); Touch(); }
        partial void OnTaxChanged(decimal value) { if (_suppress) return; Touch(); }

        public void SetUnits(IEnumerable<ItemUnit> units, int selectedUnitId)
        {
            _suppress = true;
            try
            {
                AvailableUnits.Clear();
                foreach (var u in units.OrderByDescending(x => x.IsSaleUnit).ThenByDescending(x => x.IsDefault))
                    AvailableUnits.Add(u);
                SelectedUnit = AvailableUnits.FirstOrDefault(u => u.Id == selectedUnitId) ?? AvailableUnits.FirstOrDefault();
            }
            finally { _suppress = false; }
        }

        public void SetInitial(decimal qty, decimal price, decimal discount, decimal tax)
        {
            _suppress = true;
            try
            {
                OrderedQuantity = qty; UnitPrice = price; Discount = discount; Tax = tax;
            }
            finally { _suppress = false; }
            OnPropertyChanged(nameof(Quantity));
            OnPropertyChanged(nameof(LineTotal));
        }
    }

    /// <summary>أساس شاشتي فاتورة المبيعات والبيع السريع: إدخال الأصناف، مسودة، واعتماد ينقص المخزون ويولّد قيد الإيراد والتكلفة.
    /// البيع لا يُمنع عند نقص الرصيد أو تحت التكلفة، بل تظهر تحذيرات فقط.</summary>
    public abstract partial class SalesInvoiceVMBase : ObservableObject
    {
        private readonly ISalesService _svc;
        private readonly IPartyLedgerService _ledger;
        private readonly SalesInvoiceType _type;
        protected abstract string ScreenTitle { get; }
        protected readonly IMessageService _msg;
        protected List<Item> _items = new();
        private List<int> _ids = new();
        private int _currentId;
        private byte[]? _rowVersion;
        private DocumentStatus _status = DocumentStatus.Draft;
        private bool _loading;
        private bool _overflowWarned;
        private decimal _customerLedgerBalance;
        private int _balanceVersion;

        protected SalesInvoiceVMBase(ISalesService svc, IMessageService msg, IPartyLedgerService ledger, SalesInvoiceType type)
        {
            _svc = svc; _msg = msg; _ledger = ledger; _type = type;
            SaveCommand = new AsyncRelayCommand(SaveDraftAsync);
            ApproveInvoiceCommand = new AsyncRelayCommand(ApproveAsync);
            NewCommand = new AsyncRelayCommand(NewAsync);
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
            AddByBarcodeCommand = new RelayCommand(AddByBarcode);
            AddPickedItemCommand = new RelayCommand(AddPicked);
            RemoveSelectedLinesCommand = new RelayCommand(RemoveSelected);
            InvoiceItems.CollectionChanged += (_, e) =>
            {
                if (e.NewItems != null) foreach (SalesLineRow r in e.NewItems) r.Changed += RecalcTotals;
                if (e.OldItems != null) foreach (SalesLineRow r in e.OldItems) r.Changed -= RecalcTotals;
                RecalcTotals();
            };
            _ = InitAsync();
            LiveData.Register(this, static vm => _ = vm.OnLiveRefreshAsync());
        }

        // ---- الأوامر (أسماء الشريط العلوي: New/Save/Delete/First/Previous/Next/Last/Search) ----
        public IAsyncRelayCommand SaveCommand { get; }
        public IAsyncRelayCommand ApproveInvoiceCommand { get; }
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
        public IRelayCommand AddByBarcodeCommand { get; }
        public IRelayCommand AddPickedItemCommand { get; }
        public IRelayCommand RemoveSelectedLinesCommand { get; }

        // ---- القوائم ----
        public ObservableCollection<Customer> Customers { get; } = new();
        public ObservableCollection<Warehouse> Warehouses { get; } = new();
        public ObservableCollection<Account> CashBoxes { get; } = new();
        public ObservableCollection<CurrencyOption> Currencies { get; } = new();
        public ObservableCollection<string> PaymentMethods { get; } = new(PurchaseLabels.PaymentNames);
        public ObservableCollection<string> StatusOptions { get; } = new(PurchaseLabels.StatusNames);
        public ObservableCollection<SalesLineRow> InvoiceItems { get; } = new();
        public ObservableCollection<Item> ItemChoices { get; } = new();
        public ObservableCollection<ItemUnit> PickedUnits { get; } = new();

        // ---- رأس الفاتورة ----
        [ObservableProperty] private string _invoiceNumber = string.Empty;
        [ObservableProperty] private string _notes = string.Empty;
        [ObservableProperty] private DateTime? _invoiceDate = DateTime.Today;
        [ObservableProperty] private Customer? _selectedCustomer;
        [ObservableProperty] private Warehouse? _selectedWarehouse;
        [ObservableProperty] private Account? _selectedCashBox;
        [ObservableProperty] private CurrencyOption? _selectedCurrency;
        [ObservableProperty] private string _selectedPaymentMethod = "نقدي";
        [ObservableProperty] private string _selectedStatus = "مسودة";
        [ObservableProperty] private decimal _exchangeRate = 1m;
        [ObservableProperty] [NotifyPropertyChangedFor(nameof(IsEditableDocument))] private bool _isReadOnlyDocument;
        public bool IsEditableDocument => !IsReadOnlyDocument;
        [ObservableProperty] private string _searchText = string.Empty;

        // ---- إضافة صنف ----
        [ObservableProperty] private string _barcodeInput = string.Empty;
        [ObservableProperty] private Item? _pickedItem;
        [ObservableProperty] private ItemUnit? _pickedUnit;
        [ObservableProperty] private decimal _pickedQuantity = 1;
        [ObservableProperty] private SalesLineRow? _selectedInvoiceItem;
        [ObservableProperty] private bool _isAllItemsSelected;

        // ---- الإجماليات ----
        [ObservableProperty] private decimal _subtotalBeforeDiscount;
        [ObservableProperty] private decimal _totalDiscount;
        [ObservableProperty] private decimal _totalTax;
        [ObservableProperty] private decimal _grandTotal;
        [ObservableProperty] private decimal _paidAmount;
        [ObservableProperty] private decimal _remainingAmount;
        [ObservableProperty] private decimal _customerPreviousBalance;
        [ObservableProperty] private decimal _customerNetBalance;

        partial void OnSelectedCustomerChanged(Customer? value)
        {
            if (!_loading) _ = RefreshCustomerBalanceAsync();
        }
        partial void OnIsAllItemsSelectedChanged(bool value) { foreach (var r in InvoiceItems) r.IsSelected = value; }
        partial void OnPaidAmountChanged(decimal value)
        {
            if (!MoneyMath.IsValidAmount(value) || !MoneyMath.TrySubtractAmount(GrandTotal, value, out var rem))
            {
                RemainingAmount = 0m;
                NotifyOverflowIfNeeded();
                return;
            }
            RemainingAmount = Math.Max(0m, rem);
        }
        partial void OnExchangeRateChanged(decimal value) { if (!_loading) RecalcTotals(); }
        partial void OnSelectedPaymentMethodChanged(string value) => RecalcTotals();
        partial void OnSelectedCurrencyChanged(CurrencyOption? value)
        {
            if (value != null && !_loading) ExchangeRate = value.IsBase ? 1m : value.ExchangeRate;
        }
        partial void OnPickedItemChanged(Item? value)
        {
            PickedUnits.Clear();
            if (value == null) { PickedUnit = null; return; }
            foreach (var u in value.Units.OrderByDescending(u => u.IsSaleUnit).ThenByDescending(u => u.IsDefault)) PickedUnits.Add(u);
            PickedUnit = PickedUnits.FirstOrDefault();
        }

        private void Fail(Exception ex)
        {
            if (ex is ValidationException) _msg.Show(ex.Message, "تحقق من البيانات", MessageType.Warning);
            else if (ex is OverflowException || ex.GetBaseException() is OverflowException)
                _msg.Show("القيم المدخلة تتجاوز الحد الأقصى المسموح به للكمية أو السعر أو الإجمالي. يرجى إدخال قيم صحيحة.", "تحقق من البيانات", MessageType.Warning);
            else _msg.Show("حدث خطأ غير متوقع.", ScreenTitle, MessageType.Error, details: ex.GetBaseException().Message);
        }

        private void NotifyOverflowIfNeeded()
        {
            if (_loading || _overflowWarned) return;
            _overflowWarned = true;
            _msg.Show("القيم المدخلة تتجاوز الحد الأقصى المسموح به للكمية أو السعر أو الإجمالي. يرجى إدخال قيم صحيحة.", "تحقق من البيانات", MessageType.Warning);
        }

        private bool FullyPaidMethod => PurchaseLabels.ParsePayment(SelectedPaymentMethod) is PaymentMethod.Cash or PaymentMethod.Transfer;

        private void RecalcTotals()
        {
            decimal sub = 0m, disc = 0m, tax = 0m, grand = 0m;
            bool overflow = !MoneyMath.IsValidRate(ExchangeRate);
            if (!overflow)
            {
                foreach (var r in InvoiceItems)
                {
                    if (!MoneyMath.IsValidQuantity(r.OrderedQuantity) || !MoneyMath.IsValidPrice(r.UnitPrice) ||
                        !MoneyMath.IsValidAmount(r.Discount) || !MoneyMath.IsValidAmount(r.Tax) ||
                        !MoneyMath.TryMultiplyAmount(r.OrderedQuantity, r.UnitPrice, out var gross) ||
                        !MoneyMath.TryLineTotal(r.OrderedQuantity, r.UnitPrice, r.Discount, r.Tax, out var lineTotal) ||
                        !MoneyMath.TryAddAmount(sub, gross, out sub) ||
                        !MoneyMath.TryAddAmount(disc, r.Discount, out disc) ||
                        !MoneyMath.TryAddAmount(tax, r.Tax, out tax) ||
                        !MoneyMath.TryAddAmount(grand, lineTotal, out grand))
                    {
                        overflow = true;
                        break;
                    }
                }
            }
            if (!overflow && SelectedCurrency?.IsBase != true && ExchangeRate > 0 && !MoneyMath.TryToLocal(grand, ExchangeRate, out _))
                overflow = true;

            if (overflow)
            {
                SubtotalBeforeDiscount = 0m;
                TotalDiscount = 0m;
                TotalTax = 0m;
                GrandTotal = 0m;
                if (FullyPaidMethod && !_loading) PaidAmount = 0m;
                RemainingAmount = 0m;
                UpdateCustomerBalanceDisplay();
                NotifyOverflowIfNeeded();
                return;
            }

            _overflowWarned = false;
            SubtotalBeforeDiscount = sub;
            TotalDiscount = disc;
            TotalTax = tax;
            GrandTotal = grand;
            if (FullyPaidMethod && !_loading) PaidAmount = GrandTotal;
            RemainingAmount = MoneyMath.TrySubtractAmount(GrandTotal, PaidAmount, out var rem) ? Math.Max(0m, rem) : 0m;
            UpdateCustomerBalanceDisplay();
        }

        private void UpdateCustomerBalanceDisplay()
        {
            if (SelectedCustomer == null)
            {
                CustomerPreviousBalance = 0m;
                CustomerNetBalance = GrandTotal;
                return;
            }

            decimal prev = _status == DocumentStatus.Posted
                ? (MoneyMath.TrySubtractAmount(_customerLedgerBalance, RemainingAmount, out var p) ? p : 0m)
                : MoneyMath.RoundAmount(_customerLedgerBalance);

            CustomerPreviousBalance = prev;
            CustomerNetBalance = MoneyMath.TryAddAmount(prev, GrandTotal, out var net) ? net : prev;
        }

        public async Task RefreshCustomerBalanceAsync()
        {
            var version = ++_balanceVersion;
            var customerId = SelectedCustomer?.Id;
            if (customerId == null)
            {
                _customerLedgerBalance = 0m;
                UpdateCustomerBalanceDisplay();
                return;
            }

            decimal bal = 0m;
            try { bal = await _ledger.GetBalanceAsync(PartyKind.Customer, customerId.Value); }
            catch { bal = 0m; }

            if (version != _balanceVersion) return;
            _customerLedgerBalance = bal;
            UpdateCustomerBalanceDisplay();
        }

        /// <summary>تسجيل LiveData واحد فقط (في الأساس). الفئات المشتقة تتجاوز هذه الدالة بدل التسجيل مرة ثانية (التسجيل المزدوج يرمي استثناء).</summary>
        protected virtual Task OnLiveRefreshAsync() => RefreshLookupsAsync();

        // تحديث القوائم بعد أي حفظ في أي شاشة (مورد جديد، صنف جديد...) دون مسح الفاتورة الجارية
        private async Task RefreshLookupsAsync()
        {
            try
            {
                if (_loading) return;
                var lk = await _svc.GetLookupsAsync(_type);
                var items = await _svc.GetItemChoicesAsync(_type);
                _items = items;
                LiveData.Merge(Customers, lk.Customers, s => s.Id, SelectedCustomer?.Id);
                LiveData.Merge(Warehouses, lk.Warehouses, w => w.Id, SelectedWarehouse?.Id);
                LiveData.Merge(CashBoxes, lk.CashBoxes, a => a.Id, SelectedCashBox?.Id);
                LiveData.Merge(ItemChoices, items, i => i.Id, null);
            }
            catch { /* تحديث خلفي: لا نزعج المستخدم برسالة */ }
        }

        private async Task InitAsync()
        {
            try
            {
                var lk = await _svc.GetLookupsAsync(_type);
                _items = await _svc.GetItemChoicesAsync(_type);
                Customers.Clear(); foreach (var s in lk.Customers) Customers.Add(s);
                Warehouses.Clear(); foreach (var w in lk.Warehouses) Warehouses.Add(w);
                CashBoxes.Clear(); foreach (var a in lk.CashBoxes) CashBoxes.Add(a);
                Currencies.Clear();
                foreach (var c in lk.Currencies) Currencies.Add(new CurrencyOption { Id = c.Id, DisplayName = $"{c.Code} - {c.Name}", ExchangeRate = c.ExchangeRate, IsBase = c.IsBase });
                ItemChoices.Clear(); foreach (var i in _items) ItemChoices.Add(i);
                _ids = await _svc.GetIdsAsync(_type);
                await NewAsync();
            }
            catch (Exception ex) { Fail(ex); }
        }

        protected Task NewAsync() => NewCoreAsync();

        private async Task NewCoreAsync()
        {
            try
            {
                _loading = true;
                _overflowWarned = false;
                _currentId = 0; _rowVersion = null; _status = DocumentStatus.Draft;
                InvoiceItems.Clear();
                Notes = string.Empty; InvoiceDate = DateTime.Today;
                SelectedCustomer = null; SelectedCashBox = CashBoxes.FirstOrDefault();
                SelectedWarehouse = Warehouses.FirstOrDefault(w => w.IsDefault) ?? Warehouses.FirstOrDefault();
                SelectedCurrency = Currencies.FirstOrDefault(c => c.IsBase) ?? Currencies.FirstOrDefault();
                ExchangeRate = SelectedCurrency?.IsBase == true ? 1m : (SelectedCurrency?.ExchangeRate ?? 1m);
                SelectedPaymentMethod = "نقدي"; SelectedStatus = "مسودة"; PaidAmount = 0;
                _customerLedgerBalance = 0m; CustomerPreviousBalance = 0m; CustomerNetBalance = 0m;
                IsReadOnlyDocument = false;
                InvoiceNumber = await _svc.PeekNextNumberAsync();
                _loading = false;
                RecalcTotals();
            }
            catch (Exception ex) { _loading = false; Fail(ex); }
        }

        private void LoadInvoice(SalesInvoice inv)
        {
            _loading = true;
            _overflowWarned = false;
            _currentId = inv.Id; _rowVersion = inv.RowVersion; _status = inv.Status;
            InvoiceNumber = inv.DocumentNumber;
            Notes = inv.Description ?? string.Empty;
            InvoiceDate = inv.DocumentDate;
            SelectedCustomer = inv.CustomerId == null ? null : Customers.FirstOrDefault(s => s.Id == inv.CustomerId);
            if (SelectedCustomer == null && inv.Customer != null) { Customers.Add(inv.Customer); SelectedCustomer = inv.Customer; }
            SelectedWarehouse = Warehouses.FirstOrDefault(w => w.Id == inv.WarehouseId);
            SelectedCurrency = Currencies.FirstOrDefault(c => c.Id == inv.CurrencyId);
            SelectedCashBox = CashBoxes.FirstOrDefault(a => a.Id == inv.CashAccountId);
            ExchangeRate = inv.ExchangeRate;
            SelectedPaymentMethod = PurchaseLabels.Payment(inv.PaymentMethod);
            SelectedStatus = PurchaseLabels.Status(inv.Status);
            InvoiceItems.Clear();
            foreach (var l in inv.Lines.OrderBy(l => l.Id))
            {
                var row = new SalesLineRow
                {
                    ItemId = l.ItemId, ItemUnitId = l.ItemUnitId, ItemCode = l.Item.Code, ItemName = l.Item.Name, UnitName = l.ItemUnit.Unit?.Name ?? string.Empty,
                    Barcode = l.ItemUnit.Barcodes.OrderByDescending(b => b.IsPrimary).Select(b => b.Barcode).FirstOrDefault() ?? string.Empty,
                    TaxRate = l.Item.DefaultTaxRate
                };
                var itemUnits = _items.FirstOrDefault(i => i.Id == l.ItemId)?.Units
                                ?? (l.Item.Units.Count > 0 ? l.Item.Units : new List<ItemUnit> { l.ItemUnit });
                row.SetUnits(itemUnits, l.ItemUnitId);
                row.SetInitial(l.Quantity, l.UnitPrice, l.DiscountAmount, l.TaxAmount);
                InvoiceItems.Add(row);
            }
            IsReadOnlyDocument = inv.Status != DocumentStatus.Draft;
            _loading = false;
            RecalcTotals();
            PaidAmount = inv.PaidAmount;
            RemainingAmount = inv.RemainingAmount;
            _ = RefreshCustomerBalanceAsync();
        }

        // ---- إضافة وحذف الأصناف ----
        private bool GuardEditable()
        {
            if (!IsReadOnlyDocument) return true;
            _msg.Show("الفاتورة معتمدة ولا يمكن تعديلها. افتح فاتورة جديدة أو صحّحها بمرتجع.", ScreenTitle, MessageType.Warning);
            return false;
        }

        protected void AddLine(Item item, ItemUnit unit, decimal qty)
        {
            var existing = InvoiceItems.FirstOrDefault(r => r.ItemUnitId == unit.Id);
            if (existing != null)
            {
                if (!MoneyMath.TryAddQuantity(existing.OrderedQuantity, qty, out var nextQty))
                {
                    NotifyOverflowIfNeeded();
                    return;
                }
                existing.OrderedQuantity = nextQty;
                return;
            }
            var price = unit.RetailPrice > 0 ? unit.RetailPrice : unit.WholesalePrice;
            var row = new SalesLineRow
            {
                ItemId = item.Id, ItemUnitId = unit.Id, ItemCode = item.Code, ItemName = item.Name, UnitName = unit.Unit?.Name ?? string.Empty,
                Barcode = unit.Barcodes.OrderByDescending(b => b.IsPrimary).Select(b => b.Barcode).FirstOrDefault() ?? string.Empty,
                TaxRate = item.DefaultTaxRate
            };
            row.SetUnits(item.Units, unit.Id);
            row.SetInitial(qty, price, 0, 0);
            row.UnitPrice = price;   // يحسب الضريبة التلقائية من نسبة الصنف
            InvoiceItems.Add(row);
        }

        private void AddByBarcode()
        {
            if (!GuardEditable()) return;
            var code = (BarcodeInput ?? string.Empty).Trim();
            if (code.Length == 0) return;
            foreach (var it in _items)
                foreach (var u in it.Units)
                    if (u.Barcodes.Any(b => b.Barcode == code)) { AddLine(it, u, 1); BarcodeInput = string.Empty; return; }
            var byCode = _items.FirstOrDefault(i => string.Equals(i.Code, code, StringComparison.OrdinalIgnoreCase));
            if (byCode != null)
            {
                var u = byCode.Units.OrderByDescending(x => x.IsSaleUnit).ThenByDescending(x => x.IsDefault).FirstOrDefault();
                if (u != null) { AddLine(byCode, u, 1); BarcodeInput = string.Empty; return; }
            }
            _msg.Show("لا يوجد صنف بهذا الباركود أو الرقم.", ScreenTitle, MessageType.Warning);
        }

        private void AddPicked()
        {
            if (!GuardEditable()) return;
            if (PickedItem == null || PickedUnit == null) { _msg.Show("اختر الصنف والوحدة أولاً.", ScreenTitle, MessageType.Warning); return; }
            if (PickedQuantity <= 0) { _msg.Show("الكمية يجب أن تكون أكبر من صفر.", ScreenTitle, MessageType.Warning); return; }
            if (!MoneyMath.IsValidQuantity(PickedQuantity))
            {
                _msg.Show($"قيمة الكمية تتجاوز الحد الأقصى المسموح به ({MoneyMath.MaxQuantity:N0}).", "تحقق من البيانات", MessageType.Warning);
                return;
            }
            AddLine(PickedItem, PickedUnit, PickedQuantity);
            PickedQuantity = 1;
        }

        private void RemoveSelected()
        {
            if (!GuardEditable()) return;
            var rows = InvoiceItems.Where(r => r.IsSelected).ToList();
            if (rows.Count == 0 && SelectedInvoiceItem != null) rows.Add(SelectedInvoiceItem);
            if (rows.Count == 0) { _msg.Show("حدد صنفاً واحداً على الأقل لحذفه من الفاتورة.", ScreenTitle, MessageType.Warning); return; }
            foreach (var r in rows) InvoiceItems.Remove(r);
        }

        // ---- الحفظ والاعتماد ----
        private SalesInvoiceDto BuildDto() => new()
        {
            Id = _currentId, RowVersion = _rowVersion, Date = InvoiceDate ?? DateTime.Today,
            InvoiceType = _type, CustomerId = SelectedCustomer?.Id, WarehouseId = SelectedWarehouse?.Id ?? 0, CurrencyId = SelectedCurrency?.Id ?? 0,
            ExchangeRate = ExchangeRate, PaymentMethod = PurchaseLabels.ParsePayment(SelectedPaymentMethod),
            CashAccountId = SelectedCashBox?.Id, Notes = Notes, PaidAmount = PaidAmount,
            Lines = InvoiceItems.Select(r => new SalesLineDto
            { ItemId = r.ItemId, ItemUnitId = r.ItemUnitId, Quantity = r.OrderedQuantity, UnitPrice = r.UnitPrice, Discount = r.Discount, Tax = r.Tax }).ToList()
        };

        protected async Task SaveDraftAsync()
        {
            if (!GuardEditable()) return;
            try
            {
                var res = await _svc.SaveDraftAsync(BuildDto());
                _ids = await _svc.GetIdsAsync(_type);
                var inv = await _svc.GetAsync(res.Id);
                if (inv != null) LoadInvoice(inv);
                _msg.Show($"تم حفظ الفاتورة {res.DocumentNumber} كمسودة. لم يتغير المخزون ولا الحسابات بعد.", ScreenTitle, MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        /// <summary>بعد اعتماد ناجح (يُستعمل في البيع السريع للطباعة)</summary>
        protected virtual Task OnApprovedAsync(SalesInvoice inv) => Task.CompletedTask;

        protected async Task ApproveAsync()
        {
            if (!GuardEditable()) return;
            try
            {
                // تحذيرات مسبقة (رصيد سالب، بيع تحت التكلفة، حد ائتماني): لا تمنع الاعتماد، يقرر المستخدم
                var warns = await _svc.CheckWarningsAsync(BuildDto());
                var text = $"سيتم اعتماد الفاتورة بإجمالي {GrandTotal:N3}: ينقص المخزون ويُنشأ قيد الإيراد والتكلفة، ولا يمكن تعديلها بعد ذلك. هل تريد المتابعة؟";
                if (warns.Count > 0) text = "تحذيرات (لا تمنع البيع):\n- " + string.Join("\n- ", warns) + "\n\n" + text;
                var ask = _msg.Show(text, "تأكيد الاعتماد", MessageType.Question, MessageBoxButtons.YesNo);
                if (ask != DialogResult.Yes) return;
                var res = await _svc.PostAsync(BuildDto());
                _ids = await _svc.GetIdsAsync(_type);
                var inv = await _svc.GetAsync(res.Id);
                if (inv != null) { LoadInvoice(inv); await OnApprovedAsync(inv); }
                _msg.Show($"تم اعتماد الفاتورة {res.DocumentNumber} وإنشاء القيد {res.JournalNumber}.", ScreenTitle, MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task DeleteAsync()
        {
            try
            {
                if (_currentId == 0) { _msg.Show("لا توجد فاتورة محفوظة لحذفها.", ScreenTitle, MessageType.Warning); return; }
                if (_status != DocumentStatus.Draft) { _msg.Show("لا يمكن حذف فاتورة معتمدة. صحّحها بمرتجع مبيعات.", ScreenTitle, MessageType.Warning); return; }
                var ask = _msg.Show($"حذف المسودة {InvoiceNumber}؟", "تأكيد الحذف", MessageType.Question, MessageBoxButtons.YesNo);
                if (ask != DialogResult.Yes) return;
                await _svc.DeleteDraftAsync(_currentId);
                _ids = await _svc.GetIdsAsync(_type);
                await NewCoreAsync();
            }
            catch (Exception ex) { Fail(ex); }
        }

        // ---- التنقل والبحث ----
        private async Task OpenAsync(int id)
        {
            var inv = await _svc.GetAsync(id);
            if (inv == null) { _msg.Show("الفاتورة غير موجودة.", ScreenTitle, MessageType.Warning); return; }
            LoadInvoice(inv);
        }

        private async Task GoAsync(int step, bool absolute)
        {
            try
            {
                _ids = await _svc.GetIdsAsync(_type);
                if (_ids.Count == 0) { _msg.Show("لا توجد فواتير محفوظة.", ScreenTitle, MessageType.Information); return; }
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
                var all = await _svc.GetInvoicesAsync(new SalesFilter { InvoiceType = _type });
                var hit = all.FirstOrDefault(p => string.Equals(p.DocumentNumber, key, StringComparison.OrdinalIgnoreCase))
                          ?? all.FirstOrDefault(p => p.DocumentNumber.Contains(key, StringComparison.OrdinalIgnoreCase));
                if (hit == null) { _msg.Show("لا توجد فاتورة بهذا الرقم.", "بحث", MessageType.Information); return; }
                LoadInvoice(hit);
            }
            catch (Exception ex) { Fail(ex); }
        }

        protected async Task ViewJournalAsync()
        {
            try
            {
                if (_currentId == 0 || _status != DocumentStatus.Posted) { _msg.Show("القيد يُنشأ عند اعتماد الفاتورة.", "القيد المحاسبي", MessageType.Information); return; }
                var je = await _svc.GetJournalAsync(_currentId);
                if (je == null) { _msg.Show("لا يوجد قيد لهذه الفاتورة.", "القيد المحاسبي", MessageType.Warning); return; }
                var lines = string.Join("\n", je.Lines.Select(l =>
                    $"{l.Account.AccountNumber} {l.Account.Name}: مدين {l.DebitLocal:N3} | دائن {l.CreditLocal:N3}"));
                _msg.Show($"القيد {je.DocumentNumber} بتاريخ {je.EntryDate:yyyy/MM/dd}\n{lines}\nالإجمالي: {je.TotalDebit:N3}", "القيد المحاسبي", MessageType.Information);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task<CompanySetting?> GetCompanySafeAsync()
        {
            if (App.Services?.GetService(typeof(ISettingsService)) is ISettingsService st)
                try { return await st.GetCompanyAsync(); } catch { }
            return null;
        }

        private List<PrintableInvoiceLine> BuildPrintLines() => InvoiceItems.Select(r => new PrintableInvoiceLine
        {
            ItemCode = string.IsNullOrWhiteSpace(r.ItemCode) ? r.Barcode : r.ItemCode,
            ItemName = r.ItemName,
            WarehouseName = SelectedWarehouse?.Name ?? "-",
            UnitName = r.UnitName,
            Quantity = r.OrderedQuantity,
            Note = r.Note,
            UnitPrice = r.UnitPrice,
            Discount = r.Discount,
            Tax = r.Tax,
            LineTotal = r.LineTotal
        }).ToList();

        private async Task<(decimal PreviousBalance, decimal NetBalance)> GetCustomerBalancesSafeAsync()
        {
            decimal ledgerBalance = 0m;
            if (SelectedCustomer != null)
            {
                try { ledgerBalance = await _ledger.GetBalanceAsync(PartyKind.Customer, SelectedCustomer.Id); }
                catch { ledgerBalance = 0m; }
            }

            _customerLedgerBalance = ledgerBalance;
            UpdateCustomerBalanceDisplay();
            return (CustomerPreviousBalance, CustomerNetBalance);
        }

        private static async Task<string?> ResolvePrintedByFullNameAsync()
        {
            if (App.Services?.GetService(typeof(ICurrentUser)) is ICurrentUser cur)
            {
                if (cur.Id.HasValue && App.Services?.GetService(typeof(IUserService)) is IUserService users)
                {
                    try
                    {
                        var list = await users.GetUsersAsync();
                        var match = list.FirstOrDefault(u => u.Id == cur.Id.Value);
                        if (!string.IsNullOrWhiteSpace(match?.FullName)) return match.FullName;
                    }
                    catch { }
                }
                return cur.UserName;
            }
            return null;
        }

        private async Task PrintA4Async()
        {
            try
            {
                if (InvoiceItems.Count == 0) { _msg.Show("لا توجد أصناف في الفاتورة للطباعة.", ScreenTitle, MessageType.Information); return; }
                var comp = await GetCompanySafeAsync();
                var (prevBal, netBal) = await GetCustomerBalancesSafeAsync();
                var printedBy = await ResolvePrintedByFullNameAsync();
                DocumentPrinter.PrintSalesInvoiceA4(
                    comp, "فاتورة المبيعات", InvoiceNumber, InvoiceDate ?? DateTime.Today,
                    SelectedCustomer?.Name ?? "عميل نقدي",
                    SelectedWarehouse?.Name ?? "-", SelectedPaymentMethod, SelectedStatus, Notes,
                    BuildPrintLines(), SubtotalBeforeDiscount, TotalDiscount, TotalTax, GrandTotal,
                    prevBal, netBal, SelectedCurrency?.DisplayName, printedBy);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ExportPdfAsync()
        {
            try
            {
                if (InvoiceItems.Count == 0) { _msg.Show("لا توجد أصناف في الفاتورة للتصدير.", ScreenTitle, MessageType.Information); return; }
                var comp = await GetCompanySafeAsync();
                var (prevBal, netBal) = await GetCustomerBalancesSafeAsync();
                var printedBy = await ResolvePrintedByFullNameAsync();
                var path = DocumentPrinter.ExportSalesInvoicePdf(
                    comp, "فاتورة المبيعات", InvoiceNumber, InvoiceDate ?? DateTime.Today,
                    SelectedCustomer?.Name ?? "عميل نقدي",
                    SelectedWarehouse?.Name ?? "-", SelectedPaymentMethod, SelectedStatus, Notes,
                    BuildPrintLines(), SubtotalBeforeDiscount, TotalDiscount, TotalTax, GrandTotal,
                    prevBal, netBal, SelectedCurrency?.DisplayName, printedBy);
                if (path != null) _msg.Show($"تم تصدير الفاتورة إلى PDF بنجاح:\n{path}", ScreenTitle, MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }

        private async Task ExportExcelAsync()
        {
            try
            {
                if (InvoiceItems.Count == 0) { _msg.Show("لا توجد أصناف في الفاتورة للتصدير.", ScreenTitle, MessageType.Information); return; }
                var comp = await GetCompanySafeAsync();
                var path = DocumentPrinter.ExportInvoiceExcel(
                    comp, ScreenTitle, "SalesInvoice", InvoiceNumber, InvoiceDate ?? DateTime.Today,
                    "العميل", SelectedCustomer?.Name ?? "عميل نقدي",
                    SelectedWarehouse?.Name ?? "-", SelectedPaymentMethod, SelectedStatus,
                    BuildPrintLines(), SubtotalBeforeDiscount, TotalDiscount, TotalTax, GrandTotal, PaidAmount, RemainingAmount);
                if (path != null) _msg.Show($"تم تصدير الفاتورة إلى Excel بنجاح:\n{path}", ScreenTitle, MessageType.Success);
            }
            catch (Exception ex) { Fail(ex); }
        }
    }
}
