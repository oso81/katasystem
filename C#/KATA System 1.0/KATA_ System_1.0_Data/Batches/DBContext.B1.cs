using KATASystem_1_0.Core.Models;
using Microsoft.EntityFrameworkCore;

namespace KATA__System_1._0_Data
{
    // الدفعة 1: الأساس والإعدادات
    public partial class DBContext
    {
        public DbSet<Currency> Currencies { get; set; }
        public DbSet<CompanySetting> CompanySettings { get; set; }
        public DbSet<AppSetting> AppSettings { get; set; }
        public DbSet<NumberSequence> NumberSequences { get; set; }
        public DbSet<AuditLog> AuditLogs { get; set; }
        public DbSet<BackupLog> BackupLogs { get; set; }

        partial void ConfigureB1(ModelBuilder mb)
        {
            mb.Entity<Currency>(e =>
            {
                e.ToTable("Currencies");
                e.Property(x => x.ExchangeRate).HasPrecision(18, 6);
                e.HasIndex(x => x.Code).IsUnique();
                e.HasData(new Currency { Id = 1, Code = "YER", Name = "الريال اليمني", Symbol = "ر.ي", ExchangeRate = 1m, IsBase = true, IsActive = true });
            });

            mb.Entity<CompanySetting>(e =>
            {
                e.ToTable("CompanySettings");
                e.HasOne<Currency>().WithMany().HasForeignKey(x => x.BaseCurrencyId);
                e.HasData(new CompanySetting { Id = 1, CompanyName = "اسم المنشأة", BaseCurrencyId = 1 });
            });

            mb.Entity<AppSetting>(e =>
            {
                e.ToTable("AppSettings");
                e.HasIndex(x => new { x.Group, x.Key }).IsUnique();
            });

            mb.Entity<NumberSequence>(e =>
            {
                e.ToTable("NumberSequences");
                e.HasIndex(x => x.DocumentType).IsUnique();
                e.HasData(
                    new NumberSequence { Id = 1, DocumentType = DocumentType.PurchaseInvoice, Prefix = "PI" },
                    new NumberSequence { Id = 2, DocumentType = DocumentType.PurchaseReturn, Prefix = "PR" },
                    new NumberSequence { Id = 3, DocumentType = DocumentType.SalesInvoice, Prefix = "SI" },
                    new NumberSequence { Id = 4, DocumentType = DocumentType.SalesReturn, Prefix = "SR" },
                    new NumberSequence { Id = 5, DocumentType = DocumentType.ReceiptVoucher, Prefix = "RV" },
                    new NumberSequence { Id = 6, DocumentType = DocumentType.PaymentVoucher, Prefix = "PV" },
                    new NumberSequence { Id = 7, DocumentType = DocumentType.StockTransfer, Prefix = "ST" },
                    new NumberSequence { Id = 8, DocumentType = DocumentType.InventoryCount, Prefix = "IC" },
                    new NumberSequence { Id = 9, DocumentType = DocumentType.JournalEntry, Prefix = "JE" });
            });

            mb.Entity<AuditLog>(e =>
            {
                e.ToTable("AuditLogs");
                e.HasIndex(x => x.CreatedAt);
                e.HasIndex(x => x.UserId);
            });

            mb.Entity<BackupLog>(e =>
            {
                e.ToTable("BackupLogs");
                e.HasIndex(x => x.CreatedAt);
            });
        }
    }
}
