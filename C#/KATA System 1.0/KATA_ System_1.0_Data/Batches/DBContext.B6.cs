using KATASystem_1_0.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace KATA__System_1._0_Data
{
    // الدفعة 6: المستندات (فواتير، مرتجعات، سندات، تحويل، جرد) والقيود المحاسبية
    public partial class DBContext
    {
        public DbSet<JournalEntry> JournalEntries { get; set; }
        public DbSet<JournalEntryLine> JournalEntryLines { get; set; }
        public DbSet<PurchaseInvoice> PurchaseInvoices { get; set; }
        public DbSet<PurchaseInvoiceLine> PurchaseInvoiceLines { get; set; }
        public DbSet<PurchaseReturn> PurchaseReturns { get; set; }
        public DbSet<PurchaseReturnLine> PurchaseReturnLines { get; set; }
        public DbSet<SalesInvoice> SalesInvoices { get; set; }
        public DbSet<SalesInvoiceLine> SalesInvoiceLines { get; set; }
        public DbSet<SalesReturn> SalesReturns { get; set; }
        public DbSet<SalesReturnLine> SalesReturnLines { get; set; }
        public DbSet<Voucher> Vouchers { get; set; }
        public DbSet<StockTransfer> StockTransfers { get; set; }
        public DbSet<StockTransferLine> StockTransferLines { get; set; }
        public DbSet<InventoryCount> InventoryCounts { get; set; }
        public DbSet<InventoryCountLine> InventoryCountLines { get; set; }

        partial void ConfigureB6(ModelBuilder mb)
        {
            mb.Entity<JournalEntry>(e =>
            {
                e.ToTable("JournalEntries");
                e.HasIndex(x => x.DocumentNumber).IsUnique();
                e.HasIndex(x => x.EntryDate);
                e.HasIndex(x => new { x.DocumentType, x.SourceDocumentId });
            });
            mb.Entity<JournalEntryLine>(e =>
            {
                e.ToTable("JournalEntryLines");
                e.Property(x => x.ExchangeRate).HasPrecision(18, 6);
                e.HasIndex(x => x.AccountId);
                e.HasOne(x => x.JournalEntry).WithMany(j => j.Lines).HasForeignKey(x => x.JournalEntryId);
                e.HasOne(x => x.Account).WithMany().HasForeignKey(x => x.AccountId);
                e.HasOne(x => x.Currency).WithMany().HasForeignKey(x => x.CurrencyId);
                e.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId);
                e.HasOne(x => x.Supplier).WithMany().HasForeignKey(x => x.SupplierId);
            });

            ConfigureHeader<PurchaseInvoice>(mb, "PurchaseInvoices");
            mb.Entity<PurchaseInvoice>(e =>
            {
                e.HasIndex(x => x.SupplierId);
                e.HasOne(x => x.Supplier).WithMany().HasForeignKey(x => x.SupplierId);
            });
            ConfigureLine<PurchaseInvoiceLine>(mb, "PurchaseInvoiceLines");
            mb.Entity<PurchaseInvoiceLine>(e =>
                e.HasOne(x => x.PurchaseInvoice).WithMany(h => h.Lines).HasForeignKey(x => x.PurchaseInvoiceId));

            ConfigureHeader<PurchaseReturn>(mb, "PurchaseReturns");
            mb.Entity<PurchaseReturn>(e =>
            {
                e.HasOne(x => x.Supplier).WithMany().HasForeignKey(x => x.SupplierId);
                e.HasOne(x => x.OriginalInvoice).WithMany().HasForeignKey(x => x.OriginalInvoiceId);
            });
            ConfigureLine<PurchaseReturnLine>(mb, "PurchaseReturnLines");
            mb.Entity<PurchaseReturnLine>(e =>
                e.HasOne(x => x.PurchaseReturn).WithMany(h => h.Lines).HasForeignKey(x => x.PurchaseReturnId));

            ConfigureHeader<SalesInvoice>(mb, "SalesInvoices");
            mb.Entity<SalesInvoice>(e =>
            {
                e.HasIndex(x => x.CustomerId);
                e.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId);
            });
            ConfigureLine<SalesInvoiceLine>(mb, "SalesInvoiceLines");
            mb.Entity<SalesInvoiceLine>(e =>
                e.HasOne(x => x.SalesInvoice).WithMany(h => h.Lines).HasForeignKey(x => x.SalesInvoiceId));

            ConfigureHeader<SalesReturn>(mb, "SalesReturns");
            mb.Entity<SalesReturn>(e =>
            {
                e.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId);
                e.HasOne(x => x.OriginalInvoice).WithMany().HasForeignKey(x => x.OriginalInvoiceId);
            });
            ConfigureLine<SalesReturnLine>(mb, "SalesReturnLines");
            mb.Entity<SalesReturnLine>(e =>
                e.HasOne(x => x.SalesReturn).WithMany(h => h.Lines).HasForeignKey(x => x.SalesReturnId));

            mb.Entity<Voucher>(e =>
            {
                e.ToTable("Vouchers");
                e.Property(x => x.ExchangeRate).HasPrecision(18, 6);
                e.HasIndex(x => x.DocumentNumber).IsUnique();
                e.HasIndex(x => x.VoucherDate);
                e.HasOne(x => x.CashAccount).WithMany().HasForeignKey(x => x.CashAccountId);
                e.HasOne(x => x.Currency).WithMany().HasForeignKey(x => x.CurrencyId);
                e.HasOne(x => x.Customer).WithMany().HasForeignKey(x => x.CustomerId);
                e.HasOne(x => x.Supplier).WithMany().HasForeignKey(x => x.SupplierId);
                e.HasOne(x => x.Account).WithMany().HasForeignKey(x => x.AccountId);
                e.HasOne(x => x.JournalEntry).WithMany().HasForeignKey(x => x.JournalEntryId);
            });

            mb.Entity<StockTransfer>(e =>
            {
                e.ToTable("StockTransfers");
                e.HasIndex(x => x.DocumentNumber).IsUnique();
                e.HasOne(x => x.FromWarehouse).WithMany().HasForeignKey(x => x.FromWarehouseId);
                e.HasOne(x => x.ToWarehouse).WithMany().HasForeignKey(x => x.ToWarehouseId);
                e.HasOne(x => x.JournalEntry).WithMany().HasForeignKey(x => x.JournalEntryId);
            });
            mb.Entity<StockTransferLine>(e =>
            {
                e.ToTable("StockTransferLines");
                e.Property(x => x.ConversionFactor).HasPrecision(18, 6);
                e.HasOne(x => x.StockTransfer).WithMany(h => h.Lines).HasForeignKey(x => x.StockTransferId);
                e.HasOne(x => x.Item).WithMany().HasForeignKey(x => x.ItemId);
                e.HasOne(x => x.ItemUnit).WithMany().HasForeignKey(x => x.ItemUnitId);
            });

            mb.Entity<InventoryCount>(e =>
            {
                e.ToTable("InventoryCounts");
                e.HasIndex(x => x.DocumentNumber).IsUnique();
                e.HasOne(x => x.Warehouse).WithMany().HasForeignKey(x => x.WarehouseId);
                e.HasOne(x => x.JournalEntry).WithMany().HasForeignKey(x => x.JournalEntryId);
            });
            mb.Entity<InventoryCountLine>(e =>
            {
                e.ToTable("InventoryCountLines");
                e.HasOne(x => x.InventoryCount).WithMany(h => h.Lines).HasForeignKey(x => x.InventoryCountId);
                e.HasOne(x => x.Item).WithMany().HasForeignKey(x => x.ItemId);
                e.HasOne(x => x.ItemUnit).WithMany().HasForeignKey(x => x.ItemUnitId);
            });
        }

        private static void ConfigureHeader<T>(ModelBuilder mb, string table) where T : TradeDocument
        {
            mb.Entity<T>(e =>
            {
                e.ToTable(table);
                e.Property(x => x.ExchangeRate).HasPrecision(18, 6);
                e.HasIndex(x => x.DocumentNumber).IsUnique();
                e.HasIndex(x => x.DocumentDate);
                e.HasOne(x => x.Warehouse).WithMany().HasForeignKey(x => x.WarehouseId);
                e.HasOne(x => x.Currency).WithMany().HasForeignKey(x => x.CurrencyId);
                e.HasOne(x => x.CashAccount).WithMany().HasForeignKey(x => x.CashAccountId);
                e.HasOne(x => x.JournalEntry).WithMany().HasForeignKey(x => x.JournalEntryId);
            });
        }

        private static void ConfigureLine<T>(ModelBuilder mb, string table) where T : TradeLine
        {
            mb.Entity<T>(e =>
            {
                e.ToTable(table);
                e.HasOne(x => x.Item).WithMany().HasForeignKey(x => x.ItemId);
                e.HasOne(x => x.ItemUnit).WithMany().HasForeignKey(x => x.ItemUnitId);
            });
        }
    }
}
