using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using KATA__System_1._0_Data;
using KATASystem_1_0.Core.Models;
using KATASystem_1_0.Core.Services;
using Microsoft.EntityFrameworkCore;

namespace KATASystem_1_0.ViewModel
{
    public partial class HomeViewModel : ObservableObject
    {
        private readonly MainViewModel _main;

        public HomeViewModel(MainViewModel mainViewModel)
        {
            _main = mainViewModel;
            RefreshCommand = new AsyncRelayCommand(LoadAsync);
            OpenSalesInvoiceCommand = new RelayCommand(() => _main.NavigateToScreen("Sales", "SalesInvoice"));
            OpenQuickSaleCommand = new RelayCommand(() => _main.NavigateToScreen("Sales", "QuickSale"));
            OpenPurchaseInvoiceCommand = new RelayCommand(() => _main.NavigateToScreen("Suppliers", "PurchaseInvoices"));
            OpenPaymentVoucherCommand = new RelayCommand(() => _main.NavigateToScreen("Accounting", "PaymentVoucher"));
            OpenJournalEntryCommand = new RelayCommand(() => _main.NavigateToScreen("Accounting", "JournalEntry"));
            OpenFinancialReportsCommand = new RelayCommand(() => _main.NavigateToScreen("Accounting", "FinReports"));
            OpenStockBalanceCommand = new RelayCommand(() => _main.NavigateToScreen("Warehouse", "StockBalance"));
            OpenBackupCommand = new RelayCommand(() => _main.OpenBackup());
            _ = LoadAsync();
        }

        public IAsyncRelayCommand RefreshCommand { get; }
        public IRelayCommand OpenSalesInvoiceCommand { get; }
        public IRelayCommand OpenQuickSaleCommand { get; }
        public IRelayCommand OpenPurchaseInvoiceCommand { get; }
        public IRelayCommand OpenPaymentVoucherCommand { get; }
        public IRelayCommand OpenJournalEntryCommand { get; }
        public IRelayCommand OpenFinancialReportsCommand { get; }
        public IRelayCommand OpenStockBalanceCommand { get; }
        public IRelayCommand OpenBackupCommand { get; }

        [ObservableProperty] private string _welcomeTitle = "مرحباً بك في نظام KATA المحاسبي 1.0";
        [ObservableProperty] private string _companySubtitle = "لوحة التحكم التنفيذية — ملخص فوري للعمليات والمخزون والحسابات";
        [ObservableProperty] private string _monthlySalesText = AmountFormat.Format(0m);
        [ObservableProperty] private string _monthlySalesCountText = "0 فاتورة معتمدة";
        [ObservableProperty] private string _monthlyPurchasesText = AmountFormat.Format(0m);
        [ObservableProperty] private string _monthlyPurchasesCountText = "0 فاتورة معتمدة";
        [ObservableProperty] private string _inventoryValueText = AmountFormat.Format(0m);
        [ObservableProperty] private string _itemsSummaryText = "0 صنف نشط";
        [ObservableProperty] private string _lowStockCountText = "0";
        [ObservableProperty] private string _unpostedDocsText = "0";
        [ObservableProperty] private string _partiesSummaryText = "0 عميل / 0 مورد";

        private async Task LoadAsync()
        {
            try
            {
                if (App.Services?.GetService(typeof(IDbContextFactory<DBContext>)) is not IDbContextFactory<DBContext> factory)
                    return;

                var user = App.Services.GetService(typeof(ICurrentUser)) as ICurrentUser;
                await using var db = await factory.CreateDbContextAsync();

                var comp = await db.CompanySettings.AsNoTracking().FirstOrDefaultAsync();
                var cur = await db.Currencies.AsNoTracking().FirstOrDefaultAsync(c => c.IsBase);
                var sym = string.IsNullOrWhiteSpace(cur?.Symbol) ? (cur?.Code ?? "") : cur.Symbol;

                if (!string.IsNullOrWhiteSpace(user?.UserName))
                    WelcomeTitle = $"مرحباً، {user.UserName} — لوحة التحكم التنفيذية";
                if (!string.IsNullOrWhiteSpace(comp?.CompanyName))
                    CompanySubtitle = $"{comp.CompanyName}  •  تاريخ اليوم: {DateTime.Today:yyyy/MM/dd}";

                var monthStart = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
                var salesQ = db.SalesInvoices.AsNoTracking().Where(s => s.Status == DocumentStatus.Posted && s.DocumentDate >= monthStart);
                var salesCount = await salesQ.CountAsync();
                var salesSum = await salesQ.SumAsync(s => (decimal?)s.NetTotal) ?? 0m;

                var purchQ = db.PurchaseInvoices.AsNoTracking().Where(p => p.Status == DocumentStatus.Posted && p.DocumentDate >= monthStart);
                var purchCount = await purchQ.CountAsync();
                var purchSum = await purchQ.SumAsync(p => (decimal?)p.NetTotal) ?? 0m;

                var activeItems = await db.Items.AsNoTracking().Where(i => i.IsActive).Select(i => new { i.Id, i.MinQuantity }).ToListAsync();
                var balances = await db.StockBalances.AsNoTracking().Select(b => new { b.ItemId, b.Quantity, b.AverageCost }).ToListAsync();
                decimal invValue = balances.Where(b => b.Quantity > 0).Sum(b => b.Quantity * b.AverageCost);
                var qtyByItem = balances.GroupBy(b => b.ItemId).ToDictionary(g => g.Key, g => g.Sum(x => x.Quantity));
                int lowStock = activeItems.Count(i =>
                {
                    var q = qtyByItem.TryGetValue(i.Id, out var v) ? v : 0m;
                    return q <= 0m || (i.MinQuantity > 0m && q < i.MinQuantity);
                });

                int draftSales = await db.SalesInvoices.AsNoTracking().CountAsync(x => x.Status == DocumentStatus.Draft);
                int draftPurch = await db.PurchaseInvoices.AsNoTracking().CountAsync(x => x.Status == DocumentStatus.Draft);
                int draftJournals = await db.JournalEntries.AsNoTracking().CountAsync(x => !x.IsPosted);
                int customers = await db.Customers.AsNoTracking().CountAsync(x => x.IsActive);
                int suppliers = await db.Suppliers.AsNoTracking().CountAsync(x => x.IsActive);

                string F(decimal v) => $"{AmountFormat.Format(v)} {sym}".Trim();
                MonthlySalesText = F(salesSum);
                MonthlySalesCountText = $"{salesCount} فاتورة معتمدة خلال الشهر";
                MonthlyPurchasesText = F(purchSum);
                MonthlyPurchasesCountText = $"{purchCount} فاتورة معتمدة خلال الشهر";
                InventoryValueText = F(invValue);
                ItemsSummaryText = $"{activeItems.Count} صنف نشط في النظام";
                LowStockCountText = $"{lowStock} صنف";
                UnpostedDocsText = $"{draftSales + draftPurch + draftJournals}";
                PartiesSummaryText = $"{customers} عميل / {suppliers} مورد";
            }
            catch { /* لوحة التحكم تبقى متاحة حتى مع انشغال القاعدة */ }
        }
    }
}
