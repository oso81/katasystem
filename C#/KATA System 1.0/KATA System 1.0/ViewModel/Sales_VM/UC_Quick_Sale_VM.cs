using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using KATASystem_1_0.Helpers;
using KATASystem_1_0.Views.Services;

namespace KATASystem_1_0.ViewModel.Sales_VM
{
    /// <summary>بطاقة صنف في شبكة البيع السريع</summary>
    public class QuickItemCard
    {
        public Item Item { get; set; } = null!;
        public ItemUnit Unit { get; set; } = null!;
        public string ItemName => Item.Name;
        public decimal SalePrice { get; set; }
        public decimal AvailableQuantity { get; set; }
        public ImageSource? ItemImage { get; set; }
    }

    /// <summary>البيع السريع: نفس منطق الفاتورة (السلة هي أسطر الفاتورة)، العميل اختياري (نقداً)، مع تصنيفات وبطاقات أصناف وحفظ وطباعة.</summary>
    public partial class UC_Quick_Sale_VM : SalesInvoiceVMBase
    {
        private readonly IStockService _stock;
        private bool _distributing;
        private List<QuickItemCard> _allCards = new();
        private readonly ItemCategory _allCategory = new() { Id = 0, Name = "الكل" };
        protected override string ScreenTitle => "بيع سريع";

        public UC_Quick_Sale_VM(ISalesService svc, IMessageService msg, IPartyLedgerService ledger, IStockService stock)
            : base(svc, msg, ledger, SalesInvoiceType.Quick)
        {
            _stock = stock;
            IncreaseQtyCommand = new RelayCommand<SalesLineRow>(r =>
            {
                if (r != null && !IsReadOnlyDocument && MoneyMath.TryAddQuantity(r.OrderedQuantity, 1m, out var next))
                    r.OrderedQuantity = next;
            });
            DecreaseQtyCommand = new RelayCommand<SalesLineRow>(r => { if (r != null && !IsReadOnlyDocument && r.OrderedQuantity > 1) r.OrderedQuantity -= 1; });
            RemoveItemCommand = new RelayCommand<SalesLineRow>(r => { if (r != null && !IsReadOnlyDocument) InvoiceItems.Remove(r); });
            AddItemToCartCommand = new RelayCommand<QuickItemCard>(c => { if (c != null && !IsReadOnlyDocument) AddLine(c.Item, c.Unit, 1); });
            SelectCategoryCommand = new RelayCommand<ItemCategory>(c => { SelectedCategory = c ?? _allCategory; ApplyCatalogFilter(); });
            CheckoutAndPrintCommand = new AsyncRelayCommand(CheckoutAsync);
            HoldInvoiceCommand = SaveCommand;
            ClearCartCommand = NewCommand;
            ShowJournalEntryCommand = ViewJournalEntryCommand;
            PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(TotalDiscount) && !_distributing) OnPropertyChanged(nameof(InvoiceDiscount));
                else if (e.PropertyName is nameof(PaidAmount) or nameof(GrandTotal)) OnPropertyChanged(nameof(ChangeAmount));
                else if (e.PropertyName == nameof(SelectedInvoiceItem)) OnPropertyChanged(nameof(SelectedCartItem));
                else if (e.PropertyName == nameof(BarcodeInput)) OnPropertyChanged(nameof(BarcodeSearchText));
                else if (e.PropertyName == nameof(SelectedWarehouse)) _ = LoadCatalogAsync();
            };
            _ = LoadCatalogAsync();
        }

        public IRelayCommand<SalesLineRow> IncreaseQtyCommand { get; }
        public IRelayCommand<SalesLineRow> DecreaseQtyCommand { get; }
        public IRelayCommand<SalesLineRow> RemoveItemCommand { get; }
        public IRelayCommand<QuickItemCard> AddItemToCartCommand { get; }
        public IRelayCommand<ItemCategory> SelectCategoryCommand { get; }
        public IAsyncRelayCommand CheckoutAndPrintCommand { get; }
        public IAsyncRelayCommand HoldInvoiceCommand { get; }
        public IRelayCommand ClearCartCommand { get; }
        public IAsyncRelayCommand ShowJournalEntryCommand { get; }

        public ObservableCollection<SalesLineRow> CartItems => InvoiceItems;
        public ObservableCollection<ItemCategory> Categories { get; } = new();
        public ObservableCollection<QuickItemCard> QuickItems { get; } = new();
        [ObservableProperty] private ItemCategory? _selectedCategory;
        [ObservableProperty] private string _catalogSearchText = string.Empty;

        public SalesLineRow? SelectedCartItem { get => SelectedInvoiceItem; set => SelectedInvoiceItem = value; }
        public string BarcodeSearchText { get => BarcodeInput; set => BarcodeInput = value; }
        public decimal ChangeAmount => Math.Max(0, PaidAmount - GrandTotal);

        /// <summary>خصم الفاتورة: يوزَّع على الأسطر بنسبة قيمتها (خصم السطر هو المخزّن). القراءة = مجموع خصم الأسطر.</summary>
        public decimal InvoiceDiscount
        {
            get => TotalDiscount;
            set
            {
                if (IsReadOnlyDocument || InvoiceItems.Count == 0) { OnPropertyChanged(); return; }
                var gross = InvoiceItems.Sum(r => MoneyMath.RoundAmount(r.OrderedQuantity * r.UnitPrice));
                var d = Math.Clamp(MoneyMath.RoundAmount(value), 0, gross);
                if (gross <= 0) { OnPropertyChanged(); return; }
                _distributing = true;
                try
                {
                    decimal left = d;
                    var caps = InvoiceItems.Select(r => MoneyMath.RoundAmount(r.OrderedQuantity * r.UnitPrice)).ToList();
                    var shares = new decimal[InvoiceItems.Count];
                    for (int i = 0; i < shares.Length; i++)
                    {
                        shares[i] = Math.Min(caps[i], MoneyMath.RoundAmount(d * caps[i] / gross));
                        left -= shares[i];
                    }
                    // باقي التقريب على السطور التي ما زال فيها سعة (الأكبر أولاً) بحيث لا يتجاوز خصم السطر قيمته
                    foreach (var i in Enumerable.Range(0, shares.Length).OrderByDescending(i => caps[i] - shares[i]))
                    {
                        if (left <= 0) break;
                        var add = Math.Min(left, caps[i] - shares[i]);
                        shares[i] += add; left -= add;
                    }
                    for (int i = 0; i < shares.Length; i++) InvoiceItems[i].Discount = shares[i];
                }
                finally { _distributing = false; }
                OnPropertyChanged();
            }
        }

        partial void OnCatalogSearchTextChanged(string value) => ApplyCatalogFilter();

        protected override async Task OnLiveRefreshAsync()
        {
            await base.OnLiveRefreshAsync();
            await LoadCatalogAsync();
        }

        private int _catalogVersion;
        private async Task LoadCatalogAsync()
        {
            var version = ++_catalogVersion;
            try
            {
                var items = _items.Count > 0 ? _items : new List<Item>();
                var qty = new Dictionary<int, decimal>();
                var wh = SelectedWarehouse?.Id;
                foreach (var b in await _stock.GetBalancesAsync(wh, null, null)) qty[b.ItemId] = qty.GetValueOrDefault(b.ItemId) + b.Quantity;
                if (version != _catalogVersion) return;   // نتيجة قديمة (تغيّر المستودع أثناء التحميل)
                _allCards = items.Select(i =>
                {
                    var u = i.Units.OrderByDescending(x => x.IsSaleUnit).ThenByDescending(x => x.IsDefault).FirstOrDefault();
                    return u == null ? null : new QuickItemCard
                    {
                        Item = i, Unit = u, SalePrice = u.RetailPrice > 0 ? u.RetailPrice : u.WholesalePrice,
                        AvailableQuantity = qty.GetValueOrDefault(i.Id), ItemImage = LoadImage(i.ImagePath)
                    };
                }).Where(c => c != null).Cast<QuickItemCard>().ToList();
                var cats = _allCards.Where(c => c.Item.Category != null).Select(c => c.Item.Category!).GroupBy(c => c.Id).Select(g => g.First()).OrderBy(c => c.Name).ToList();
                Categories.Clear(); Categories.Add(_allCategory); foreach (var c in cats) Categories.Add(c);
                SelectedCategory ??= _allCategory;
                ApplyCatalogFilter();
            }
            catch { /* الكتالوج مساعد للعرض: لا نزعج المستخدم، والباركود يعمل بدونه */ }
        }

        private void ApplyCatalogFilter()
        {
            var cat = SelectedCategory?.Id ?? 0;
            var q = (CatalogSearchText ?? string.Empty).Trim();
            var list = _allCards.Where(c => (cat == 0 || c.Item.CategoryId == cat)
                && (q.Length == 0 || c.Item.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || c.Item.Code.Contains(q, StringComparison.OrdinalIgnoreCase))).Take(300);
            QuickItems.Clear(); foreach (var c in list) QuickItems.Add(c);
        }

        private static string ImagesFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "KATASystem", "ItemImages");
        private static ImageSource? LoadImage(string? path)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(path)) return null;
                var full = Path.IsPathRooted(path) ? path : Path.Combine(ImagesFolder, path);
                if (!File.Exists(full)) return null;
                var bmp = new BitmapImage();
                bmp.BeginInit(); bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.DecodePixelWidth = 96; bmp.UriSource = new Uri(full); bmp.EndInit(); bmp.Freeze();
                return bmp;
            }
            catch { return null; }
        }

        private bool _printAfter;
        private async Task CheckoutAsync()
        {
            _printAfter = true;
            try { await ApproveAsync(); }
            finally { _printAfter = false; }
        }

        /// <summary>«حفظ وطباعة»: بعد الاعتماد الناجح تفتح نافذة الطباعة. زر القيد/الاعتماد العادي لا يطبع.</summary>
        protected override Task OnApprovedAsync(SalesInvoice inv)
        {
            if (!_printAfter) return Task.CompletedTask;
            try
            {
                var lines = InvoiceItems.Select(r => new ReceiptLine { Name = r.ItemName, Unit = r.UnitName, Qty = r.OrderedQuantity, Price = r.UnitPrice, Total = r.LineTotal }).ToList();
                ReceiptPrinter.Print("فاتورة بيع سريع", InvoiceNumber, InvoiceDate ?? DateTime.Today, SelectedCustomer?.Name ?? "نقدي", lines,
                    SubtotalBeforeDiscount, TotalDiscount, TotalTax, GrandTotal, PaidAmount, ChangeAmount);
            }
            catch (Exception ex) { _msg.Show("اعتُمدت الفاتورة لكن تعذرت الطباعة.", ScreenTitle, MessageType.Warning, details: ex.GetBaseException().Message); }
            return Task.CompletedTask;
        }
    }
}
